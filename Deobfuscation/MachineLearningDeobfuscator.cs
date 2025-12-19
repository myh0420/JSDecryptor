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
            var identifierPattern = @"\b[a-zA-Z_][a-zA-Z0-9_]*\b";
            var matches = Regex.Matches(code, identifierPattern);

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
                complexity += Regex.Matches(code, $@"\b{keyword}\b").Count;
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
            var suspiciousPatterns = new[]
            {
                @"\\x[0-9a-fA-F]{2}",
                @"\\u[0-9a-fA-F]{4}",
                @"fromCharCode\s*\(",
                @"eval\s*\(",
                @"escape\s*\(",
                @"unescape\s*\("
            };

            var score = 0.0;
            foreach (var pattern in suspiciousPatterns)
            {
                var matches = Regex.Matches(code, pattern);
                score += matches.Count * 0.1;
            }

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
                Regex.Matches(code, @"\bfunction\b").Count / 10.0,
                Regex.Matches(code, @"\bvar\b|\blet\b|\bconst\b").Count / 50.0,
                Regex.Matches(code, @"\breturn\b").Count / 20.0,
                // 混淆特定特征
                Regex.Matches(code, @"_0x[0-9a-fA-F]+").Count / 10.0,
                Regex.Matches(code, @"\['[^']+'\]").Count / 5.0,
                Regex.Matches(code, @"\.""([^""]+)""").Count / 5.0,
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
            result = Regex.Replace(result, @"\\x([0-9A-Fa-f]{2})", match =>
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
            result = Regex.Replace(result, @"\\u([0-9A-Fa-f]{4})", match =>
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

            // 简化三元运算符
            result = Regex.Replace(result,
                @"(\w+)\s*\?\s*([^:]+)\s*:\s*([^;]+);",
                "if ($1) { $2; } else { $3; }");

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
            result = Regex.Replace(result, @";\s*;", ";");

            // 移除空的代码块
            result = Regex.Replace(result, @"\{\s*\}", "");

            return result;
        }
        /// <summary>
        /// 实现函数内联
        /// </summary>
        /// <param name="code"></param>
        /// <returns></returns>
        private static string ApplyFunctionInlining(string code)
        {
            // 实现函数内联逻辑
            var result = code;

            // 内联简单的返回函数
            var functionPattern = @"function\s+(\w+)\s*\(\)\s*\{\s*return\s+([^;]+);\s*\}";
            result = Regex.Replace(result, functionPattern, match =>
            {
                var functionName = match.Groups[1].Value;
                var returnValue = match.Groups[2].Value;

                // 在代码中替换函数调用
                var callPattern = $@"{functionName}\s*\(\s*\)";
                result = Regex.Replace(result, callPattern, returnValue);

                return ""; // 移除函数定义
            });

            return result;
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