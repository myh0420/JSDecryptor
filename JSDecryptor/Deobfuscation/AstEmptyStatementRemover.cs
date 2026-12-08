using System.Text;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 删除空块与空语句。只处理“语句列表里的整条语句”：
/// Program、函数体、代码块、switch case 的语句列表。
/// if / for / while / do / label 的子语句即使为空也保留，
/// 因为删掉会让后面的语句变成新的循环体或条件分支体。
/// 空对象字面量 {} 是表达式，不属于语句块，不会被误删。
/// </summary>
internal static class AstEmptyStatementRemover
{
    public static string Remove(string code)
    {
        if (string.IsNullOrWhiteSpace(code) ||
            (!code.Contains("{}", StringComparison.Ordinal) &&
             !code.Contains(";", StringComparison.Ordinal)))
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

        var collector = new Collector();
        collector.RememberStatements(script.Body);
        collector.Visit(script);

        if (collector.Edits.Count == 0)
            return code;

        var builder = new StringBuilder(code);
        foreach (var edit in collector.Edits.OrderByDescending(e => e.Start))
        {
            if (edit.Start < 0 || edit.End > builder.Length || edit.End < edit.Start)
                return code;

            builder.Remove(edit.Start, edit.End - edit.Start);
        }

        var result = builder.ToString();
        return JsAstValidator.IsValid(result, out _) ? result : code;
    }

    private readonly record struct TextEdit(int Start, int End);

    private sealed class Collector : AstVisitor
    {
        private readonly HashSet<int> _statementStarts = [];

        public List<TextEdit> Edits { get; } = [];

        public void RememberStatements(NodeList<Statement> statements)
        {
            foreach (var statement in statements)
                _statementStarts.Add(statement.Start);
        }

        protected override object? VisitBlockStatement(BlockStatement node)
        {
            RememberStatements(node.Body);
            if (node.Body.Count == 0 && _statementStarts.Contains(node.Start))
                Edits.Add(new TextEdit(node.Start, node.End));

            return base.VisitBlockStatement(node);
        }

        protected override object? VisitFunctionBody(FunctionBody node)
        {
            RememberStatements(node.Body);
            return base.VisitFunctionBody(node);
        }

        protected override object? VisitSwitchCase(SwitchCase node)
        {
            RememberStatements(node.Consequent);
            return base.VisitSwitchCase(node);
        }

        protected override object? VisitEmptyStatement(EmptyStatement node)
        {
            if (_statementStarts.Contains(node.Start))
                Edits.Add(new TextEdit(node.Start, node.End));

            return base.VisitEmptyStatement(node);
        }
    }
}
