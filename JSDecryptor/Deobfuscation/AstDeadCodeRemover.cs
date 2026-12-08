using System.Text;
using System.Text.RegularExpressions;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 的保守死代码消除。只处理两类可以证明语义等价的形态：
/// 1. 条件为布尔常量（含 !0 / !1）的 if，折叠为实际执行的分支；
/// 2. 同一语句块中 return / throw / break / continue 之后、且只含表达式语句的不可达尾部。
/// 任何可能影响声明提升（var/let/const/function/class）、动态作用域（eval/with）
/// 或解析失败的情况都直接回滚原文。
/// </summary>
internal static class AstDeadCodeRemover
{
    private static readonly Regex DynamicScopePattern = new(
        @"(?:\beval\s*\(|\bwith\s*\(|\bnew\s+Function\s*\()",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DeclarationPattern = new(
        @"\b(?:var|let|const|function|class)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Remove(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return code;

        // eval / with / new Function 能按名字访问作用域，删除“未使用”代码不再安全。
        if (DynamicScopePattern.IsMatch(code))
            return code;

        var current = code;

        // 折叠和尾部删除分开做，每轮重新解析，避免编辑区间互相覆盖。
        for (var pass = 0; pass < 3; pass++)
        {
            var next = FoldConstantConditions(current);
            next = RemoveUnreachableTails(next);

            if (string.Equals(next, current, StringComparison.Ordinal))
                break;

            if (!JsAstValidator.IsValid(next, out _))
                return code;

            current = next;
        }

        return current;
    }

    /// <summary>
    /// 折叠条件为布尔常量的三元表达式：`true ? a : b` → `a`，`false ? a : b` → `b`。
    /// 只处理表达式本身，不改变声明结构；结果由调用方统一做语法校验。
    /// </summary>
    public static string SimplifyConditionals(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return code;

        if (DynamicScopePattern.IsMatch(code))
            return code;

        if (!TryParse(code, out var script))
            return code;

        var collector = new ConditionalCollector();
        collector.Visit(script);

        if (collector.Conditionals.Count == 0)
            return code;

        var edits = new List<TextEdit>();
        foreach (var node in collector.Conditionals.OrderByDescending(n => n.Start))
        {
            if (!TryEvaluateBoolean(node.Test, out var condition))
                continue;

            var kept = condition ? node.Consequent : node.Alternate;
            edits.Add(new TextEdit(node.Start, node.End, Slice(code, kept)));
        }

        return ApplyEdits(code, edits);
    }

    private static string FoldConstantConditions(string code)
    {
        if (!TryParse(code, out var script))
            return code;

        var collector = new IfCollector();
        collector.Visit(script);

        if (collector.Ifs.Count == 0)
            return code;

        var edits = new List<TextEdit>();

        // 从后往前改，前面的节点偏移不会被破坏。
        foreach (var node in collector.Ifs.OrderByDescending(n => n.Start))
        {
            if (!TryEvaluateBoolean(node.Test, out var condition))
                continue;

            var kept = condition ? node.Consequent : node.Alternate;
            var removed = condition ? node.Alternate : node.Consequent;

            // 被删掉的分支里只要有声明，就会改变 var/function 的提升结果，放弃。
            if (removed != null && ContainsDeclaration(code, removed))
                continue;
            if (kept != null && kept is FunctionDeclaration or ClassDeclaration)
                continue;

            // 没有保留分支时不能直接删成空串：if 可能是无花括号的单条语句体，
            // 删空会留下 `if(x)` 这种非法结构。用空语句占位，任何语句位置都合法。
            var replacement = kept == null ? ";" : Slice(code, kept);
            edits.Add(new TextEdit(node.Start, node.End, replacement));
        }

        return ApplyEdits(code, edits);
    }

    private static string RemoveUnreachableTails(string code)
    {
        if (!TryParse(code, out var script))
            return code;

        var collector = new BodyCollector();
        collector.Bodies.Add([.. script.Body]);
        collector.Visit(script);

        var edits = new List<TextEdit>();

        foreach (var body in collector.Bodies)
        {
            var abruptIndex = -1;
            for (var i = 0; i < body.Count; i++)
            {
                if (body[i] is ReturnStatement or ThrowStatement or BreakStatement or ContinueStatement)
                {
                    abruptIndex = i;
                    break;
                }
            }

            if (abruptIndex < 0 || abruptIndex == body.Count - 1)
                continue;

            var tail = body.Skip(abruptIndex + 1).ToList();

            // 只删纯表达式/空语句，避免碰到任何声明提升或标签语义。
            if (tail.Any(s => s is not (ExpressionStatement or EmptyStatement or DebuggerStatement)))
                continue;

            var start = tail[0].Start;
            var end = tail[^1].End;
            if (end <= start)
                continue;

            edits.Add(new TextEdit(start, end, string.Empty));
        }

        // 嵌套块的尾部可能被外层尾部覆盖，重叠时只保留外层那一条。
        var selected = new List<TextEdit>();
        foreach (var edit in edits
                     .GroupBy(e => (e.Start, e.End))
                     .Select(g => g.First())
                     .OrderBy(e => e.Start)
                     .ThenByDescending(e => e.End))
        {
            if (selected.Any(s => edit.Start < s.End && s.Start < edit.End))
                continue;

            selected.Add(edit);
        }

        return ApplyEdits(code, selected);
    }

    private static bool TryEvaluateBoolean(Expression test, out bool value)
    {
        switch (test)
        {
            case Literal { Value: bool b }:
                value = b;
                return true;

            case Literal { Value: int i }:
                value = i != 0;
                return true;

            case Literal { Value: double d }:
                value = d != 0;
                return true;

            case UnaryExpression { Operator: Operator.LogicalNot } unary:
                if (TryEvaluateBoolean(unary.Argument, out var inner))
                {
                    value = !inner;
                    return true;
                }
                break;

            case SequenceExpression sequence when sequence.Expressions.Count > 0:
                return TryEvaluateBoolean(
                    sequence.Expressions[sequence.Expressions.Count - 1], out value);
        }

        value = false;
        return false;
    }

    private static bool ContainsDeclaration(string code, Node node)
    {
        return DeclarationPattern.IsMatch(Slice(code, node));
    }

    private static string Slice(string code, Node node)
    {
        if (node.Start < 0 || node.End > code.Length || node.End <= node.Start)
            return string.Empty;

        return code.Substring(node.Start, node.End - node.Start);
    }

    private static bool TryParse(string code, out Script script)
    {
        try
        {
            script = new Parser().ParseScript(code);
            return true;
        }
        catch
        {
            script = null!;
            return false;
        }
    }

    private static string ApplyEdits(string code, IEnumerable<TextEdit> edits)
    {
        var ordered = edits.OrderByDescending(e => e.Start).ToList();
        if (ordered.Count == 0)
            return code;

        var builder = new StringBuilder(code);
        foreach (var edit in ordered)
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

    private sealed class IfCollector : AstVisitor
    {
        public List<IfStatement> Ifs { get; } = [];

        protected override object? VisitIfStatement(IfStatement node)
        {
            Ifs.Add(node);
            return base.VisitIfStatement(node);
        }
    }

    private sealed class ConditionalCollector : AstVisitor
    {
        public List<ConditionalExpression> Conditionals { get; } = [];

        protected override object? VisitConditionalExpression(ConditionalExpression node)
        {
            Conditionals.Add(node);
            return base.VisitConditionalExpression(node);
        }
    }

    private sealed class BodyCollector : AstVisitor
    {
        public List<List<Statement>> Bodies { get; } = [];

        protected override object? VisitBlockStatement(BlockStatement node)
        {
            Bodies.Add([.. node.Body]);
            return base.VisitBlockStatement(node);
        }

        protected override object? VisitFunctionBody(FunctionBody node)
        {
            Bodies.Add([.. node.Body]);
            return base.VisitFunctionBody(node);
        }
    }
}
