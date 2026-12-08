using JSDecryptor.Core;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation
{
    /// <summary>
    /// 基于机器学习的反混淆器
    /// 使用预训练模型识别和还原混淆代码
    /// </summary>
    public partial class MachineLearningDeobfuscator : IJsDecryptorPlugin
    {
        public string Name => "机器学习反混淆器";
        public string Version => "1.0.0";
        public string Description => "使用机器学习模型识别和还原复杂混淆代码";

        // 正则表达式定义
        [GeneratedRegex(@"\bfunction\b")]
        private static partial Regex FunctionKeywordRegex();

        [GeneratedRegex(@"\bvar\b|\blet\b|\bconst\b")]
        private static partial Regex VariableKeywordRegex();

        [GeneratedRegex(@"\breturn\b")]
        private static partial Regex ReturnKeywordRegex();

        [GeneratedRegex(@"_0x[0-9a-fA-F]+")]
        private static partial Regex HexIdentifierRegex();

        [GeneratedRegex(@"\['[^']+'\]")]
        private static partial Regex ArrayStringAccessRegex();

        [GeneratedRegex(@"\.\""([^\""]+)\""")]
        private static partial Regex PropertyAccessRegex();

        [GeneratedRegex(@"\\x([0-9A-Fa-f]{2})")]
        private static partial Regex HexEscapeRegex();

        [GeneratedRegex(@"\\u([0-9A-Fa-f]{4})")]
        private static partial Regex UnicodeEscapeRegex();

        [GeneratedRegex(@"(\w+)\s*\?\s*([^:]+)\s*:\s*([^;]+);")]
        private static partial Regex TernaryOperatorRegex();

        [GeneratedRegex(@";\s*;")]
        private static partial Regex DoubleSemicolonRegex();

        [GeneratedRegex(@"\{\s*\}")]
        private static partial Regex EmptyBlockRegex();
        
        // 死代码消除相关正则表达式
        [GeneratedRegex(@"return\s+[^;]+;\s*[^}]*\}")]
        private static partial Regex ReturnFollowedByCodeRegex();
        
        [GeneratedRegex(@"throw\s+[^;]+;\s*[^}]*\}")]
        private static partial Regex ThrowFollowedByCodeRegex();
        
        [GeneratedRegex(@"var\s+\w+\s*=\s*[^;]+;\s*return\s+[^;]+;\s*\}")]
        private static partial Regex UnusedVarBeforeReturnRegex();
        
        [GeneratedRegex(@"let\s+\w+\s*=\s*[^;]+;\s*return\s+[^;]+;\s*\}")]
        private static partial Regex UnusedLetBeforeReturnRegex();
        
        [GeneratedRegex(@"const\s+\w+\s*=\s*[^;]+;\s*return\s+[^;]+;\s*\}")]
        private static partial Regex UnusedConstBeforeReturnRegex();
        
        [GeneratedRegex(@"//.*$", RegexOptions.Multiline)]
        private static partial Regex SingleLineCommentRegex();
        
        [GeneratedRegex(@"/\*[\s\S]*?\*/")]
        private static partial Regex MultiLineCommentRegex();

        [GeneratedRegex(@"function\s+(\w+)\s*\(\)\s*\{\s*return\s+([^;]+);\s*\}")]
        private static partial Regex SimpleReturnFunctionRegex();

        [GeneratedRegex(@"(\w+)\s*\(\s*\)")]
        private static partial Regex FunctionCallRegex();
        
        // 函数内联相关正则表达式
        [GeneratedRegex(@"function\s+(\w+)\s*\((\w+)\)\s*\{\s*return\s+(\2)\s*([+\-*/%])\s*([^;]+);\s*\}")]
        private static partial Regex SingleParamMathFunctionRegex();
        
        [GeneratedRegex(@"function\s+(\w+)\s*\((\w+)\)\s*\{\s*return\s+([^;]+)\s*([+\-*/%])\s*(\2);\s*\}")]
        private static partial Regex SingleParamMathReverseFunctionRegex();
        
        [GeneratedRegex(@"function\s+(\w+)\s*\((\w+)\)\s*\{\s*return\s+([^;]+);\s*\}")]
        private static partial Regex SingleParamReturnFunctionRegex();
        
        [GeneratedRegex(@"(\w+)\s*\(\s*([^)]+)\s*\)")]
        private static partial Regex SingleParamFunctionCallRegex();
        
        // 控制流重构相关正则表达式
        [GeneratedRegex(@"if\s*\(\s*(\w+)\s*\)\s*\{\s*return\s+true;\s*\}\s*else\s*\{\s*return\s+false;\s*\}")]
        private static partial Regex BooleanReturnRegex();
        
        [GeneratedRegex(@"if\s*\(\s*!(\w+)\s*\)\s*\{\s*return\s+false;\s*\}\s*else\s*\{\s*return\s+true;\s*\}")]
        private static partial Regex NegatedBooleanReturnRegex();
        
        [GeneratedRegex(@"if\s*\(\s*(\w+)\s*\)\s*\{\s*(\w+)\s*=\s*true;\s*\}\s*else\s*\{\s*(\w+)\s*=\s*false;\s*\}")]
        private static partial Regex BooleanAssignmentRegex();
        
        [GeneratedRegex(@"if\s*\(\s*!(\w+)\s*\)\s*\{\s*(\w+)\s*=\s*false;\s*\}\s*else\s*\{\s*(\w+)\s*=\s*true;\s*\}")]
        private static partial Regex NegatedBooleanAssignmentRegex();
        
        [GeneratedRegex(@"\(\s*(\w+)\s*\)")]
        private static partial Regex UnnecessaryParenthesesRegex();
        
        [GeneratedRegex(@"switch\s*\(\s*(\w+)\s*\)\s*\{\s*case\s*([^:]+):\s*return\s*([^;]+);\s*default:\s*return\s*([^;]+);\s*\}")]
        private static partial Regex SimpleSwitchReturnRegex();

        [GeneratedRegex(@"\b[a-zA-Z_][a-zA-Z0-9_]*\b")]
        private static partial Regex IdentifierPatternRegex();

        [GeneratedRegex(@"\\x[0-9a-fA-F]{2}")]
        private static partial Regex HexEscapePatternRegex();

        [GeneratedRegex(@"\\u[0-9a-fA-F]{4}")]
        private static partial Regex UnicodeEscapePatternRegex();

        [GeneratedRegex(@"fromCharCode\s*\(")]
        private static partial Regex FromCharCodePatternRegex();

        [GeneratedRegex(@"eval\s*\(")]
        private static partial Regex EvalPatternRegex();

        [GeneratedRegex(@"escape\s*\(")]
        private static partial Regex EscapePatternRegex();

        [GeneratedRegex(@"unescape\s*\(")]
        private static partial Regex UnescapePatternRegex();

        private readonly MLModel? _model = new();
        private readonly bool _modelLoaded;

        public MachineLearningDeobfuscator()
        {
            (_modelLoaded, _model) = LoadModel();
        }

        

        /// <summary>
        /// 加载机器学习模型
        /// </summary>
        private static (bool, MLModel?) LoadModel()
        {
            try
            {
                var model = new MLModel();
                return (true, model);
            }
            catch
            {
                return (false,null);
            }
        }

        public bool CanHandle(string content)
        {
            if (string.IsNullOrEmpty(content) || !_modelLoaded)
                return false;

            // 使用启发式方法判断是否需要机器学习处理
            return CalculateComplexityScore(content) > 0.7;
        }

        public PluginResult Process(string content, PluginContext context)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = new PluginResult();

            try
            {
                // 特征提取
                var features = ExtractFeatures(content);

                // 使用模型预测
                var prediction = MLModel.Predict(features);

                // 应用反混淆策略
                var processedContent = ApplyDeobfuscationStrategies(content, prediction);

                result.ProcessedContent = processedContent;
                result.Success = true;
                result.Metadata["Confidence"] = prediction.Confidence;
                result.Metadata["Strategy"] = prediction.Strategy;
                result.Metadata["AppliedStrategies"] = string.Join(", ", prediction.AppliedStrategies);
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"机器学习反混淆失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        /// <summary>
        /// 计算代码复杂度分数
        /// </summary>
        private static double CalculateComplexityScore(string code)
        {
            if (string.IsNullOrEmpty(code))
                return 0;

            var score = 0.0;

            // 1. 信息熵
            score += CalculateEntropy(code) * 0.3;

            // 2. 标识符长度分布
            score += CalculateIdentifierLengthVariance(code) * 0.2;

            // 3. 控制流复杂度
            score += CalculateControlFlowComplexity(code) * 0.3;

            // 4. 字符串模式
            score += CalculateStringPatternScore(code) * 0.2;

            return Math.Min(score, 1.0);
        }

        /// <summary>
        /// 计算信息熵
        /// </summary>
        private static double CalculateEntropy(string text)
        {
            var charCounts = new Dictionary<char, int>();
            foreach (char c in text)
            {
                if (charCounts.TryGetValue(c, out int value))
                    charCounts[c] = ++value;
                else
                    charCounts[c] = 1;
            }

            double entropy = 0;
            int length = text.Length;

            foreach (var count in charCounts.Values)
            {
                double probability = (double)count / length;
                entropy -= probability * Math.Log(probability, 2);
            }

            // 归一化到0-1
            return entropy / 8; // 最大熵约为8（256个字符均匀分布）
        }

        /// <summary>
        /// 计算标识符长度方差
        /// </summary>
        private static double CalculateIdentifierLengthVariance(string code)
        {
            var matches = IdentifierPatternRegex().Matches(code);

            if (matches.Count == 0)
                return 0;

            var lengths = matches.Select(m => m.Length).ToList();
            var average = lengths.Average();
            var variance = lengths.Sum(l => Math.Pow(l - average, 2)) / lengths.Count;

            // 高方差可能表示混淆
            return Math.Min(variance / 100, 1.0);
        }

        /// <summary>
        /// 计算控制流复杂度
        /// </summary>
        private static double CalculateControlFlowComplexity(string code)
        {
            var complexity = 0;

            // 统计控制流关键字
            var controlFlowKeywords = new[] { "if", "else", "for", "while", "switch", "case", "break", "continue", "return" };
            foreach (var keyword in controlFlowKeywords)
            {
                // 使用字符串查找代替正则表达式，提高性能
                int index = 0;
                while ((index = code.IndexOf($" {keyword} ", index)) != -1)
                {
                    complexity++;
                    index += keyword.Length + 2; // +2 是因为要跳过前后的空格
                }
                // 检查行首和行尾的情况
                if (code.StartsWith($"{keyword} ")) complexity++;
                if (code.EndsWith($" {keyword}")) complexity++;
            }

            // 统计嵌套深度
            complexity += CalculateNestingDepth(code);

            return Math.Min(complexity / 100.0, 1.0);
        }

        /// <summary>
        /// 计算嵌套深度
        /// </summary>
        private static int CalculateNestingDepth(string code)
        {
            int depth = 0;
            int maxDepth = 0;

            foreach (char c in code)
            {
                if (c == '{' || c == '(' || c == '[')
                {
                    depth++;
                    maxDepth = Math.Max(maxDepth, depth);
                }
                else if (c == '}' || c == ')' || c == ']')
                {
                    depth--;
                }
            }

            return maxDepth;
        }

        /// <summary>
        /// 计算字符串模式分数
        /// </summary>
        private static double CalculateStringPatternScore(string code)
        {
            var score = 0.0;

            // 使用生成的正则表达式方法代替内联调用
            score += HexEscapePatternRegex().Matches(code).Count * 0.1;
            score += UnicodeEscapePatternRegex().Matches(code).Count * 0.1;
            score += FromCharCodePatternRegex().Matches(code).Count * 0.1;
            score += EvalPatternRegex().Matches(code).Count * 0.1;
            score += EscapePatternRegex().Matches(code).Count * 0.1;
            score += UnescapePatternRegex().Matches(code).Count * 0.1;

            return Math.Min(score, 1.0);
        }

        /// <summary>
        /// 提取特征向量
        /// </summary>
        private static double[] ExtractFeatures(string code)
        {
            var features = new List<double>
            {
                // 基础统计特征
                code.Length / 10000.0, // 归一化长度
                CalculateEntropy(code),
                CalculateIdentifierLengthVariance(code),
                CalculateControlFlowComplexity(code),
                CalculateStringPatternScore(code),

                // 语法特征
                FunctionKeywordRegex().Matches(code).Count / 10.0,
                VariableKeywordRegex().Matches(code).Count / 50.0,
                ReturnKeywordRegex().Matches(code).Count / 20.0,
                // 混淆特定特征
                HexIdentifierRegex().Matches(code).Count / 10.0,
                ArrayStringAccessRegex().Matches(code).Count / 5.0,
                PropertyAccessRegex().Matches(code).Count / 5.0,
            };

            return [.. features];
        }

        /// <summary>
        /// 应用反混淆策略
        /// </summary>
        private static string ApplyDeobfuscationStrategies(string code, MLPrediction prediction)
        {
            var result = code;

            // 根据模型预测应用不同的策略
            foreach (var strategy in prediction.AppliedStrategies)
            {
                switch (strategy)
                {
                    case "StringDecryption":
                        result = ApplyStringDecryption(result);
                        break;
                    case "ControlFlowRestructuring":
                        result = ApplyControlFlowRestructuring(result);
                        break;
                    case "DeadCodeElimination":
                        result = ApplyDeadCodeElimination(result);
                        break;
                    case "FunctionInlining":
                        result = ApplyFunctionInlining(result);
                        break;
                }
            }

            return result;
        }
        /// <summary>
        /// 实现字符串解密
        /// </summary>
        /// <param name="code"></param>
        /// <returns></returns>
        private static string ApplyStringDecryption(string code)
        {
            // 实现字符串解密逻辑
            var result = code;

            // 处理十六进制转义
            result = HexEscapeRegex().Replace(result, match =>
            {
                try
                {
                    return ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString();
                }
                catch
                {
                    return match.Value;
                }
            });

            // 处理Unicode转义
            result = UnicodeEscapeRegex().Replace(result, match =>
            {
                try
                {
                    return ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString();
                }
                catch
                {
                    return match.Value;
                }
            });

            return result;
        }
        /// <summary>
        /// 实现控制流重构
        /// </summary>
        /// <param name="code"></param>
        /// <returns></returns>
        private static string ApplyControlFlowRestructuring(string code)
        {
            // 实现控制流重构逻辑
            var result = code;

            // 简化三元运算符：直接把表达式改写成 if 语句会在赋值上下文中产生
            // "a = if (...)" 这样的非法语法，已下线，等 AST 支持后再做。
            // result = TernaryOperatorRegex().Replace(result, "if ($1) { $2; } else { $3; }");
            
            // 简化布尔返回值。原替换 "return $1;" 返回的是条件值本身，
            // 条件为对象/数字时与 true/false 并不等价，必须显式转布尔。
            result = BooleanReturnRegex().Replace(result, "return !!$1;");
            result = NegatedBooleanReturnRegex().Replace(result, "return !!$1;");

            // 简化布尔赋值
            result = BooleanAssignmentRegex().Replace(result, match =>
                match.Groups[2].Value == match.Groups[3].Value
                    ? $"{match.Groups[2].Value} = !!{match.Groups[1].Value};"
                    : match.Value);
            result = NegatedBooleanAssignmentRegex().Replace(result, match =>
                match.Groups[2].Value == match.Groups[3].Value
                    ? $"{match.Groups[2].Value} = !!{match.Groups[1].Value};"
                    : match.Value);
            
            // 移除不必要的括号：\(\s*(\w+)\s*\) 会把 f(a) 改成 f a、if (x) 改成 if x，
            // 直接破坏语法，已下线。
            // result = UnnecessaryParenthesesRegex().Replace(result, "$1");
            
            // 简化简单的switch语句为三元运算符
            result = SimpleSwitchReturnRegex().Replace(result, "return $1 === $2 ? $3 : $4;");

            return result;
        }
        /// <summary>
        /// 实现死代码消除
        /// </summary>
        /// <param name="code"></param>
        /// <returns></returns>
        private static string ApplyDeadCodeElimination(string code)
        {
            // 实现死代码消除逻辑
            var result = code;

            // 移除空语句
            result = DoubleSemicolonRegex().Replace(result, ";");

            // 移除空的代码块
            result = EmptyBlockRegex().Replace(result, "");
            
            // 移除return语句后的代码
            result = ReturnFollowedByCodeRegex().Replace(result, match =>
            {
                // 只保留return语句和最后的大括号
                var returnStatement = match.Value[..(match.Value.IndexOf('}') + 1)];
                return returnStatement;
            });
            
            // 移除throw语句后的代码
            result = ThrowFollowedByCodeRegex().Replace(result, match =>
            {
                // 只保留throw语句和最后的大括号
                var throwStatement = match.Value[..(match.Value.IndexOf('}') + 1)];
                return throwStatement;
            });
            
            // 移除return前的未使用变量（简单模式）
            // 注意：这是一个简单的实现，实际应用中需要更复杂的变量使用检测
            result = UnusedVarBeforeReturnRegex().Replace(result, match =>
            {
                // 只保留return语句
                var returnMatch = ReturnKeywordRegex().Match(match.Value);
                return returnMatch.Success ? returnMatch.Value + " }" : match.Value;
            });
            
            result = UnusedLetBeforeReturnRegex().Replace(result, match =>
            {
                // 只保留return语句
                var returnMatch = ReturnKeywordRegex().Match(match.Value);
                return returnMatch.Success ? returnMatch.Value + " }" : match.Value;
            });
            
            result = UnusedConstBeforeReturnRegex().Replace(result, match =>
            {
                // 只保留return语句
                var returnMatch = ReturnKeywordRegex().Match(match.Value);
                return returnMatch.Success ? returnMatch.Value + " }" : match.Value;
            });
            
            // 可选：移除注释
            // result = SingleLineCommentRegex().Replace(result, "");
            // result = MultiLineCommentRegex().Replace(result, "");

            return result;
        }
        /// <summary>
        /// 实现函数内联
        /// </summary>
        /// <param name="code"></param>
        /// <returns></returns>
        private static string ApplyFunctionInlining(string code)
        {
            var result = code;

            // 原实现在 Regex.Replace 的回调里修改外层 result，最终会被 Replace 的返回值覆盖，
            // 结果只删掉了函数定义、调用却没内联，运行时会直接 ReferenceError。
            // 这里改为两阶段：先内联调用，再删除定义。

            // 1. 无参返回函数：function f() { return X; }
            foreach (Match match in SimpleReturnFunctionRegex().Matches(result))
            {
                var functionName = match.Groups[1].Value;
                var returnValue = match.Groups[2].Value;

                var callPattern = new Regex($@"(?<![\w$.]){Regex.Escape(functionName)}\s*\(\s*\)(?![\w$])");
                result = JsCodeScanner.ReplaceOutsideLiterals(result, callPattern, _ => $"({returnValue})");
                result = RemoveFunctionDefinition(result, functionName);
            }

            // 2. 单参数数学函数：function f(x) { return x + 5; }
            foreach (Match match in SingleParamMathFunctionRegex().Matches(result))
            {
                var functionName = match.Groups[1].Value;
                var value = match.Groups[5].Value;
                var operatorChar = match.Groups[4].Value;

                result = InlineSingleParamCalls(result, functionName, arg => $"{arg} {operatorChar} {value}");
                result = RemoveFunctionDefinition(result, functionName);
            }

            // 3. 单参数数学函数（反向）：function f(x) { return 5 + x; }
            foreach (Match match in SingleParamMathReverseFunctionRegex().Matches(result))
            {
                var functionName = match.Groups[1].Value;
                var value = match.Groups[3].Value;
                var operatorChar = match.Groups[4].Value;

                result = InlineSingleParamCalls(result, functionName, arg => $"{value} {operatorChar} {arg}");
                result = RemoveFunctionDefinition(result, functionName);
            }

            // 4. 单参数返回函数：function f(x) { return x * 2; }
            foreach (Match match in SingleParamReturnFunctionRegex().Matches(result))
            {
                var functionName = match.Groups[1].Value;
                var paramName = match.Groups[2].Value;
                var returnExpression = match.Groups[3].Value;

                result = InlineSingleParamCalls(result, functionName, arg =>
                    Regex.Replace(returnExpression, $@"\b{Regex.Escape(paramName)}\b", _ => arg));
                result = RemoveFunctionDefinition(result, functionName);
            }

            return result;
        }

        /// <summary>
        /// 替换单参数函数的调用。只处理参数中不含括号的简单调用，嵌套调用保留原样。
        /// </summary>
        private static string InlineSingleParamCalls(string code, string functionName, Func<string, string> buildReplacement)
        {
            var callPattern = new Regex($@"(?<![\w$.]){Regex.Escape(functionName)}\s*\(\s*([^()]*)\s*\)(?![\w$])");
            return JsCodeScanner.ReplaceOutsideLiterals(code, callPattern,
                match => buildReplacement(match.Groups[1].Value.Trim()));
        }

        /// <summary>
        /// 删除函数定义。函数体含嵌套大括号时正则不会匹配，宁可保留定义也不误删。
        /// </summary>
        private static string RemoveFunctionDefinition(string code, string functionName)
        {
            var definitionPattern = new Regex(
                $@"function\s+{Regex.Escape(functionName)}\s*\([^)]*\)\s*\{{[^}}]*\}}",
                RegexOptions.Singleline);
            return JsCodeScanner.ReplaceOutsideLiterals(code, definitionPattern, _ => string.Empty);
        }
        
    }

    // 模拟机器学习模型
    //internal class MLModel
    //{
    //    public static MLPrediction Predict(double[] features)
    //    {
    //        // 模拟预测逻辑
    //        return new MLPrediction
    //        {
    //            Confidence = 0.85,
    //            Strategy = "ComplexDeobfuscation",
    //            AppliedStrategies = [ "StringDecryption", "ControlFlowRestructuring" ]
    //        };
    //    }
    //}
    // 修复后的 MLModel 类
    internal class MLModel
    {
        public static MLPrediction Predict(double[] features)
        {
            // 使用传入的特征进行预测
            var confidence = CalculateConfidenceFromFeatures(features);
            var strategies = SelectStrategiesBasedOnFeatures(features);

            return new MLPrediction
            {
                Confidence = confidence,
                Strategy = "ComplexDeobfuscation",
                AppliedStrategies = strategies
            };
        }

        /// <summary>
        /// 根据特征计算置信度
        /// </summary>
        private static double CalculateConfidenceFromFeatures(double[] features)
        {
            if (features == null || features.Length == 0)
                return 0.5;

            // 简单的置信度计算逻辑
            // 在实际应用中，这里会使用真正的机器学习模型
            var weightedSum = 0.0;
            var weights = new[] { 0.3, 0.2, 0.3, 0.2 }; // 特征权重

            for (int i = 0; i < Math.Min(features.Length, weights.Length); i++)
            {
                weightedSum += features[i] * weights[i];
            }

            return Math.Min(weightedSum, 1.0);
        }

        /// <summary>
        /// 根据特征选择反混淆策略
        /// </summary>
        private static List<string> SelectStrategiesBasedOnFeatures(double[] features)
        {
            var strategies = new List<string>();

            if (features == null || features.Length < 4)
            {
                strategies.AddRange([ "StringDecryption", "ControlFlowRestructuring" ]);
                return strategies;
            }

            // 基于特征选择策略
            if (features[1] > 0.3) // 字符串加密特征
            {
                strategies.Add("StringDecryption");
            }

            if (features[2] > 0.4) // 控制流复杂度特征
            {
                strategies.Add("ControlFlowRestructuring");
            }

            if (features[3] > 0.2) // 死代码特征
            {
                strategies.Add("DeadCodeElimination");
            }

            // 如果没有选择任何策略，使用默认策略
            if (strategies.Count == 0)
            {
                strategies.AddRange([ "StringDecryption", "ControlFlowRestructuring" ]);
            }

            return strategies;
        }
    }
    internal class MLPrediction
    {
        public double Confidence { get; set; }
        public string Strategy { get; set; } = string.Empty;
        public List<string> AppliedStrategies { get; set; } = [];
    }
}