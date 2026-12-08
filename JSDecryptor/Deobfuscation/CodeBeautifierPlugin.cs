using JSDecryptor.Core;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation
{
    /// <summary>
    /// 代码美化插件
    /// 自动格式化JavaScript代码，提高可读性
    /// </summary>
    public class CodeBeautifierPlugin : IJsDecryptorPlugin
    {
        public string Name => "代码美化器";
        public string Version => "1.0.0";
        public string Description => "自动格式化JavaScript代码，添加缩进和空格";

        public bool CanHandle(string content)
        {
            if (string.IsNullOrEmpty(content))
                return false;

            // 检测是否为JavaScript代码
            return IsJavaScriptCode(content) && NeedsFormatting(content);
        }

        public PluginResult Process(string content, PluginContext context)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = new PluginResult();

            try
            {
                var formattedCode = FormatJavaScript(content);
                result.ProcessedContent = formattedCode;
                result.Success = true;
                result.Metadata["OriginalLines"] = content.Split('\n').Length;
                result.Metadata["FormattedLines"] = formattedCode.Split('\n').Length;
                result.Metadata["ChangePercentage"] =
                    Math.Abs(formattedCode.Length - content.Length) / (double)content.Length;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"代码美化失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        private static bool IsJavaScriptCode(string content)
        {
            // 检测JavaScript特征
            var jsPatterns = new[]
            {
                @"\bfunction\b",
                @"\bvar\b",
                @"\blet\b",
                @"\bconst\b",
                @"\breturn\b",
                @"\{.*\}",
                @"\(.*\)"
            };

            return jsPatterns.Count(pattern => Regex.IsMatch(content, pattern)) >= 3;
        }

        private static bool NeedsFormatting(string content)
        {
            // 检查代码是否需要格式化
            var lines = content.Split('\n');
            if (lines.Length <= 1) return false;

            // 检查缩进一致性
            int consistentIndentCount = 0;
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                var leadingSpaces = line.Length - line.TrimStart().Length;
                if (leadingSpaces % 4 == 0 && leadingSpaces <= 20) // 合理的缩进
                {
                    consistentIndentCount++;
                }
            }

            double consistencyRatio = (double)consistentIndentCount / lines.Length;
            return consistencyRatio < 0.7; // 如果70%以上的行缩进不一致，需要格式化
        }

        private static string FormatJavaScript(string code)
        {
            var result = new StringBuilder();
            int indentLevel = 0;
            var lines = code.Split('\n');
            bool inString = false;
            char stringChar = '\0';
            bool escapeNext = false;

            foreach (var line in lines)
            {
                // 行首已经处于模板字符串/多行字符串内部时，空白和换行属于字符串内容，
                // 不能 Trim 或重新缩进，否则会改变字符串值。
                var startedInsideString = inString;
                var trimmedLine = line.Trim();

                if (!startedInsideString && string.IsNullOrEmpty(trimmedLine))
                {
                    result.AppendLine();
                    continue;
                }

                // 分析当前行的括号来调整缩进
                var lineIndent = CalculateLineIndent(trimmedLine, ref indentLevel, ref inString, ref stringChar, ref escapeNext);

                if (startedInsideString)
                {
                    result.AppendLine(line);
                    continue;
                }

                // 应用缩进
                result.Append(' ', lineIndent * 4);
                result.AppendLine(trimmedLine);
            }

            return result.ToString();
        }

        private static int CalculateLineIndent(string line, ref int indentLevel, ref bool inString, ref char stringChar, ref bool escapeNext)
        {
            int currentIndent = indentLevel;

            foreach (char c in line)
            {
                if (escapeNext)
                {
                    escapeNext = false;
                    continue;
                }

                if (c == '\\')
                {
                    escapeNext = true;
                    continue;
                }

                if (!inString && (c == '\'' || c == '"' || c == '`'))
                {
                    inString = true;
                    stringChar = c;
                    continue;
                }

                if (inString && c == stringChar)
                {
                    inString = false;
                    continue;
                }

                if (!inString)
                {
                    if (c == '{' || c == '[' || c == '(')
                    {
                        indentLevel++;
                    }
                    else if (c == '}' || c == ']' || c == ')')
                    {
                        indentLevel = Math.Max(0, indentLevel - 1);
                    }
                }
            }

            return currentIndent;
        }
    }
}