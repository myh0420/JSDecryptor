using System.Text;
using System.Text.RegularExpressions;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 的保守常量传播。只替换同时满足以下条件的函数内变量：
/// 1. 单声明符、字面量初始化；
/// 2. 全文只声明一次（无遮蔽、无重复声明）；
/// 3. 从未被赋值、自增自减或作为 for-in/of 的写入目标；
/// 4. 每一次引用都位于声明之后，且是普通标识符（不是属性名、对象键、标签）；
/// 5. 不含 eval / with / new Function / class / 模块语法。
/// 任何一条不满足就保留原变量。
/// </summary>
internal static class AstConstantPropagator
{
    private static readonly Regex DynamicScopePattern = new(
        @"(?:\beval\s*\(|\bwith\s*\(|\bnew\s+Function\s*\()",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Propagate(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return code;

        if (DynamicScopePattern.IsMatch(code))
            return code;

        var tokens = new List<Token>();
        Script script;
        try
        {
            var options = new ParserOptions { OnToken = (in Token token) => tokens.Add(token) };
            script = new Parser(options).ParseScript(code);
        }
        catch
        {
            return code;
        }

        var collector = new Collector(code);
        collector.Visit(script);

        if (collector.HasClass || collector.HasWith || collector.HasEvalIdentifier ||
            collector.HasModuleSyntax || collector.HasMetaProperty)
            return code;

        var edits = new List<TextEdit>();

        foreach (var candidate in collector.Candidates)
        {
            var name = candidate.Id.Name;

            // 顶层 var/let 可能被其它脚本或全局对象观察到，不传播。
            if (!candidate.InsideFunction)
                continue;

            if (collector.DeclarationCounts.GetValueOrDefault(name) != 1)
                continue;

            if (collector.WrittenNames.Contains(name))
                continue;

            // 所有词法出现都必须能对应到普通标识符节点，并且都在声明之后。
            var tokenMatches = tokens
                .Where(t => t.Kind == TokenKind.Identifier &&
                            Slice(code, t) == name &&
                            !collector.ExcludedStarts.Contains(t.Start))
                .ToList();

            var identifiers = collector.Identifiers
                .Where(i => i.Name == name && !collector.ExcludedStarts.Contains(i.Start))
                .ToList();

            if (tokenMatches.Count == 0 || identifiers.Count != tokenMatches.Count)
                continue;

            if (identifiers.Any(i => i.Start <= candidate.Id.Start && i.Start != candidate.Id.Start))
                continue;

            if (identifiers.Any(i => i.Start != candidate.Id.Start && i.Start < candidate.StatementEnd))
                continue;

            foreach (var identifier in identifiers)
            {
                if (identifier.Start == candidate.Id.Start)
                    continue;

                edits.Add(new TextEdit(identifier.Start, identifier.End, candidate.LiteralText));
            }
        }

        if (edits.Count == 0)
            return code;

        var propagated = ApplyEdits(code, edits);
        return JsAstValidator.IsValid(propagated, out _) ? propagated : code;
    }

    private static string Slice(string code, Token token)
        => code.Substring(token.Start, token.End - token.Start);

    private static string ApplyEdits(string code, IEnumerable<TextEdit> edits)
    {
        var builder = new StringBuilder(code);
        foreach (var edit in edits.OrderByDescending(e => e.Start))
        {
            if (edit.Start < 0 || edit.End > builder.Length || edit.End < edit.Start)
                return code;

            builder.Remove(edit.Start, edit.End - edit.Start);
            builder.Insert(edit.Start, edit.Replacement);
        }

        return builder.ToString();
    }

    private readonly record struct TextEdit(int Start, int End, string Replacement);

    private sealed class Candidate
    {
        public required Identifier Id { get; init; }
        public required string LiteralText { get; init; }
        public required int StatementEnd { get; init; }
        public bool InsideFunction { get; init; }
    }

    private sealed class Collector : AstVisitor
    {
        private readonly string _code;
        private int _functionDepth;

        public Collector(string code) => _code = code;

        public List<Candidate> Candidates { get; } = [];
        public List<Identifier> Identifiers { get; } = [];
        public HashSet<int> ExcludedStarts { get; } = [];
        public Dictionary<string, int> DeclarationCounts { get; } = new(StringComparer.Ordinal);
        public HashSet<string> WrittenNames { get; } = new(StringComparer.Ordinal);
        public bool HasClass { get; private set; }
        public bool HasWith { get; private set; }
        public bool HasEvalIdentifier { get; private set; }
        public bool HasModuleSyntax { get; private set; }
        public bool HasMetaProperty { get; private set; }

        protected override object? VisitVariableDeclaration(VariableDeclaration node)
        {
            foreach (var declarator in node.Declarations)
            {
                CollectPatternNames(declarator.Id);

                if (declarator.Id is Identifier id &&
                    declarator.Init is Literal &&
                    node.Declarations.Count == 1)
                {
                    Candidates.Add(new Candidate
                    {
                        Id = id,
                        LiteralText = SliceCode(declarator.Init),
                        StatementEnd = node.End,
                        InsideFunction = _functionDepth > 0
                    });
                }
            }

            return base.VisitVariableDeclaration(node);
        }

        private string SliceCode(Node node)
            => _code.Substring(node.Start, node.End - node.Start);

        protected override object? VisitFunctionDeclaration(FunctionDeclaration node)
        {
            if (node.Id != null)
                AddDeclaration(node.Id.Name);

            return VisitFunction(node.Params, () => base.VisitFunctionDeclaration(node));
        }

        protected override object? VisitFunctionExpression(FunctionExpression node)
            => VisitFunction(node.Params, () => base.VisitFunctionExpression(node));

        protected override object? VisitArrowFunctionExpression(ArrowFunctionExpression node)
            => VisitFunction(node.Params, () => base.VisitArrowFunctionExpression(node));

        private object? VisitFunction(IEnumerable<Node> parameters, Func<object?> visit)
        {
            foreach (var parameter in parameters)
                CollectPatternNames(parameter);

            _functionDepth++;
            try
            {
                return visit();
            }
            finally
            {
                _functionDepth--;
            }
        }

        protected override object? VisitIdentifier(Identifier node)
        {
            Identifiers.Add(node);
            if (node.Name == "eval")
                HasEvalIdentifier = true;
            return base.VisitIdentifier(node);
        }

        protected override object? VisitMemberExpression(MemberExpression node)
        {
            if (!node.Computed && node.Property is Identifier property)
                ExcludedStarts.Add(property.Start);
            return base.VisitMemberExpression(node);
        }

        protected override object? VisitObjectProperty(ObjectProperty node)
        {
            if (!node.Computed && node.Key is Identifier key)
                ExcludedStarts.Add(key.Start);
            return base.VisitObjectProperty(node);
        }

        protected override object? VisitAssignmentProperty(AssignmentProperty node)
        {
            if (!node.Computed && node.Key is Identifier key)
                ExcludedStarts.Add(key.Start);
            return base.VisitAssignmentProperty(node);
        }

        protected override object? VisitLabeledStatement(LabeledStatement node)
        {
            ExcludedStarts.Add(node.Label.Start);
            return base.VisitLabeledStatement(node);
        }

        protected override object? VisitBreakStatement(BreakStatement node)
        {
            if (node.Label != null)
                ExcludedStarts.Add(node.Label.Start);
            return base.VisitBreakStatement(node);
        }

        protected override object? VisitContinueStatement(ContinueStatement node)
        {
            if (node.Label != null)
                ExcludedStarts.Add(node.Label.Start);
            return base.VisitContinueStatement(node);
        }

        protected override object? VisitAssignmentExpression(AssignmentExpression node)
        {
            if (node.Left is Identifier id)
                WrittenNames.Add(id.Name);
            return base.VisitAssignmentExpression(node);
        }

        protected override object? VisitUnaryExpression(UnaryExpression node)
        {
            if (node is UpdateExpression { Argument: Identifier id })
                WrittenNames.Add(id.Name);
            return base.VisitUnaryExpression(node);
        }

        protected override object? VisitForInStatement(ForInStatement node)
        {
            if (node.Left is Identifier id)
                WrittenNames.Add(id.Name);
            return base.VisitForInStatement(node);
        }

        protected override object? VisitForOfStatement(ForOfStatement node)
        {
            if (node.Left is Identifier id)
                WrittenNames.Add(id.Name);
            return base.VisitForOfStatement(node);
        }

        protected override object? VisitWithStatement(WithStatement node)
        {
            HasWith = true;
            return base.VisitWithStatement(node);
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

        protected override object? VisitMetaProperty(MetaProperty node)
        {
            HasMetaProperty = true;
            return base.VisitMetaProperty(node);
        }

        protected override object? VisitImportDeclaration(ImportDeclaration node)
        {
            HasModuleSyntax = true;
            return base.VisitImportDeclaration(node);
        }

        protected override object? VisitExportNamedDeclaration(ExportNamedDeclaration node)
        {
            HasModuleSyntax = true;
            return base.VisitExportNamedDeclaration(node);
        }

        protected override object? VisitExportDefaultDeclaration(ExportDefaultDeclaration node)
        {
            HasModuleSyntax = true;
            return base.VisitExportDefaultDeclaration(node);
        }

        protected override object? VisitExportAllDeclaration(ExportAllDeclaration node)
        {
            HasModuleSyntax = true;
            return base.VisitExportAllDeclaration(node);
        }

        private void CollectPatternNames(Node? pattern)
        {
            switch (pattern)
            {
                case Identifier identifier:
                    AddDeclaration(identifier.Name);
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

        private void AddDeclaration(string name)
            => DeclarationCounts[name] = DeclarationCounts.GetValueOrDefault(name) + 1;
    }
}
