using JSDecryptor.Core;
using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation
{
    /// <summary>
    /// 正则表达式解密插件
    /// 专门处理使用正则表达式进行字符串加密的代码
    /// </summary>
    public partial class RegexDecryptorPlugin : IJsDecryptorPlugin
    {
        // 正则表达式定义
        [GeneratedRegex(@"return\s+([^;]+);")]
        private static partial Regex ReturnStatementRegex();

        [GeneratedRegex(@"\.replace\(/[^/]+/g?")]
        private static partial Regex ReplacePatternRegex();

        [GeneratedRegex(@"已应用(正则|函数)替换")]
        private static partial Regex ProcessedPatternRegex();

        [GeneratedRegex(@"\.replace\(/[^/]+/g?\,\s*function[^)]+\)")]
        private static partial Regex FunctionReplacePatternRegex();

        [GeneratedRegex(@"\.replace\(new RegExp\([^)]+\),\s*function[^)]+\)")]
        private static partial Regex RegExpReplacePatternRegex();

        [GeneratedRegex(@"String\.fromCharCode\([^)]+\)\.replace\(/[^/]+/g?")]
        private static partial Regex CharCodeReplacePatternRegex();

        [GeneratedRegex(@"decodeURIComponent\([^)]+\)\.replace\(/[^/]+/g?")]
        private static partial Regex DecodeURIReplacePatternRegex();

        [GeneratedRegex(@"\\[xu][0-9a-fA-F]+.*?\.replace\(/[^/]+/g?")]
        private static partial Regex EncodedReplacePatternRegex();

        [GeneratedRegex("(\\w+)\\.replace\\(/([^/]+)/g?\\s*,\\s*['\"]([^'\"]*)['\"]\\)")]
        private static partial Regex SimpleReplacePatternRegex();

        [GeneratedRegex(@"(\w+)\.replace\(/([^/]+)/g?\s*\,\s*function\s*\((\w+)\)\s*\{([^}]+)\}\)")]
        private static partial Regex ComplexReplacePatternRegex();

        [GeneratedRegex("String\\.fromCharCode\\(([^)]+)\\)\\.replace\\(/([^/]+)/g?\\s*,\\s*['\"]([^'\"]*)['\"]\\)")]
        private static partial Regex CharCodeSimpleReplacePatternRegex();

        [GeneratedRegex(@"\s*\+\s*")]
        private static partial Regex AdditionOperatorRegex();

        [GeneratedRegex(@"\s*\-\s*")]
        private static partial Regex SubtractionOperatorRegex();

        [GeneratedRegex(@"\s*\*\s*")]
        private static partial Regex MultiplicationOperatorRegex();

        [GeneratedRegex(@"\s*\/\s*")]
        private static partial Regex DivisionOperatorRegex();

        [GeneratedRegex(@"\s*%\s*")]
        private static partial Regex ModuloOperatorRegex();

        

        [GeneratedRegex(@"([a-zA-Z0-9]+)\.charCodeAt\((\d+)\)")]
        private static partial Regex CharCodeAtPatternRegex();

        [GeneratedRegex(@"([a-zA-Z0-9]+)\.(substring|substr)\((\d+)(?:,\s*(\d+))?\)")]
        private static partial Regex SubstringPatternRegex();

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
            // 检测常见的正则表达式加密模式
            return FunctionReplacePatternRegex().IsMatch(content) ||
                   RegExpReplacePatternRegex().IsMatch(content) ||
                   CharCodeReplacePatternRegex().IsMatch(content) ||
                   DecodeURIReplacePatternRegex().IsMatch(content) ||
                   EncodedReplacePatternRegex().IsMatch(content);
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
            return SimpleReplacePatternRegex().Replace(code, match =>
            {
                var variable = match.Groups[1].Value;
                var regexPattern = match.Groups[2].Value;
                var replacement = match.Groups[3].Value;

                // 查找变量的定义和字符串值 (支持var, let, const)
                var variableDefinitionPattern = string.Format("(var|let|const)\\s+{0}\\s*=\\s*['\\\"]([^'\\\"]*)['\\\"]\\s*;", variable);
                var variableMatch = Regex.Match(code, variableDefinitionPattern);
                
                if (variableMatch.Success)
                {
                    // 获取变量的实际字符串值
                    var originalString = variableMatch.Groups[2].Value;
                    
                    try
                    {
                        // 正则来自被分析的代码，必须加超时，避免灾难性回溯拖死进程。
                        var regex = new Regex(regexPattern, RegexOptions.None, TimeSpan.FromSeconds(1));
                        var replacedString = regex.Replace(originalString, replacement);
                        
                        // 返回替换后的字符串
                        return string.Format(@"""{0}""", replacedString);
                    }
                    catch
                    {
                        // 如果正则替换失败，返回原始匹配内容
                        return match.Value;
                    }
                }
                else
                {
                    // 如果找不到变量定义，返回原始匹配内容
                    return match.Value;
                }
            });
        }

        private static string DecryptFunctionReplace(string code)
        {
            // 处理 pattern.replace(/.../g, function(match) { ... })
            return ComplexReplacePatternRegex().Replace(code, match =>
            {
                var variable = match.Groups[1].Value;
                var regexPattern = match.Groups[2].Value;
                var paramName = match.Groups[3].Value;
                var functionBody = match.Groups[4].Value;

                // 查找变量的定义和字符串值 (支持var, let, const)
                var variableDefinitionPattern = string.Format("(var|let|const)\\s+{0}\\s*=\\s*['\\\"]([^'\\\"]*)['\\\"]\\s*;", variable);
                var variableMatch = Regex.Match(code, variableDefinitionPattern);
                
                if (variableMatch.Success)
                {
                    // 获取变量的实际字符串值
                    var originalString = variableMatch.Groups[2].Value;
                    
                    try
                    {
                        // 创建正则表达式
                        var regex = new Regex(regexPattern, RegexOptions.None, TimeSpan.FromSeconds(1));
                        
                        // 执行替换，使用自定义的替换函数
                        var replacedString = regex.Replace(originalString, match =>
                        {
                            // 尝试执行函数体逻辑
                            return ExecuteReplacementFunction(functionBody, paramName, match.Value);
                        });
                        
                        // 返回替换后的字符串
                        return string.Format(@"""{0}""", replacedString);
                    }
                    catch (Exception)
                    {
                        // 如果正则替换失败，返回原始匹配内容
                        return match.Value;
                    }
                }
                else
                {
                    // 如果找不到变量定义，分析函数体并返回描述
                    var replacementDesc = AnalyzeReplacementFunction(functionBody, paramName);
                    return string.Format(@"{0} /* 已应用函数替换: /{1}/g -> {2} */", variable, regexPattern, replacementDesc);
                }
            });
        }

        private static string ExecuteReplacementFunction(string functionBody, string paramName, string matchValue)
        {
            // 简单的函数体执行逻辑
            if (string.IsNullOrEmpty(functionBody) || string.IsNullOrEmpty(paramName))
                return matchValue;

            try
            {
                // 查找返回语句
                var returnMatch = ReturnStatementRegex().Match(functionBody);
                if (!returnMatch.Success)
                    return matchValue;

                var returnExpression = returnMatch.Groups[1].Value.Trim();

                // 只替换独立标识符：字符串里的同名文本、obj.e 之类的属性不能被换掉。
                var parameterPattern = new Regex(
                    $@"(?<![\w$.]){Regex.Escape(paramName)}(?![\w$])",
                    RegexOptions.None,
                    TimeSpan.FromSeconds(1));
                var processedExpression = parameterPattern.Replace(returnExpression, _ => matchValue);

                // 处理常见的字符串操作
                if (processedExpression.Contains('+'))
                {
                    // 处理字符串拼接
                    return EvaluateStringConcatenation(processedExpression);
                }

                if (processedExpression.Contains("charCodeAt"))
                {
                    // 处理字符代码操作
                    return EvaluateCharCodeOperations(processedExpression, matchValue);
                }

                if (processedExpression.Contains(".toLowerCase()"))
                {
                    // 转换为小写
                    return matchValue.ToLowerInvariant();
                }

                if (processedExpression.Contains(".toUpperCase()"))
                {
                    // 转换为大写
                    return matchValue.ToUpperInvariant();
                }

                if (processedExpression.Contains(".substring") || processedExpression.Contains(".substr"))
                {
                    // 处理子字符串操作
                    return EvaluateSubstringOperation(processedExpression, matchValue);
                }

                // 如果无法直接执行，返回原始匹配值
                return matchValue;
            }
            catch (Exception)
            {
                // 执行失败时返回原始匹配值
                return matchValue;
            }
        }

        private static string EvaluateStringConcatenation(string expression)
        {
            // 简单的字符串拼接评估
            try
            {
                // 移除引号并处理拼接
                var parts = expression.Split('+')
                    .Select(p => p.Trim().Replace("'", "").Replace("\"", ""))
                    .Where(p => !string.IsNullOrEmpty(p))
                    .ToArray();

                return string.Concat(parts);
            }
            catch
            {
                return expression;
            }
        }

        private static string EvaluateCharCodeOperations(string expression, string matchValue)
        {
            // 简单的字符代码操作评估
            try
            {
                // 查找 charCodeAt 调用
                var charCodeMatch = CharCodeAtPatternRegex().Match(expression);
                if (charCodeMatch.Success)
                {
                    // 这里只是示例，实际情况可能更复杂
                    return matchValue;
                }

                return matchValue;
            }
            catch
            {
                return matchValue;
            }
        }

        private static string EvaluateSubstringOperation(string expression, string matchValue)
        {
            // 简单的子字符串操作评估
            try
            {
                // 匹配 substring/substr 调用
                var substringMatch = SubstringPatternRegex().Match(expression);
                if (substringMatch.Success)
                {
                    int start = int.Parse(substringMatch.Groups[3].Value);
                    int? length = substringMatch.Groups[4].Success ? int.Parse(substringMatch.Groups[4].Value) : null;

                    if (length.HasValue)
                    {
                        return matchValue.Substring(start, Math.Min(length.Value, matchValue.Length - start));
                    }
                    else
                    {
                        return matchValue[start..];
                    }
                }

                return matchValue;
            }
            catch
            {
                return matchValue;
            }
        }

        private static string AnalyzeReplacementFunction(string functionBody, string paramName)
        {
            // 使用 paramName 进行更精确的分析
            if (string.IsNullOrEmpty(functionBody) || string.IsNullOrEmpty(paramName))
                return "未知替换逻辑";

            // 简单的函数体分析，使用 paramName
            if (functionBody.Contains("return"))
            {
                var returnMatch = ReturnStatementRegex().Match(functionBody);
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

            return string.Format("基于参数 '{0}' 的替换逻辑", paramName);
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
            if (AdditionOperatorRegex().IsMatch(expression) ||
                SubtractionOperatorRegex().IsMatch(expression) ||
                MultiplicationOperatorRegex().IsMatch(expression) ||
                DivisionOperatorRegex().IsMatch(expression) ||
                ModuloOperatorRegex().IsMatch(expression))
            {
                return "数学运算转换";
            }

            return string.Format("复杂表达式: {0}", coreLogic);
        }
        private static string DecryptCharCodeReplace(string code)
        {
            // 处理 String.fromCharCode(...).replace(...)
            return CharCodeSimpleReplacePatternRegex().Replace(code, match =>
            {
                var charCodes = match.Groups[1].Value;
                var regexPattern = match.Groups[2].Value;
                var replacement = match.Groups[3].Value;

                // 尝试解码字符代码
                try
                {
                    var decodedString = DecodeCharCodes(charCodes);
                    return string.Format(@"\""{0}\"" /* 原字符代码: {1} */", decodedString, charCodes);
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
                    throw new FormatException(string.Format("无效的字符代码: {0}", s));
                })
                .ToArray();

            return new string([.. codes.Select(c => (char)c)]);
        }

        private static int CountDecryptedPatterns(string original, string processed)
        {
            var originalMatches = ReplacePatternRegex().Matches(original);
            var processedMatches = ProcessedPatternRegex().Matches(processed);

            return Math.Min(originalMatches.Count, processedMatches.Count);
        }
    }
}