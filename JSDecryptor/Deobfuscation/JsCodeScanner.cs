using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// JavaScript 轻量扫描器。
/// 只做两件低风险的事：
/// 1) 在字符串/注释之外执行正则替换，避免改坏字面量；
/// 2) 校验变换后的括号与引号是否仍然闭合，失败时调用方可以回滚。
/// 不做完整语法解析，复杂变换仍应交给 AST。
/// </summary>
internal static class JsCodeScanner
{
    // 这些关键字后面的 / 一定开始一个正则，而不是除法。
    private static readonly HashSet<string> RegexPrefixKeywords = new(StringComparer.Ordinal)
    {
        "return", "typeof", "instanceof", "in", "of", "new", "delete", "void",
        "throw", "case", "do", "else", "yield", "await"
    };

    /// <summary>
    /// 只在字符串/注释之外应用正则替换。
    /// </summary>
    public static string ReplaceOutsideLiterals(string code, Regex pattern, MatchEvaluator evaluator)
    {
        if (string.IsNullOrEmpty(code))
            return code;

        var ranges = GetLiteralRanges(code);
        var matches = pattern.Matches(code);
        if (matches.Count == 0)
            return code;

        var builder = new StringBuilder(code.Length);
        var cursor = 0;

        foreach (Match match in matches)
        {
            if (match.Index < cursor || IsInsideLiteral(match.Index, ranges))
                continue;

            builder.Append(code, cursor, match.Index - cursor);
            builder.Append(evaluator(match));
            cursor = match.Index + match.Length;
        }

        builder.Append(code, cursor, code.Length - cursor);
        return builder.ToString();
    }

    /// <summary>
    /// 只在正则字面量之外应用替换（字符串内部仍然处理）。
    /// 用于 \xXX / \uXXXX 还原：字符串里的转义要还原，正则里的 \x2F 还原成 / 会破坏分隔符。
    /// </summary>
    public static string ReplaceOutsideRegex(string code, Regex pattern, MatchEvaluator evaluator)
    {
        if (string.IsNullOrEmpty(code))
            return code;

        var ranges = GetRegexRanges(code);
        var matches = pattern.Matches(code);
        if (matches.Count == 0)
            return code;

        var builder = new StringBuilder(code.Length);
        var cursor = 0;

        foreach (Match match in matches)
        {
            if (match.Index < cursor || IsInsideLiteral(match.Index, ranges))
                continue;

            builder.Append(code, cursor, match.Index - cursor);
            builder.Append(evaluator(match));
            cursor = match.Index + match.Length;
        }

        builder.Append(code, cursor, code.Length - cursor);
        return builder.ToString();
    }

    /// <summary>
    /// 校验括号是否配对、字符串与注释是否闭合。
    /// 遇到无法确定的情况返回 false，由调用方选择保留原文。
    /// </summary>
    public static bool HasBalancedDelimiters(string code)
    {
        if (string.IsNullOrEmpty(code))
            return true;

        var stack = new Stack<char>();
        var index = 0;

        while (index < code.Length)
        {
            var current = code[index];

            if (current is '\'' or '"' or '`')
            {
                if (!TrySkipString(code, ref index, current))
                    return false;
                continue;
            }

            if (current == '/' && index + 1 < code.Length)
            {
                var next = code[index + 1];
                if (next == '/')
                {
                    index += 2;
                    while (index < code.Length && code[index] != '\n')
                        index++;
                    continue;
                }

                if (next == '*')
                {
                    var end = code.IndexOf("*/", index + 2, StringComparison.Ordinal);
                    if (end < 0)
                        return false;
                    index = end + 2;
                    continue;
                }

                // 正则里的 [ { ( 不参与括号配对，/[{]/ 是合法正则。
                if (CanStartRegex(code, index) && TrySkipRegex(code, ref index))
                    continue;
            }

            switch (current)
            {
                case '(':
                case '[':
                case '{':
                    stack.Push(current);
                    break;
                case ')':
                    if (stack.Count == 0 || stack.Pop() != '(')
                        return false;
                    break;
                case ']':
                    if (stack.Count == 0 || stack.Pop() != '[')
                        return false;
                    break;
                case '}':
                    if (stack.Count == 0 || stack.Pop() != '{')
                        return false;
                    break;
            }

            index++;
        }

        return stack.Count == 0;
    }

    private static bool TrySkipString(string code, ref int index, char quote)
    {
        index++;

        while (index < code.Length)
        {
            var current = code[index];

            if (current == '\\')
            {
                index += 2;
                continue;
            }

            if (current == quote)
            {
                index++;
                return true;
            }

            if (current == '\n' && quote != '`')
                return false;

            index++;
        }

        return false;
    }

    private static List<(int Start, int End)> GetLiteralRanges(string code)
    {
        var ranges = new List<(int Start, int End)>();
        var index = 0;

        while (index < code.Length)
        {
            var current = code[index];

            if (current is '\'' or '"' or '`')
            {
                var start = index;
                var quote = current;
                index++;

                while (index < code.Length)
                {
                    if (code[index] == '\\')
                    {
                        index += 2;
                        continue;
                    }

                    if (code[index] == quote)
                    {
                        index++;
                        break;
                    }

                    index++;
                }

                ranges.Add((start, index));
                continue;
            }

            if (current == '/' && index + 1 < code.Length)
            {
                var next = code[index + 1];

                if (next == '/')
                {
                    var start = index;
                    index += 2;
                    while (index < code.Length && code[index] != '\n')
                        index++;
                    ranges.Add((start, index));
                    continue;
                }

                if (next == '*')
                {
                    var start = index;
                    var end = code.IndexOf("*/", index + 2, StringComparison.Ordinal);
                    index = end < 0 ? code.Length : end + 2;
                    ranges.Add((start, index));
                    continue;
                }

                // 正则字面量也要整体跳过：/a==b/ 里加空格会改变匹配语义。
                var regexStart = index;
                if (CanStartRegex(code, index) && TrySkipRegex(code, ref index))
                {
                    ranges.Add((regexStart, index));
                    continue;
                }
            }

            index++;
        }

        return ranges;
    }

    /// <summary>
    /// 只收集正则字面量区间（字符串/注释会被跳过，不进入结果）。
    /// </summary>
    private static List<(int Start, int End)> GetRegexRanges(string code)
    {
        var ranges = new List<(int Start, int End)>();
        var index = 0;

        while (index < code.Length)
        {
            var current = code[index];

            if (current is '\'' or '"' or '`')
            {
                if (!TrySkipString(code, ref index, current))
                    break;
                continue;
            }

            if (current == '/' && index + 1 < code.Length)
            {
                var next = code[index + 1];

                if (next == '/')
                {
                    index += 2;
                    while (index < code.Length && code[index] != '\n')
                        index++;
                    continue;
                }

                if (next == '*')
                {
                    var end = code.IndexOf("*/", index + 2, StringComparison.Ordinal);
                    index = end < 0 ? code.Length : end + 2;
                    continue;
                }

                var start = index;
                if (CanStartRegex(code, index) && TrySkipRegex(code, ref index))
                {
                    ranges.Add((start, index));
                    continue;
                }
            }

            index++;
        }

        return ranges;
    }

    /// <summary>
    /// 判断 / 是否可能开始一个正则：前一个有效 token 是运算符、关键字或行首。
    /// 拿不准时偏向“是正则”——误判为除法只会少改一点空白，误判为正则却会改坏匹配。
    /// </summary>
    private static bool CanStartRegex(string code, int slashIndex)
    {
        var i = slashIndex - 1;
        while (i >= 0 && char.IsWhiteSpace(code[i]))
            i--;

        if (i < 0)
            return true;

        var previous = code[i];

        // 表达式结束后紧跟 /，几乎都是除法：x / 2、(a+b) / 2、arr[0] / 2。
        if (previous is ')' or ']')
            return false;

        if (char.IsLetterOrDigit(previous) || previous is '_' or '$')
        {
            var end = i + 1;
            while (i >= 0 && (char.IsLetterOrDigit(code[i]) || code[i] is '_' or '$'))
                i--;

            return RegexPrefixKeywords.Contains(code[(i + 1)..end]);
        }

        if (previous is '\'' or '"' or '`')
            return false;

        return true;
    }

    /// <summary>
    /// 跳过一段正则字面量（含字符类与 flags）。失败时回退到起始位置。
    /// </summary>
    private static bool TrySkipRegex(string code, ref int index)
    {
        var start = index;
        index++; // 开头的 /

        var inCharacterClass = false;

        while (index < code.Length)
        {
            var current = code[index];

            if (current == '\\')
            {
                index += 2;
                continue;
            }

            if (current is '\n' or '\r')
                break;

            if (current == '[')
            {
                inCharacterClass = true;
            }
            else if (current == ']')
            {
                inCharacterClass = false;
            }
            else if (current == '/' && !inCharacterClass)
            {
                index++;
                while (index < code.Length && char.IsLetter(code[index]))
                    index++;
                return true;
            }

            index++;
        }

        index = start;
        return false;
    }

    /// <summary>
    /// 判断指定位置是否位于字符串或注释内部。
    /// </summary>
    public static bool IsInsideStringOrComment(string code, int position)
    {
        if (string.IsNullOrEmpty(code) || position < 0 || position >= code.Length)
            return false;

        return IsInsideLiteral(position, GetLiteralRanges(code));
    }

    private static bool IsInsideLiteral(int position, List<(int Start, int End)> ranges)
    {
        foreach (var (start, end) in ranges)
        {
            if (position < start)
                return false;

            if (position < end)
                return true;
        }

        return false;
    }
}
