using JSDecryptor.Core;
using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation
{
    /// <summary>
    /// 正则表达式解密插件
    /// 专门处理使用正则表达式进行字符串加密的代码
    /// </summary>
    public class RegexDecryptorPlugin : IJsDecryptorPlugin
    {
        public string Name => "正则表达式解密器";
        public string Version => "1.0.0";
        public string Description => "解密使用正则表达式模式加密的字符串";

        public bool CanHandle(string content)
        {
            if (string.IsNullOrEmpty(content))
                return false;

            // 检测常见的正则表达式加密模式
            return HasRegexEncryptionPatterns(content);
        }

        public PluginResult Process(string content, PluginContext context)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = new PluginResult();

            try
            {
                var decryptedContent = DecryptRegexPatterns(content);
                result.ProcessedContent = decryptedContent;
                result.Success = true;
                result.Metadata["DecryptedPatterns"] = CountDecryptedPatterns(content, decryptedContent);
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"正则表达式解密失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        private static bool HasRegexEncryptionPatterns(string content)
        {
            var regexPatterns = new[]
            {
                @"\.replace\(/[^/]+/g?,\s*function[^)]+\)",
                @"\.replace\(new RegExp\([^)]+\),\s*function[^)]+\)",
                @"String\.fromCharCode\([^)]+\)\.replace\(/[^/]+/g?",
                @"decodeURIComponent\([^)]+\)\.replace\(/[^/]+/g?",
                @"\\[xu][0-9a-fA-F]+.*?\.replace\(/[^/]+/g?"
            };

            return regexPatterns.Any(pattern => Regex.IsMatch(content, pattern));
        }

        private static string DecryptRegexPatterns(string code)
        {
            var result = code;

            // 处理简单的replace模式
            result = DecryptSimpleReplace(result);

            // 处理复杂的函数replace模式
            result = DecryptFunctionReplace(result);

            // 处理字符代码替换
            result = DecryptCharCodeReplace(result);

            return result;
        }

        private static string DecryptSimpleReplace(string code)
        {
            // 处理 pattern.replace(/.../g, "replacement")
            var pattern = @"(\w+)\.replace\(/([^/]+)/g?\s*,\s*['""]([^'""]*)['""]\)";
            return Regex.Replace(code, pattern, match =>
            {
                var variable = match.Groups[1].Value;
                var regexPattern = match.Groups[2].Value;
                var replacement = match.Groups[3].Value;

                // 在实际应用中，这里会执行真正的替换逻辑
                // 现在返回一个标记，表示这里发生了替换
                return $"{variable} /* 已应用正则替换: /{regexPattern}/g -> \"{replacement}\" */";
            });
        }

        private static string DecryptFunctionReplace(string code)
        {
            // 处理 pattern.replace(/.../g, function(match) { ... })
            var pattern = @"(\w+)\.replace\(/([^/]+)/g?\s*,\s*function\s*\((\w+)\)\s*\{([^}]+)\}\)";
            return Regex.Replace(code, pattern, match =>
            {
                var variable = match.Groups[1].Value;
                var regexPattern = match.Groups[2].Value;
                var paramName = match.Groups[3].Value;
                var functionBody = match.Groups[4].Value;

                // 分析函数体，尝试确定替换逻辑
                var replacement = AnalyzeReplacementFunction(functionBody, paramName);

                return $"{variable} /* 已应用函数替换: /{regexPattern}/g -> {replacement} */";
            });
        }

        //private static string AnalyzeReplacementFunction(string functionBody, string paramName)
        //{
        //    // 简单的函数体分析
        //    if (functionBody.Contains("return"))
        //    {
        //        var returnMatch = Regex.Match(functionBody, @"return\s+([^;]+);");
        //        if (returnMatch.Success)
        //        {
        //            return returnMatch.Groups[1].Value.Trim();
        //        }
        //    }

        //    return "未知替换逻辑";
        //}
        private static string AnalyzeReplacementFunction(string functionBody, string paramName)
        {
            // 使用 paramName 进行更精确的分析
            if (string.IsNullOrEmpty(functionBody) || string.IsNullOrEmpty(paramName))
                return "未知替换逻辑";

            // 简单的函数体分析，使用 paramName
            if (functionBody.Contains("return"))
            {
                var returnMatch = Regex.Match(functionBody, @"return\s+([^;]+);");
                if (returnMatch.Success)
                {
                    var returnExpression = returnMatch.Groups[1].Value.Trim();

                    // 使用 paramName 分析返回表达式
                    if (returnExpression.Contains(paramName))
                    {
                        // 分析基于参数的替换逻辑
                        return AnalyzeParamBasedReplacement(returnExpression, paramName);
                    }

                    return returnExpression;
                }
            }

            // 检查是否有直接使用参数的逻辑
            if (functionBody.Contains(paramName) && functionBody.Contains("charCodeAt"))
            {
                return "字符代码转换";
            }

            if (functionBody.Contains(paramName) && functionBody.Contains("toLowerCase"))
            {
                return "大小写转换";
            }

            if (functionBody.Contains(paramName) && functionBody.Contains("toUpperCase"))
            {
                return "大小写转换";
            }

            return $"基于参数 '{paramName}' 的替换逻辑";
        }

        /// <summary>
        /// 分析基于参数的替换逻辑
        /// </summary>
        private static string AnalyzeParamBasedReplacement(string expression, string paramName)
        {
            // 移除参数名，分析核心逻辑
            var coreLogic = expression.Replace(paramName, "input");

            // 检测常见的替换模式
            if (expression.Contains("charCodeAt"))
            {
                return "字符代码转换";
            }

            if (expression.Contains("fromCharCode"))
            {
                return "字符代码还原";
            }

            if (expression.Contains("parseInt"))
            {
                return "数值解析";
            }

            if (expression.Contains("toString"))
            {
                return "字符串转换";
            }

            // 检测数学运算
            var mathPatterns = new[] { @"\s*\+\s*", @"\s*\-\s*", @"\s*\*\s*", @"\s*\/\s*", @"\s*%\s*" };
            if (mathPatterns.Any(pattern => Regex.IsMatch(expression, pattern)))
            {
                return "数学运算转换";
            }

            return $"复杂表达式: {coreLogic}";
        }
        private static string DecryptCharCodeReplace(string code)
        {
            // 处理 String.fromCharCode(...).replace(...)
            var pattern = @"String\.fromCharCode\(([^)]+)\)\.replace\(/([^/]+)/g?\s*,\s*['""]([^'""]*)['""]\)";
            return Regex.Replace(code, pattern, match =>
            {
                var charCodes = match.Groups[1].Value;
                var regexPattern = match.Groups[2].Value;
                var replacement = match.Groups[3].Value;

                // 尝试解码字符代码
                try
                {
                    var decodedString = DecodeCharCodes(charCodes);
                    return $"\"{decodedString}\" /* 原字符代码: {charCodes} */";
                }
                catch
                {
                    return match.Value;
                }
            });
        }

        private static string DecodeCharCodes(string charCodes)
        {
            // 解析逗号分隔的数字数组
            var codes = charCodes.Split(',')
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrEmpty(s))
                .Select(s =>
                {
                    if (int.TryParse(s, out int result))
                        return result;
                    throw new FormatException($"无效的字符代码: {s}");
                })
                .ToArray();

            return new string([.. codes.Select(c => (char)c)]);
        }

        private static int CountDecryptedPatterns(string original, string processed)
        {
            var originalMatches = Regex.Matches(original, @"\.replace\(/[^/]+/g?");
            var processedMatches = Regex.Matches(processed, @"已应用(正则|函数)替换");

            return Math.Min(originalMatches.Count, processedMatches.Count);
        }
    }
}