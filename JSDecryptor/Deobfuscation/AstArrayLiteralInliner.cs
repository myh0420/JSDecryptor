using System.Text;
using System.Text.RegularExpressions;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 的数组字面量内联。只处理同时满足以下条件的数组：
/// 1. 单声明符、初始化是纯字面量数组；
/// 2. 全文只声明一次；
/// 3. 每一次引用都是 `arr[数字字面量]` 形式，且下标在数组范围内；
/// 4. 数组本身和它的元素都没有被赋值、自增、delete 或作为整体传递；
/// 5. 不含 eval / with / new Function / class。
/// 替换后如果数组不再被引用，再删除声明语句；解析失败整体回滚。
/// </summary>
internal static class AstArrayLiteralInliner
{
    private static readonly Regex DynamicScopePattern = new(
        @"(?:\beval\s*\(|\bwith\s*\(|\bnew\s+Function\s*\()",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Inline(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return code;

        if (DynamicScopePattern.IsMatch(code))
            return code;

        Script script;
        try
        {
            script = new Parser().ParseScript(code);
        }
        catch
        {
            return code;
        }

        var collector = new Collector(code);
        collector.Visit(script);

        if (collector.HasClass || collector.HasWith || collector.HasEvalIdentifier)
            return code;

        var edits = new List<TextEdit>();
        var declarationsToRemove = new List<(Candidate Candidate, List<MemberUse> Members)>();

        foreach (var candidate in collector.Candidates)
        {
            var name = candidate.Id.Name;

            if (collector.DeclarationCounts.GetValueOrDefault(name) != 1)
                continue;
            if (collector.WrittenArrays.Contains(name))
                continue;

            if (!collector.AllowedMemberStarts.TryGetValue(name, out var members))
                continue;

            var identifierStarts = collector.IdentifierStarts[name];
            var allowedStarts = new HashSet<int>(members.Select(m => m.ObjectStart))
            {
                candidate.Id.Start
            };

            if (identifierStarts.Any(start => !allowedStarts.Contains(start)))
                continue;

            var memberEdits = new List<TextEdit>();
            var valid = true;
            foreach (var member in members)
            {
                if (member.Index < 0 || member.Index >= candidate.Elements.Count)
                {
                    valid = false;
                    break;
                }

                memberEdits.Add(new TextEdit(
                    member.Start, member.End, candidate.Elements[member.Index]));
            }

            if (!valid)
                continue;

            edits.AddRange(memberEdits);
            declarationsToRemove.Add((candidate, members));
        }

        foreach (var (candidate, members) in declarationsToRemove)
        {
            // 删除声明后，引用必须已经被全部替换；否则保留声明。
            var declarationIdStart = candidate.Id.Start;
            var remaining = collector.IdentifierStarts[candidate.Id.Name]
                .Count(start => start != declarationIdStart);
            if (remaining != members.Count)
                continue;

            edits.Add(new TextEdit(
                candidate.Declaration.Start, candidate.Declaration.End, string.Empty));
        }

        if (edits.Count == 0)
            return code;

        var inlined = ApplyEdits(code, edits);
        return JsAstValidator.IsValid(inlined, out _) ? inlined : code;
    }

    private static string ApplyEdits(string code, IEnumerable<TextEdit> edits)
    {
        var builder = new StringBuilder(code);
        foreach (var edit in edits.OrderByDescending(e => e.Start))
        {
            if (edit.Start < 0 || edit.End > builder.Length || edit.End < edit.Start)
                return code;

            builder.Remove(edit.Start, edit.End - edit.Start);
            if (edit.Replacement.Length > 0)
                builder.Insert(edit.Start, edit.Replacement);
        }

        return builder.ToString();
    }

    private readonly record struct TextEdit(int Start, int End, string Replacement);

    private readonly record struct MemberUse(int Start, int End, int ObjectStart, int Index);

    private sealed class Candidate
    {
        public required Identifier Id { get; init; }
        public required VariableDeclaration Declaration { get; init; }
        public required List<string> Elements { get; init; }
    }

    private sealed class Collector : AstVisitor
    {
        public List<Candidate> Candidates { get; } = [];
        public Dictionary<string, List<int>> IdentifierStarts { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, int> DeclarationCounts { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<MemberUse>> AllowedMemberStarts { get; } = new(StringComparer.Ordinal);
        public HashSet<string> WrittenArrays { get; } = new(StringComparer.Ordinal);
        public bool HasClass { get; private set; }
        public bool HasWith { get; private set; }
        public bool HasEvalIdentifier { get; private set; }

        private readonly string _code;

        public Collector(string code) => _code = code;

        protected override object? VisitVariableDeclaration(VariableDeclaration node)
        {
            foreach (var declarator in node.Declarations)
            {
                CollectPatternNames(declarator.Id);

                if (declarator.Id is Identifier id &&
                    declarator.Init is ArrayExpression array &&
                    node.Declarations.Count == 1 &&
                    array.Elements.All(e => e is Literal))
                {
                    Candidates.Add(new Candidate
                    {
                        Id = id,
                        Declaration = node,
                        Elements = array.Elements
                            .Select(e => Slice(_code, e!))
                            .ToList()
                    });
                }
            }

            return base.VisitVariableDeclaration(node);
        }

        private static string Slice(string code, Node node)
            => code.Substring(node.Start, node.End - node.Start);

        protected override object? VisitIdentifier(Identifier node)
        {
            if (!IdentifierStarts.TryGetValue(node.Name, out var starts))
            {
                starts = [];
                IdentifierStarts[node.Name] = starts;
            }

            starts.Add(node.Start);

            if (node.Name == "eval")
                HasEvalIdentifier = true;
            return base.VisitIdentifier(node);
        }

        protected override object? VisitMemberExpression(MemberExpression node)
        {
            if (node.Computed &&
                node.Object is Identifier id &&
                node.Property is Literal { Value: int or double } property)
            {
                var raw = property.Value!;
                if (raw is double number &&
                    (double.IsNaN(number) || number < 0 || number > int.MaxValue ||
                     number != Math.Floor(number)))
                {
                    return base.VisitMemberExpression(node);
                }

                var index = Convert.ToInt32(raw, System.Globalization.CultureInfo.InvariantCulture);
                if (!AllowedMemberStarts.TryGetValue(id.Name, out var list))
                {
                    list = [];
                    AllowedMemberStarts[id.Name] = list;
                }

                list.Add(new MemberUse(node.Start, node.End, id.Start, index));
            }

            return base.VisitMemberExpression(node);
        }

        protected override object? VisitAssignmentExpression(AssignmentExpression node)
        {
            MarkWrittenTarget(node.Left);
            return base.VisitAssignmentExpression(node);
        }

        protected override object? VisitUnaryExpression(UnaryExpression node)
        {
            if (node is UpdateExpression)
                MarkWrittenTarget(node.Argument);
            else if (node.Operator == Operator.Delete)
                MarkWrittenTarget(node.Argument);
            return base.VisitUnaryExpression(node);
        }

        private void MarkWrittenTarget(Node target)
        {
            if (target is Identifier id)
            {
                WrittenArrays.Add(id.Name);
            }
            else if (target is MemberExpression { Object: Identifier owner })
            {
                WrittenArrays.Add(owner.Name);
            }
        }

        protected override object? VisitClassDeclaration(ClassDeclaration node)
        {
            HasClass = true;
            return base.VisitClassDeclaration(node);
        }

        protected override object? VisitClassExpression(ClassExpression node)
        {
            HasClass = true;
            return base.VisitClassExpression(node);
        }

        protected override object? VisitWithStatement(WithStatement node)
        {
            HasWith = true;
            return base.VisitWithStatement(node);
        }

        private void CollectPatternNames(Node? pattern)
        {
            switch (pattern)
            {
                case Identifier identifier:
                    DeclarationCounts[identifier.Name] =
                        DeclarationCounts.GetValueOrDefault(identifier.Name) + 1;
                    break;
                case RestElement rest:
                    CollectPatternNames(rest.Argument);
                    break;
                case AssignmentPattern assignment:
                    CollectPatternNames(assignment.Left);
                    break;
                case ArrayPattern array:
                    foreach (var element in array.Elements)
                    {
                        if (element != null)
                            CollectPatternNames(element);
                    }
                    break;
                case ObjectPattern obj:
                    foreach (var property in obj.Properties)
                    {
                        if (property is Property p)
                            CollectPatternNames(p.Value);
                        else if (property is RestElement r)
                            CollectPatternNames(r.Argument);
                    }
                    break;
            }
        }
    }
}
