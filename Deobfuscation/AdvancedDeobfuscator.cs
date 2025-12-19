using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation
{
    /// <summary>
    /// 高级JavaScript反混淆器
    /// 提供更复杂的反混淆技术，包括数组还原、函数重建等
    /// </summary>
    public class AdvancedDeobfuscator
    {
        /// <summary>
        /// 反混淆结果
        /// </summary>
        public class DeobfuscationResult
        {
            public string Code { get; set; } = string.Empty;
            public List<string> AppliedTechniques { get; set; } = new List<string>();
            public bool Success { get; set; }
            public string ErrorMessage { get; set; } = string.Empty;
            public TimeSpan ProcessingTime { get; set; }
        }

        private readonly JsDeobfuscator _basicDeobfuscator;

        public AdvancedDeobfuscator()
        {
            _basicDeobfuscator = new JsDeobfuscator();
        }

        /// <summary>
        /// 执行高级反混淆
        /// </summary>
        /// <param name="code">混淆的JavaScript代码</param>
        /// <returns>反混淆结果</returns>
        public DeobfuscationResult AdvancedDeobfuscate(string code)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = new DeobfuscationResult();

            try
            {
                string currentCode = code;

                // 1. 基础反混淆
                currentCode = _basicDeobfuscator.Deobfuscate(currentCode);
                result.AppliedTechniques.Add("基础反混淆");

                // 2. 数组还原
                currentCode = RestoreStringArrays(currentCode);
                if (currentCode != code) result.AppliedTechniques.Add("字符串数组还原");

                // 3. 函数内联
                currentCode = InlineSimpleFunctions(currentCode);
                if (currentCode != code) result.AppliedTechniques.Add("简单函数内联");

                // 4. 常量传播
                currentCode = ConstantPropagation(currentCode);
                if (currentCode != code) result.AppliedTechniques.Add("常量传播");

                // 5. 表达式简化
                currentCode = SimplifyExpressions(currentCode);
                if (currentCode != code) result.AppliedTechniques.Add("表达式简化");

                result.Code = currentCode;
                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"高级反混淆失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        /// <summary>
        /// 还原字符串数组
        /// </summary>
        private string RestoreStringArrays(string code)
        {
            string result = code;

            // 查找常见的字符串数组模式
            var arrayPattern = @"var\s+(\w+)\s*=\s*\[([^\]]+)\]\s*;";
            var matches = Regex.Matches(result, arrayPattern);

            foreach (Match match in matches)
            {
                var arrayName = match.Groups[1].Value;
                var arrayContent = match.Groups[2].Value;

                try
                {
                    // 解析数组内容
                    var items = ParseStringArray(arrayContent);
                    
                    // 在代码中查找数组的使用并替换
                    result = ReplaceArrayAccesses(result, arrayName, items);
                }
                catch
                {
                    // 解析失败，跳过这个数组
                    continue;
                }
            }

            return result;
        }

        /// <summary>
        /// 解析字符串数组
        /// </summary>
        private List<string> ParseStringArray(string arrayContent)
        {
            var items = new List<string>();
            var currentItem = new StringBuilder();
            bool inString = false;
            char stringDelimiter = '\0';
            bool escapeNext = false;

            foreach (char c in arrayContent)
            {
                if (escapeNext)
                {
                    currentItem.Append(c);
                    escapeNext = false;
                    continue;
                }

                if (c == '\\')
                {
                    currentItem.Append(c);
                    escapeNext = true;
                    continue;
                }

                if (!inString && (c == '\'' || c == '"'))
                {
                    inString = true;
                    stringDelimiter = c;
                    continue;
                }

                if (inString && c == stringDelimiter)
                {
                    inString = false;
                    items.Add(currentItem.ToString());
                    currentItem.Clear();
                    continue;
                }

                if (inString)
                {
                    currentItem.Append(c);
                }
            }

            return items;
        }

        /// <summary>
        /// 替换数组访问
        /// </summary>
        private string ReplaceArrayAccesses(string code, string arrayName, List<string> items)
        {
            string result = code;

            // 查找数组访问模式：数组名[索引]
            var accessPattern = $@"{arrayName}\s*\[\s*(\d+)\s*\]";
            var matches = Regex.Matches(result, accessPattern);

            foreach (Match match in matches)
            {
                var indexStr = match.Groups[1].Value;
                if (int.TryParse(indexStr, out int index) && index >= 0 && index < items.Count)
                {
                    // 用实际字符串替换数组访问
                    var replacement = $"\"{items[index]}\"";
                    result = result.Replace(match.Value, replacement);
                }
            }

            return result;
        }

        /// <summary>
        /// 内联简单函数
        /// </summary>
        private string InlineSimpleFunctions(string code)
        {
            string result = code;

            // 查找简单的返回函数
            var functionPattern = @"function\s+(\w+)\s*\(([^)]*)\)\s*\{\s*return\s+([^;]+);\s*\}";
            var matches = Regex.Matches(result, functionPattern);

            foreach (Match match in matches)
            {
                var functionName = match.Groups[1].Value;
                var parameters = match.Groups[2].Value;
                var returnExpression = match.Groups[3].Value;

                // 只处理无参数或单参数的简单函数
                var paramCount = parameters.Split(',').Count(p => !string.IsNullOrWhiteSpace(p));
                if (paramCount <= 1)
                {
                    // 在代码中查找函数调用并替换
                    result = ReplaceFunctionCalls(result, functionName, parameters, returnExpression);
                }
            }

            return result;
        }

        /// <summary>
        /// 替换函数调用
        /// </summary>
        private string ReplaceFunctionCalls(string code, string functionName, string parameters, string returnExpression)
        {
            string result = code;

            // 查找函数调用
            var callPattern = $@"{functionName}\s*\(([^)]*)\)";
            var matches = Regex.Matches(result, callPattern);

            foreach (Match match in matches)
            {
                var arguments = match.Groups[1].Value;
                var argList = arguments.Split(',').Select(arg => arg.Trim()).ToArray();
                var paramList = parameters.Split(',').Select(param => param.Trim()).ToArray();

                if (argList.Length == paramList.Length)
                {
                    // 替换参数
                    string replacedExpression = returnExpression;
                    for (int i = 0; i < paramList.Length; i++)
                    {
                        replacedExpression = replacedExpression.Replace(paramList[i], argList[i]);
                    }

                    result = result.Replace(match.Value, replacedExpression);
                }
            }

            return result;
        }

        /// <summary>
        /// 常量传播
        /// </summary>
        private string ConstantPropagation(string code)
        {
            string result = code;

            // 查找常量赋值
            var constPattern = @"var\s+(\w+)\s*=\s*([^;]+);";
            var matches = Regex.Matches(result, constPattern);

            var constants = new Dictionary<string, string>();

            foreach (Match match in matches)
            {
                var varName = match.Groups[1].Value;
                var value = match.Groups[2].Value.Trim();

                // 只处理简单的常量（数字、字符串、布尔值）
                if (IsSimpleConstant(value))
                {
                    constants[varName] = value;
                }
            }

            // 替换常量使用
            foreach (var constant in constants)
            {
                var usagePattern = $@"\b{constant.Key}\b";
                result = Regex.Replace(result, usagePattern, constant.Value);
            }

            return result;
        }

        /// <summary>
        /// 检查是否为简单常量
        /// </summary>
        private bool IsSimpleConstant(string value)
        {
            return Regex.IsMatch(value, @"^(\d+|""[^""]*""|'[^']*'|true|false|null)$");
        }

        /// <summary>
        /// 简化表达式
        /// </summary>
        private string SimplifyExpressions(string code)
        {
            string result = code;

            // 简化布尔表达式
            result = Regex.Replace(result, @"true\s*\?\s*([^:]+)\s*:\s*([^;]+)", "$1");
            result = Regex.Replace(result, @"false\s*\?\s*([^:]+)\s*:\s*([^;]+)", "$2");

            // 简化数学表达式
            result = Regex.Replace(result, @"\b0\s*\*\s*(\w+)", "0");
            result = Regex.Replace(result, @"\b1\s*\*\s*(\w+)", "$1");
            result = Regex.Replace(result, @"\b0\s*\+\s*(\w+)", "$1");

            return result;
        }

        /// <summary>
        /// 提取代码中的字符串
        /// </summary>
        /// <param name="code">JavaScript代码</param>
        /// <returns>代码中所有的字符串列表</returns>
        public List<string> ExtractStrings(string code)
        {
            var strings = new List<string>();
            
            // 匹配单引号字符串
            var singleQuoteMatches = Regex.Matches(code, @"'(?:\\.|[^'\\])*'");
            foreach (Match match in singleQuoteMatches)
            {
                strings.Add(match.Value);
            }

            // 匹配双引号字符串
            var doubleQuoteMatches = Regex.Matches(code, @"""(?:\\.|[^""\\])*""");
            foreach (Match match in doubleQuoteMatches)
            {
                strings.Add(match.Value);
            }

            return strings;
        }

        /// <summary>
        /// 分析代码特征
        /// </summary>
        /// <param name="code">JavaScript代码</param>
        /// <returns>代码特征分析结果</returns>
        public CodeAnalysisResult AnalyzeCode(string code)
        {
            var analysis = new CodeAnalysisResult();

            if (string.IsNullOrEmpty(code))
                return analysis;

            // 基本统计
            analysis.TotalLines = code.Split('\n').Length;
            analysis.TotalCharacters = code.Length;

            // 字符串分析
            var strings = ExtractStrings(code);
            analysis.StringCount = strings.Count;
            analysis.TotalStringLength = strings.Sum(s => s.Length);

            // 函数分析
            var functionMatches = Regex.Matches(code, @"function\s+(\w+)\s*\(");
            analysis.FunctionCount = functionMatches.Count;

            // 变量分析
            var varMatches = Regex.Matches(code, @"var\s+(\w+)");
            analysis.VariableCount = varMatches.Count;

            // 混淆检测
            analysis.ObfuscationScore = JsDeobfuscator.CalculateObfuscationScore(code);
            analysis.IsObfuscated = JsDeobfuscator.IsObfuscated(code);

            return analysis;
        }
    }

    /// <summary>
    /// 代码分析结果
    /// </summary>
    public class CodeAnalysisResult
    {
        public int TotalLines { get; set; }
        public int TotalCharacters { get; set; }
        public int StringCount { get; set; }
        public int TotalStringLength { get; set; }
        public int FunctionCount { get; set; }
        public int VariableCount { get; set; }
        public int ObfuscationScore { get; set; }
        public bool IsObfuscated { get; set; }
    }
}