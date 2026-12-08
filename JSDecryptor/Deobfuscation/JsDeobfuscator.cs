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
        // 正则格式化会压平换行并吞掉 // 注释，默认关闭；需要时显式开启（实验性）。
        public bool EnableCodeFormatting { get; set; } = false;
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
        /// <param name="cancellationToken">取消令牌，在每轮变换之间检查，避免大文件取消后仍跑完全部迭代</param>
        /// <returns>反混淆后的代码</returns>
        public string Deobfuscate(string code, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(code))
                return code;

            cancellationToken.ThrowIfCancellationRequested();

            string result = code;
            
            for (int i = 0; i < _config.MaxIterations; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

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

            // 正则级变换没有完整语法保证：括号/引号不闭合或 Acornima 解析失败时退回原文，
            // 避免把还能运行的脚本改成语法错误。
            if (!JsCodeScanner.HasBalancedDelimiters(result) || !JsAstValidator.IsValid(result, out _))
            {
                return code;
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
            // 只跳过正则字面量：字符串里的 \xXX 要还原，正则里的 \x2F 还原成 / 会破坏分隔符。
            result = JsCodeScanner.ReplaceOutsideRegex(result, RegexConfig.HexadecimalEscapeRegex(), match =>
            {
                try
                {
                    string hex = match.Groups[1].Value;
                    char character = (char)Convert.ToInt32(hex, 16);
                    return IsSafeDecodedChar(character) ? character.ToString() : match.Value;
                }
                catch
                {
                    return match.Value;
                }
            });

            // 处理Unicode转义序列 (\uXXXX)
            result = JsCodeScanner.ReplaceOutsideRegex(result, RegexConfig.UnicodeEscapeRegex(), match =>
            {
                try
                {
                    string hex = match.Groups[1].Value;
                    char character = (char)Convert.ToInt32(hex, 16);
                    return IsSafeDecodedChar(character) ? character.ToString() : match.Value;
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
                    return IsSafeDecodedChar(character) ? character.ToString() : match.Value;
                }
                catch
                {
                    return match.Value;
                }
            });

            return result;
        }

        /// <summary>
        /// 只把“直接放回源码不会改变字符串边界或控制字符”的转义还原成字面字符。
        /// 引号、反斜杠、换行、制表等继续保留原转义，避免把 "\x22" 变成未闭合字符串。
        /// </summary>
        private static bool IsSafeDecodedChar(char character)
        {
            return character is not ('"' or '\'' or '\\') &&
                   character >= 0x20 &&
                   character != 0x7F;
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
            // 三元运算符是表达式，不是语句。正则把它改写成 if 语句后，
            // "x = a ? b : c" 会变成 "x = if (a) { b; } else { c; }"（语法错误）。
            // 这类变换必须基于 AST，这里保持原文。
            return code;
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
            try
            {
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
            }
            catch (RegexMatchTimeoutException)
            {
                // 正则回溯超时，保留原内容，不能让整次反混淆失败。
                return result;
            }

            return result;
        }

        /// <summary>
        /// 移除未使用的变量（基础实现）
        /// </summary>
        private static string RemoveUnusedVariables(string code)
        {
            // 只删除“初始化表达式没有副作用”的未使用变量。
            // 原实现会把 var x = f(); 整段删掉，丢掉函数调用副作用。
            var varPattern = new Regex(@"(?<![\w$.])var\s+([A-Za-z_$][\w$]*)\s*=\s*([^;]+);");
            var matches = varPattern.Matches(code);

            // 从后往前删除，避免前面的删除让后面的 Match.Index 失效。
            foreach (Match match in matches.Cast<Match>().Reverse())
            {
                // 字符串/注释里出现的 var x=1; 不是真实声明，不能删。
                if (JsCodeScanner.IsInsideStringOrComment(code, match.Index))
                    continue;

                var variableName = match.Groups[1].Value;
                var initializer = match.Groups[2].Value.Trim();

                if (HasSideEffects(initializer))
                    continue;

                var usagePattern = new Regex($@"(?<![\w$.]){Regex.Escape(variableName)}(?![\w$])");
                var usageCount = 0;
                foreach (Match usage in usagePattern.Matches(code))
                {
                    if (!JsCodeScanner.IsInsideStringOrComment(code, usage.Index))
                        usageCount++;
                }

                if (usageCount == 1)
                {
                    code = code.Remove(match.Index, match.Length);
                }
            }

            return code;
        }

        /// <summary>
        /// 判断初始化表达式是否可能产生副作用。保守策略：不确定就当作有副作用。
        /// </summary>
        private static bool HasSideEffects(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                return true;

            // 函数调用、new、await/yield、delete、自增自减、赋值。
            return Regex.IsMatch(expression, @"[A-Za-z_$][\w$]*\s*\(") ||
                   Regex.IsMatch(expression, @"\b(?:new|await|yield|delete)\b") ||
                   expression.Contains("++", StringComparison.Ordinal) ||
                   expression.Contains("--", StringComparison.Ordinal) ||
                   Regex.IsMatch(expression, @"[^=!<>]=[^=]");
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