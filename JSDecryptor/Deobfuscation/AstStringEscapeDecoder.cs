using System.Text;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 的字符串转义还原。只处理字符串字面量内部的 \xHH、\uHHHH 和八进制转义：
/// - 按顺序扫描反斜杠，连续反斜杠不会误判；
/// - 引号、反斜杠、控制字符、行终止符、代理项保留原转义；
/// - 正则字面量、注释、模板字符串不动（模板里的 $\{ 拼接可能被改写成语义不同的插值）。
/// 修改后重新解析失败则整体回滚。
/// </summary>
internal static class AstStringEscapeDecoder
{
    public static string Decode(string code)
    {
        if (string.IsNullOrWhiteSpace(code) || !code.Contains('\\'))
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

        var decoded = builder.ToString();
        return JsAstValidator.IsValid(decoded, out _) ? decoded : code;
    }

    private static bool IsSafeDecodedChar(char character)
    {
        return character is not ('"' or '\'' or '\\' or '`') &&
               character >= 0x20 &&
               character != 0x7F &&
               character is not ('\u2028' or '\u2029') &&
               character is < '\uD800' or > '\uDFFF';
    }

    private static string DecodeContent(string content)
    {
        var builder = new StringBuilder(content.Length);
        var index = 0;

        while (index < content.Length)
        {
            var current = content[index];
            if (current != '\\' || index + 1 >= content.Length)
            {
                builder.Append(current);
                index++;
                continue;
            }

            var next = content[index + 1];

            if (next == 'x' && index + 3 < content.Length &&
                IsHex(content[index + 2]) && IsHex(content[index + 3]))
            {
                var value = (char)Convert.ToInt32(content.Substring(index + 2, 2), 16);
                if (IsSafeDecodedChar(value))
                    builder.Append(value);
                else
                    builder.Append(content, index, 4);

                index += 4;
                continue;
            }

            if (next == 'u' && index + 5 < content.Length &&
                IsHex(content[index + 2]) && IsHex(content[index + 3]) &&
                IsHex(content[index + 4]) && IsHex(content[index + 5]))
            {
                var value = (char)Convert.ToInt32(content.Substring(index + 2, 4), 16);
                if (IsSafeDecodedChar(value))
                    builder.Append(value);
                else
                    builder.Append(content, index, 6);

                index += 6;
                continue;
            }

            if (next is >= '0' and <= '7')
            {
                var length = 1;
                while (length < 3 && index + 1 + length < content.Length &&
                       content[index + 1 + length] is >= '0' and <= '7')
                    length++;

                var value = Convert.ToInt32(content.Substring(index + 1, length), 8);
                if (value <= 0xFF && IsSafeDecodedChar((char)value))
                {
                    builder.Append((char)value);
                    index += length + 1;
                }
                else
                {
                    builder.Append(content, index, length + 1);
                    index += length + 1;
                }

                continue;
            }

            // \n、\t、\\、\'、\"、\0、行延续等保持原样。
            builder.Append(content, index, 2);
            index += 2;
        }

        return builder.ToString();
    }

    private static bool IsHex(char character)
        => character is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';

    private readonly record struct TextEdit(int Start, int End, string Replacement);

    private sealed class Collector : AstVisitor
    {
        private readonly string _code;

        public Collector(string code) => _code = code;

        public List<TextEdit> Edits { get; } = [];

        protected override object? VisitLiteral(Literal node)
        {
            if (node is StringLiteral literal && literal.Start >= 0 && literal.End <= _code.Length)
            {
                var start = literal.Start;
                var end = literal.End;
                var quote = _code[start];

                if ((quote == '\'' || quote == '"') && end - start >= 2)
                {
                    var content = _code.Substring(start + 1, end - start - 2);
                    var decoded = DecodeContent(content);
                    if (!string.Equals(content, decoded, StringComparison.Ordinal))
                        Edits.Add(new TextEdit(start, end, $"{quote}{decoded}{quote}"));
                }
            }

            return base.VisitLiteral(node);
        }
    }
}
