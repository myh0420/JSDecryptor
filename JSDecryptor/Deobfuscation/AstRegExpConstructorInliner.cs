using System.Text;
using System.Text.RegularExpressions;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 把 new RegExp("pattern", "flags") 转成正则字面量。
/// 只处理模式与 flags 都是字符串字面量的构造；模式里的 / 与行终止符会被正确转义，
/// 空模式写成 (?:)，避免生成 // 注释。动态参数、非法 flags、含反斜杠加行终止符的
/// 模式一律保留，避免改变语义。
/// </summary>
internal static class AstRegExpConstructorInliner
{
    private const string ValidFlags = "dgimsuvy";

    private static readonly Regex ShadowedRegExpPattern = new(
        @"\b(?:var|let|const|function|class)\s+RegExp\b|\(\s*RegExp\s*[,)]|\bRegExp\s*=>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Inline(string code)
    {
        if (string.IsNullOrWhiteSpace(code) ||
            !code.Contains("RegExp", StringComparison.Ordinal))
            return code;

        // 本地声明/参数叫 RegExp 时，构造函数已经不是内建对象，不能按字面量改写。
        if (ShadowedRegExpPattern.IsMatch(code))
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

    private static string? BuildLiteral(NodeList<Expression> arguments)
    {
        if (arguments.Count is 0 or > 2 ||
            arguments[0] is not StringLiteral patternLiteral)
            return null;

        var flags = string.Empty;
        if (arguments.Count == 2)
        {
            if (arguments[1] is not StringLiteral flagsLiteral)
                return null;

            flags = flagsLiteral.Value;
            if (flags.Length > 0 && !IsValidFlags(flags))
                return null;
        }

        var pattern = patternLiteral.Value;
        if (HasBackslashBeforeLineTerminator(pattern))
            return null;

        var builder = new StringBuilder("/");

        if (pattern.Length == 0)
        {
            builder.Append("(?:)");
        }
        else
        {
            var consecutiveBackslashes = 0;
            foreach (var character in pattern)
            {
                if (character == '/' && consecutiveBackslashes % 2 == 0)
                    builder.Append('\\');

                builder.Append(character switch
                {
                    '\n' => "\\n",
                    '\r' => "\\r",
                    '\u2028' => "\\u2028",
                    '\u2029' => "\\u2029",
                    _ => character.ToString()
                });

                consecutiveBackslashes = character == '\\'
                    ? consecutiveBackslashes + 1
                    : 0;
            }
        }

        builder.Append('/').Append(flags);
        return builder.ToString();
    }

    private static bool IsValidFlags(string flags)
    {
        var seen = new HashSet<char>();
        foreach (var flag in flags)
        {
            if (!ValidFlags.Contains(flag) || !seen.Add(flag))
                return false;
        }

        return true;
    }

    private static bool HasBackslashBeforeLineTerminator(string pattern)
    {
        for (var i = 0; i + 1 < pattern.Length; i++)
        {
            if (pattern[i] == '\\' && pattern[i + 1] is '\n' or '\r' or '\u2028' or '\u2029')
                return true;
        }

        return false;
    }

    private readonly record struct TextEdit(int Start, int End, string Replacement);

    private sealed class Collector : AstVisitor
    {
        public List<TextEdit> Edits { get; } = [];

        protected override object? VisitNewExpression(NewExpression node)
        {
            TryAdd(node.Callee, node.Arguments, node.Start, node.End);
            return base.VisitNewExpression(node);
        }

        protected override object? VisitCallExpression(CallExpression node)
        {
            // RegExp("a") 与 new RegExp("a") 等价。
            TryAdd(node.Callee, node.Arguments, node.Start, node.End);
            return base.VisitCallExpression(node);
        }

        private void TryAdd(Expression callee, NodeList<Expression> arguments, int start, int end)
        {
            if (callee is not Identifier { Name: "RegExp" })
                return;

            var literal = BuildLiteral(arguments);
            if (literal != null)
                Edits.Add(new TextEdit(start, end, literal));
        }
    }
}
