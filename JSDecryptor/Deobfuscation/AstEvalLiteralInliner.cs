using System.Text;
using System.Text.RegularExpressions;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 的 eval 字面量内联。只处理同时满足以下条件的直接 eval：
/// 1. 被调用者是标识符 eval，唯一实参是字符串字面量；
/// 2. eval 调用本身是 Program / 代码块 / switch case 里的整条表达式语句，
///    不能是 if/while/label 的子语句，否则展开成多条语句会改变控制流；
/// 3. 字符串内容能独立解析成脚本；
/// 4. 内容里没有声明、指令序言、eval / with / new Function，
///    避免改变作用域、严格模式或再次引入动态执行。
/// window.eval / this.eval 属于间接调用，作用域不同，不做内联。
/// </summary>
internal static class AstEvalLiteralInliner
{
    private static readonly Regex UnsafeInnerPattern = new(
        @"\b(?:var|let|const|function|class|import|export|with|eval|arguments)\b|\bnew\s+Function\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Inline(string code)
    {
        if (string.IsNullOrWhiteSpace(code) || !code.Contains("eval", StringComparison.Ordinal))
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
            builder.Insert(edit.Start, edit.Replacement);
        }

        var inlined = builder.ToString();
        return JsAstValidator.IsValid(inlined, out _) ? inlined : code;
    }

    private readonly record struct TextEdit(int Start, int End, string Replacement);

    private sealed class Collector : AstVisitor
    {
        private readonly HashSet<int> _statementContainerStarts = [];

        public List<TextEdit> Edits { get; } = [];

        protected override object? VisitBlockStatement(BlockStatement node)
        {
            RememberStatements(node.Body);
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

        protected override object? VisitExpressionStatement(ExpressionStatement node)
        {
            if (_statementContainerStarts.Contains(node.Start) &&
                node.Expression is CallExpression call &&
                call.Callee is Identifier { Name: "eval" } &&
                call.Arguments.Count == 1 &&
                call.Arguments[0] is StringLiteral literal)
            {
                var replacement = BuildReplacement(literal.Value);
                if (replacement != null)
                    Edits.Add(new TextEdit(node.Start, node.End, replacement));
            }

            return base.VisitExpressionStatement(node);
        }

        public void RememberStatements(NodeList<Statement> statements)
        {
            foreach (var statement in statements)
                _statementContainerStarts.Add(statement.Start);
        }

        private static string? BuildReplacement(string inner)
        {
            if (string.IsNullOrWhiteSpace(inner))
                return ";";

            if (UnsafeInnerPattern.IsMatch(inner))
                return null;

            Script program;
            try
            {
                program = new Parser().ParseScript(inner);
            }
            catch
            {
                return null;
            }

            // 指令序言会改变严格模式语义；单独一个字符串表达式也没有可内联的副作用。
            if (program.Body.Count == 0 ||
                program.Body.Any(statement => statement is VariableDeclaration
                    or FunctionDeclaration
                    or ClassDeclaration
                    or ImportDeclaration
                    or ExportNamedDeclaration
                    or ExportDefaultDeclaration
                    or ExportAllDeclaration))
                return null;

            if (program.Body.Any(statement =>
                    statement is ExpressionStatement { Expression: StringLiteral }))
                return null;

            // 末尾补换行，避免内容以行注释结尾时吞掉后面的代码。
            return inner + "\n";
        }
    }
}
