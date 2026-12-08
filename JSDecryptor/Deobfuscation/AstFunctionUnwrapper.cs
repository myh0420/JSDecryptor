using System.Text;
using System.Text.RegularExpressions;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 的零参函数解包。只处理同时满足以下条件的函数声明：
/// 1. 零参数、非 async / generator；
/// 2. 函数体不含 return / throw / 声明 / this / arguments / yield / await；
/// 3. 全文只声明一次；
/// 4. 除声明处外，每一次出现都是零实参调用 `f()`，没有把函数当值传递；
/// 5. 不含 eval / with / new Function / class。
/// 单表达式函数体替换为 `(expr)`；多语句函数体只在调用本身是整条表达式语句时替换为块。
/// </summary>
internal static class AstFunctionUnwrapper
{
    private static readonly Regex DynamicScopePattern = new(
        @"(?:\beval\s*\(|\bwith\s*\(|\bnew\s+Function\s*\()",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex UnsafeBodyPattern = new(
        @"\b(?:return|throw|var|let|const|function|class|this|arguments|yield|await)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Unwrap(string code)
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

        foreach (var candidate in collector.Candidates)
        {
            var name = candidate.Name;

            if (collector.DeclarationCounts.GetValueOrDefault(name) != 1)
                continue;

            if (!collector.Calls.TryGetValue(name, out var calls) || calls.Count == 0)
                continue;

            // 递归调用无法用“把函数体搬到调用点”的方式展开。
            if (calls.Any(c => c.Start >= candidate.DeclarationStart &&
                               c.End <= candidate.DeclarationEnd))
                continue;

            var allowedStarts = new HashSet<int>(calls.Select(c => c.CalleeStart))
            {
                candidate.DeclarationIdStart
            };

            if (collector.IdentifierStarts[name].Any(start => !allowedStarts.Contains(start)))
                continue;

            var replacement = BuildReplacement(candidate, calls, collector.StatementCallStarts);
            if (replacement == null)
                continue;

            foreach (var call in calls)
                edits.Add(new TextEdit(call.Start, call.End, replacement.Value.ForCall(call)));

            edits.Add(new TextEdit(
                candidate.DeclarationStart, candidate.DeclarationEnd, string.Empty));
        }

        if (edits.Count == 0)
            return code;

        var unwrapped = ApplyEdits(code, edits);
        return JsAstValidator.IsValid(unwrapped, out _) ? unwrapped : code;
    }

    private static Replacement? BuildReplacement(
        Candidate candidate,
        List<CallUse> calls,
        HashSet<int> statementCallStarts)
    {
        if (candidate.Statements.Count == 0)
        {
            var allStatementCalls = calls.All(call => statementCallStarts.Contains(call.Start));
            return allStatementCalls
                ? new Replacement(null, " ;", null)
                : new Replacement("undefined", null, null);
        }

        if (candidate.Statements.Count == 1 &&
            candidate.Statements[0] is ExpressionStatement expression)
        {
            var text = $"({Slice(candidate.Code, expression.Expression)})";
            return new Replacement(text, null, null);
        }

        // 多语句函数体只能放在语句位置：调用必须是整条表达式语句，
        // 否则 `(a(); b())` 这种表达式不成立。
        if (calls.Any(call => !statementCallStarts.Contains(call.Start)))
            return null;

        var body = candidate.BodyStart == candidate.BodyEnd
            ? string.Empty
            : candidate.Code.Substring(candidate.BodyStart, candidate.BodyEnd - candidate.BodyStart);
        return new Replacement(null, null, body);
    }

    private static string Slice(string code, Node node)
        => code.Substring(node.Start, node.End - node.Start);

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

    private readonly record struct CallUse(int Start, int End, int CalleeStart);

    private sealed class Candidate
    {
        public required string Name { get; init; }
        public required string Code { get; init; }
        public required int DeclarationIdStart { get; init; }
        public required int DeclarationStart { get; init; }
        public required int DeclarationEnd { get; init; }
        public required List<Statement> Statements { get; init; }
        public required int BodyStart { get; init; }
        public required int BodyEnd { get; init; }
    }

    private readonly record struct Replacement(string? ExpressionText, string? ExpressionStatementText, string? BlockText)
    {
        public string ForCall(CallUse call)
        {
            if (ExpressionText != null)
                return ExpressionText;
            if (ExpressionStatementText != null)
                return ExpressionStatementText;
            return $"{{{BlockText}}}";
        }
    }

    private sealed class Collector : AstVisitor
    {
        private readonly string _code;

        public List<Candidate> Candidates { get; } = [];
        public Dictionary<string, List<int>> IdentifierStarts { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, int> DeclarationCounts { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<CallUse>> Calls { get; } = new(StringComparer.Ordinal);
        public HashSet<int> StatementCallStarts { get; } = [];
        public bool HasClass { get; private set; }
        public bool HasWith { get; private set; }
        public bool HasEvalIdentifier { get; private set; }

        public Collector(string code) => _code = code;

        protected override object? VisitFunctionDeclaration(FunctionDeclaration node)
        {
            if (node.Id != null)
            {
                AddDeclaration(node.Id.Name);

                if (node.Params.Count == 0 &&
                    !node.Async &&
                    !node.Generator &&
                    !UnsafeBodyPattern.IsMatch(Slice(_code, node.Body)))
                {
                    var statements = node.Body.Body;
                    Candidates.Add(new Candidate
                    {
                        Name = node.Id.Name,
                        Code = _code,
                        DeclarationIdStart = node.Id.Start,
                        DeclarationStart = node.Start,
                        DeclarationEnd = node.End,
                        Statements = [.. statements],
                        BodyStart = statements.Count == 0 ? node.Body.Start : statements[0].Start,
                        BodyEnd = statements.Count == 0 ? node.Body.Start : statements[^1].End
                    });
                }
            }

            return base.VisitFunctionDeclaration(node);
        }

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

        protected override object? VisitCallExpression(CallExpression node)
        {
            if (node.Callee is Identifier id && node.Arguments.Count == 0)
            {
                if (!Calls.TryGetValue(id.Name, out var calls))
                {
                    calls = [];
                    Calls[id.Name] = calls;
                }

                calls.Add(new CallUse(node.Start, node.End, id.Start));
            }

            return base.VisitCallExpression(node);
        }

        protected override object? VisitExpressionStatement(ExpressionStatement node)
        {
            if (node.Expression is CallExpression)
                StatementCallStarts.Add(node.Expression.Start);
            return base.VisitExpressionStatement(node);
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

        private static string Slice(string code, Node node)
            => code.Substring(node.Start, node.End - node.Start);

        private void AddDeclaration(string name)
            => DeclarationCounts[name] = DeclarationCounts.GetValueOrDefault(name) + 1;
    }
}
