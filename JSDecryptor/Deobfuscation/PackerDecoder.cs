using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// Dean Edwards packer（eval(function(p,a,c,k,e,d){...}('...',62,123,'a|b'.split('|'),0,{}))）解包。
/// 只处理最常见的单引号 payload 形态，失败时调用方保留原文。
/// </summary>
public static class PackerDecoder
{
    private static readonly Regex PackerRegex = new(
        @"eval\s*\(\s*function\s*\(\s*p\s*,\s*a\s*,\s*c\s*,\s*k\s*,\s*e\s*,\s*[A-Za-z_$]\s*\)[\s\S]*?\}\s*\(\s*'((?:[^'\\]|\\.)*)'\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*'((?:[^'\\]|\\.)*)'\s*\.\s*split\s*\(\s*'\|'\s*\)",
        RegexOptions.None,
        TimeSpan.FromSeconds(2));

    private static readonly Regex TokenRegex = new(@"\b[0-9A-Za-z]+\b", RegexOptions.None, TimeSpan.FromSeconds(1));

    public static bool TryUnpack(string code, out string unpacked)
    {
        unpacked = code;

        if (string.IsNullOrEmpty(code) || !code.Contains("eval(function", StringComparison.Ordinal))
            return false;

        try
        {
            var match = PackerRegex.Match(code);
            if (!match.Success)
                return false;

            var payload = UnescapeJsString(match.Groups[1].Value);
            var radix = int.Parse(match.Groups[2].Value);
            var words = UnescapeJsString(match.Groups[4].Value).Split('|');

            // 常见 packer 用 62 进制（数字 + 小写 + 大写），其余用 2-36。
            if (radix is < 2 or > 62 || words.Length == 0)
                return false;

            var result = TokenRegex.Replace(payload, token =>
            {
                if (!TryParseRadix(token.Value, radix, out var index))
                    return token.Value;

                return index >= 0 && index < words.Length && words[index].Length > 0
                    ? words[index]
                    : token.Value;
            });

            // 没有任何替换说明不是有效 packer，回退原文，避免误伤。
            if (string.Equals(result, payload, StringComparison.Ordinal))
                return false;

            unpacked = result;
            return true;
        }
        catch (Exception ex) when (ex is RegexMatchTimeoutException or FormatException or OverflowException)
        {
            return false;
        }
    }

    private static bool TryParseRadix(string token, int radix, out int value)
    {
        value = 0;

        if (token.Length == 0 || token.Length > 8)
            return false;

        long parsed = 0;
        foreach (var c in token)
        {
            // base62 用 A-Z 表示 36-61；radix<=36 时 A-Z 仍是 10-35。
            var digit = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'a' and <= 'z' => c - 'a' + 10,
                >= 'A' and <= 'Z' => radix == 62 ? c - 'A' + 36 : c - 'A' + 10,
                _ => -1
            };

            if (digit < 0 || digit >= radix)
                return false;

            parsed = parsed * radix + digit;
            if (parsed > int.MaxValue)
                return false;
        }

        value = (int)parsed;
        return true;
    }

    private static string UnescapeJsString(string value)
    {
        try
        {
            return Regex.Unescape(value);
        }
        catch (ArgumentException)
        {
            return value;
        }
    }
}
