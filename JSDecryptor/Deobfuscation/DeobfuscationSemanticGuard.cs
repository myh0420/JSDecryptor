using System.Text;

namespace JSDecryptor.Deobfuscation
{
    /// <summary>
    /// 反混淆语义护栏。
    /// 正则级变换只保证“语法还合法”，不代表语义没被改坏。这里以字符串字面量为
    /// 最小语义证据：变换后不应出现无法被任何结果字符串包含的旧字符串。
    /// 例如 "a" + "b" → "ab" 是允许的，"secret" 直接消失则视为可疑。
    /// </summary>
    internal static class DeobfuscationSemanticGuard
    {
        /// <summary>
        /// 提取源码中的字符串字面量（单引号/双引号），并解码常见转义。
        /// </summary>
        public static HashSet<string> ExtractStringLiterals(string code)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(code))
                return result;

            for (var i = 0; i < code.Length; i++)
            {
                var quote = code[i];
                if (quote is not ('"' or '\''))
                    continue;

                var start = i + 1;
                var j = start;
                var escaped = false;
                for (; j < code.Length; j++)
                {
                    var c = code[j];
                    if (escaped)
                    {
                        escaped = false;
                        continue;
                    }

                    if (c == '\\')
                    {
                        escaped = true;
                        continue;
                    }

                    if (c == quote)
                        break;
                }

                if (j >= code.Length)
                    break;

                var literal = Unescape(code[start..j]);
                if (literal.Length > 0)
                    result.Add(literal);

                i = j;
            }

            return result;
        }

        /// <summary>
        /// 判断变换后是否保留了原有字符串语义。
        /// 允许字符串被拼接进更长的结果，但不允许整段消失。
        /// </summary>
        public static bool PreservesStringLiterals(
            string before, string after, out string missingSample)
        {
            missingSample = string.Empty;

            var beforeSet = ExtractStringLiterals(before);
            if (beforeSet.Count == 0)
                return true;

            var afterSet = ExtractStringLiterals(after);

            var missing = beforeSet
                .Where(oldValue => !afterSet.Any(newValue =>
                    newValue.Contains(oldValue, StringComparison.Ordinal)))
                .ToList();

            if (missing.Count == 0)
                return true;

            // 允许少量“未被引用的数组元素”随声明一起消失；
            // 但消失超过一半，或有较长的字符串整段消失，就判定为可疑。
            var withinBudget = missing.Count * 2 <= beforeSet.Count;
            var lostLongString = missing.Any(value => value.Length >= 12);
            if (withinBudget && !lostLongString)
                return true;

            missingSample = string.Join(", ", missing.Take(3).Select(Shorten));
            return false;
        }

        private static string Shorten(string value)
        {
            var singleLine = value.Replace("\r", "\\r").Replace("\n", "\\n");
            return singleLine.Length <= 32 ? singleLine : singleLine[..32] + "...";
        }

        private static string Unescape(string value)
        {
            var builder = new StringBuilder(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] != '\\' || i + 1 >= value.Length)
                {
                    builder.Append(value[i]);
                    continue;
                }

                var escaped = value[++i];
                switch (escaped)
                {
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'v': builder.Append('\v'); break;
                    case '0': builder.Append('\0'); break;
                    case 'x':
                        if (TryReadHex(value, i + 1, 2, out var hex2))
                        {
                            builder.Append((char)hex2);
                            i += 2;
                        }
                        else
                        {
                            builder.Append(escaped);
                        }
                        break;
                    case 'u':
                        if (TryReadHex(value, i + 1, 4, out var hex4))
                        {
                            builder.Append((char)hex4);
                            i += 4;
                        }
                        else
                        {
                            builder.Append(escaped);
                        }
                        break;
                    default:
                        // \\ \' \" \/ 以及未知转义都按去掉反斜杠处理。
                        builder.Append(escaped);
                        break;
                }
            }

            return builder.ToString();
        }

        private static bool TryReadHex(string value, int start, int length, out int result)
        {
            result = 0;
            if (start + length > value.Length)
                return false;

            for (var i = 0; i < length; i++)
            {
                var c = value[start + i];
                var digit = c switch
                {
                    >= '0' and <= '9' => c - '0',
                    >= 'a' and <= 'f' => c - 'a' + 10,
                    >= 'A' and <= 'F' => c - 'A' + 10,
                    _ => -1
                };

                if (digit < 0)
                    return false;

                result = result * 16 + digit;
            }

            return true;
        }
    }
}
