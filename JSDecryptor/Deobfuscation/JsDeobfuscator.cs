using System.Text.RegularExpressions;
using JSDecryptor.RegexSet;

namespace JSDecryptor.Deobfuscation
{
    /// <summary>
    /// 反混淆配置
    /// </summary>
    public class DeobfuscationConfig
    {
        public bool EnableStringDecryption { get; set; } = true;
        public bool EnableEvalReplacement { get; set; } = true;
        public bool EnableControlFlowFlattening { get; set; } = true;
        public bool EnableDeadCodeRemoval { get; set; } = true;
        public bool EnableRegexDecryption { get; set; } = true;
        public bool EnableStringExtraction { get; set; } = true;
        public bool EnableConstantPropagation { get; set; } = true;
        public bool EnableNameRestoration { get; set; } = true;
        public bool EnableBasicDeobfuscation { get; set; } = true;
        public bool EnableCodeFormatting { get; set; } = true;
        public bool EnableArrayDecryption { get; set; } = true;
        public bool EnableFunctionUnwrapping { get; set; } = true;
        public bool EnableExpressionSimplification { get; set; } = true;
        public int MaxIterations { get; set; } = 5;
    }

    /// <summary>
    /// JavaScript反混淆器
    /// 提供多种反混淆技术，处理常见的JavaScript混淆模式
    /// </summary>
    public class JsDeobfuscator(DeobfuscationConfig? config = null)
    {
        
        private readonly DeobfuscationConfig _config = config ?? new DeobfuscationConfig();

        /// <summary>
        /// 执行反混淆
        /// </summary>
        /// <param name="code">混淆的JavaScript代码</param>
        /// <returns>反混淆后的代码</returns>
        public string Deobfuscate(string code)
        {
            if (string.IsNullOrEmpty(code))
                return code;

            string result = code;
            
            for (int i = 0; i < _config.MaxIterations; i++)
            {
                string previousResult = result;

                // 应用各种反混淆技术
                if (_config.EnableStringDecryption)
                {
                    result = DecryptStrings(result);
                }

                if (_config.EnableEvalReplacement)
                {
                    result = ReplaceEvalCalls(result);
                }

                if (_config.EnableControlFlowFlattening)
                {
                    result = SimplifyControlFlow(result);
                }

                if (_config.EnableDeadCodeRemoval)
                {
                    result = RemoveDeadCode(result);
                }

                if (_config.EnableRegexDecryption)
                {
                    result = DecryptRegexPatterns(result);
                }

                // 如果代码不再变化，停止迭代
                if (result == previousResult)
                    break;
            }

            return result;
        }

        /// <summary>
        /// 字符串解密
        /// </summary>
        private static string DecryptStrings(string code)
        {
            string result = code;

            // 处理十六进制转义序列 (\xXX)
            result = RegexConfig.HexadecimalEscapeRegex().Replace(result, match =>
            {
                try
                {
                    string hex = match.Groups[1].Value;
                    char character = (char)Convert.ToInt32(hex, 16);
                    return character.ToString();
                }
                catch
                {
                    return match.Value;
                }
            });

            // 处理Unicode转义序列 (\uXXXX)
            result = RegexConfig.UnicodeEscapeRegex().Replace(result, match =>
            {
                try
                {
                    string hex = match.Groups[1].Value;
                    char character = (char)Convert.ToInt32(hex, 16);
                    return character.ToString();
                }
                catch
                {
                    return match.Value;
                }
            });

            // 处理八进制转义序列 (\XXX)
            result = RegexConfig.OctalEscapeRegex().Replace(result, match =>
            {
                try
                {
                    string octal = match.Groups[1].Value;
                    char character = (char)Convert.ToInt32(octal, 8);
                    return character.ToString();
                }
                catch
                {
                    return match.Value;
                }
            });

            return result;
        }

        /// <summary>
        /// 替换eval调用
        /// </summary>
        private static string ReplaceEvalCalls(string code)
        {
            string result = code;

            // 简单的eval替换模式
            var evalPatterns = new[]
            {
                @"eval\s*\(\s*([^()]+|(?<Level>\()|(?<-Level>\)))+(?(Level)(?!))\s*\)",
                @"window\s*\.\s*eval\s*\(([^)]+)\)",
                @"this\s*\.\s*eval\s*\(([^)]+)\)"
            };

            foreach (var pattern in evalPatterns)
            {
                result = Regex.Replace(result, pattern, match =>
                {
                    try
                    {
                        // 提取eval中的内容
                        var content = match.Groups[1].Value.Trim();
                        
                        // 移除字符串引号
                        if ((content.StartsWith('\'') && content.EndsWith('\'')) || 
                            (content.StartsWith('"') && content.EndsWith('"')))
                        {
                            //return content.Substring(1, content.Length - 2);
                            return content[1..^1];
                        }
                        
                        return content;
                    }
                    catch
                    {
                        return match.Value;
                    }
                }, RegexOptions.IgnoreCase);
            }

            return result;
        }

        /// <summary>
        /// 简化控制流
        /// </summary>
        private static string SimplifyControlFlow(string code)
        {
            string result = code;

            // 简化简单的控制流平坦化
            // 这里实现基础的控制流还原逻辑
            // 实际项目中可能需要更复杂的分析

            // 示例：替换简单的三元运算符
            result = RegexConfig.TernaryOperationRegex().Replace(result, "if ($1) { $2; } else { $3; }");

            return result;
        }

        /// <summary>
        /// 移除死代码
        /// </summary>
        private static string RemoveDeadCode(string code)
        {
            string result = code;

            // 移除空语句
            result = RegexConfig.EmptyStatementRegex().Replace(result, ";");
            
            // 移除空的代码块
            result = RegexConfig.EmptyCodeBlockRegex().Replace(result, "");
            
            // 移除未使用的变量声明（基础版本）
            result = RemoveUnusedVariables(result);

            return result;
        }

        /// <summary>
        /// 解密正则表达式模式
        /// </summary>
        private static string DecryptRegexPatterns(string code)
        {
            string result = code;

            // 处理RegExp构造函数中的字符串
            result = RegexConfig.RegExpConstructorRegex().Replace(result, match =>
                {
                    try
                    {
                        var pattern = match.Groups[1].Value.Trim();
                        
                        // 移除字符串引号
                        if ((pattern.StartsWith('\'') && pattern.EndsWith('\'')) || 
                            (pattern.StartsWith('"') && pattern.EndsWith('"')))
                        {
                            //pattern = pattern.Substring(1, pattern.Length - 2);
                            pattern = pattern[1..^1];
                        }
                        
                        // 处理转义序列
                        pattern = pattern.Replace(@"\\", @"\");
                        
                        return $"/{pattern}/";
                    }
                    catch
                    {
                        return match.Value;
                    }
                });

            return result;
        }

        /// <summary>
        /// 移除未使用的变量（基础实现）
        /// </summary>
        private static string RemoveUnusedVariables(string code)
        {
            // 这里实现基础的未使用变量检测和移除
            // 实际项目中可能需要完整的AST分析
            
            // 简单的模式：var 变量 = 值; 后面没有使用
            var varPattern = @"var\s+(\w+)\s*=\s*[^;]+;\s*(?!/\*|\*|//)";
            var matches = Regex.Matches(code, varPattern);
            
            foreach (Match match in matches)
            {
                var variableName = match.Groups[1].Value;
                
                // 检查变量是否在后续代码中使用
                var usagePattern = $@"\b{variableName}\b";
                var usageMatches = Regex.Matches(code, usagePattern);
                
                // 如果只出现一次（就是定义的那次），则移除
                if (usageMatches.Count == 1)
                {
                    code = code.Replace(match.Value, "");
                }
            }

            return code;
        }

        /// <summary>
        /// 检测代码的混淆程度
        /// </summary>
        /// <param name="code">JavaScript代码</param>
        /// <returns>混淆分数（0-100），越高表示混淆程度越高</returns>
        public static int CalculateObfuscationScore(string code)
        {
            if (string.IsNullOrEmpty(code))
                return 0;

            int score = 0;

            // 检查eval使用
            if (RegexConfig.EvalUsageRegex().IsMatch(code))
                score += 25;

            // 检查转义序列
            var escapeCount = RegexConfig.EscapeSequenceRegex1().Matches(code).Count +
                             RegexConfig.EscapeSequenceRegex2().Matches(code).Count;
            score += Math.Min(escapeCount * 2, 25);

            // 检查长变量名（可能是混淆的标识符）
            var longVarMatches = RegexConfig.LongVariableNameRegex().Matches(code);
            score += Math.Min(longVarMatches.Count * 5, 20);

            // 检查字符串分割（常见的混淆技术）
            if (RegexConfig.StringSplittingRegex().IsMatch(code))
                score += 15;

            // 检查编码函数使用
            if (RegexConfig.EncodingFunctionRegex().IsMatch(code))
                score += 15;

            return Math.Min(score, 100);
        }

        /// <summary>
        /// 检测代码是否被混淆
        /// </summary>
        /// <param name="code">JavaScript代码</param>
        /// <param name="threshold">阈值（默认50）</param>
        /// <returns>如果代码被混淆返回true，否则返回false</returns>
        public static bool IsObfuscated(string code, int threshold = 50)
        {
            return CalculateObfuscationScore(code) >= threshold;
        }

        //[GeneratedRegex(@"\\x([0-9A-Fa-f]{2})")]
        //private static partial Regex HexadecimalEscapeRegex();
        //[GeneratedRegex(@"\\([0-7]{3})")]
        //private static partial Regex OctalEscapeRegex();
        //[GeneratedRegex(@"\\u([0-9A-Fa-f]{4})")]
        //private static partial Regex UnicodeEscapeRegex();
        //[GeneratedRegex(@"(\w+)\s*\?\s*([^:]+)\s*:\s*([^;]+);")]
        //private static partial Regex TernaryOperationRegex();
        //[GeneratedRegex(@";\s*;")]
        //private static partial Regex EmptyStatementRegex();
        //[GeneratedRegex(@"\{\s*\}")]
        //private static partial Regex EmptyCodeBlockRegex();
        //[GeneratedRegex(@"\beval\s*\(", RegexOptions.IgnoreCase, "zh-CN")]
        //private static partial Regex EvalUsageRegex();
        //[GeneratedRegex(@"new\s+RegExp\s*\(\s*([^,]+)\s*(,\s*[^)]+)?\s*\)")]
        //private static partial Regex RegExpConstructorRegex();
        //[GeneratedRegex(@"\\x[0-9A-Fa-f]{2}")]
        //private static partial Regex EscapeSequenceRegex1();
        //[GeneratedRegex(@"\\u[0-9A-Fa-f]{4}")]
        //private static partial Regex EscapeSequenceRegex2();
        //[GeneratedRegex(@"\b_0x[0-9a-fA-F]+\b")]
        //private static partial Regex LongVariableNameRegex();
        //[GeneratedRegex(@"\.split\s*\(\s*['""]\s*['""]\s*\)")]
        //private static partial Regex StringSplittingRegex();
        //[GeneratedRegex(@"\b(escape|unescape|encodeURI|decodeURI)\b")]
        //private static partial Regex EncodingFunctionRegex();
    }
}