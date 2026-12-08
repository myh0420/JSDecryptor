using JSDecryptor.Core;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Analysis
{
    /// <summary>
    /// 代码混淆检测插件
    /// 深度分析JavaScript代码，检测各种混淆技术和模式
    /// </summary>
    public class ObfuscationDetectorPlugin : IJsDecryptorPlugin
    {
        public string Name => "代码混淆检测器";
        public string Version => "1.0.0";
        public string Description => "深度检测JavaScript代码中的各种混淆技术和模式";

        private readonly List<ObfuscationPattern> _patterns;

        public ObfuscationDetectorPlugin()
        {
            _patterns = LoadObfuscationPatterns();
        }

        public bool CanHandle(string content)
        {
            return !string.IsNullOrEmpty(content) && content.Length > 10;
        }

        public PluginResult Process(string content, PluginContext context)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = new PluginResult();

            try
            {
                var detectionResult = DetectObfuscation(content);

                result.ProcessedContent = content; // 只读检测，不修改待处理代码
                result.Success = true;
                result.Metadata["ObfuscationScore"] = detectionResult.OverallScore;
                result.Metadata["ObfuscationLevel"] = detectionResult.ObfuscationLevel;
                result.Metadata["DetectedPatterns"] = detectionResult.DetectedPatterns.Count;
                result.Metadata["DetailedAnalysis"] = detectionResult;
                result.Metadata["Annotation"] = AnnotateObfuscation(content, detectionResult);
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"混淆检测失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        private ObfuscationDetectionResult DetectObfuscation(string code)
        {
            var result = new ObfuscationDetectionResult();

            foreach (var pattern in _patterns)
            {
                var matches = Regex.Matches(code, pattern.Pattern, RegexOptions.Multiline | RegexOptions.IgnoreCase);
                if (matches.Count > 0)
                {
                    result.DetectedPatterns.Add(new PatternDetection
                    {
                        Pattern = pattern,
                        MatchCount = matches.Count,
                        Score = pattern.Severity * matches.Count
                    });
                }
            }

            // 计算总体混淆分数
            result.OverallScore = CalculateOverallScore(result.DetectedPatterns);
            result.ObfuscationLevel = DetermineObfuscationLevel(result.OverallScore);

            // 执行高级分析
            PerformAdvancedAnalysis(code, result);

            return result;
        }

        private static List<ObfuscationPattern> LoadObfuscationPatterns()
        {
            return [
                new ObfuscationPattern
                {
                    Name = "Eval执行",
                    Pattern = @"eval\s*\(\s*[^)]+\s*\)",
                    Description = "使用eval执行动态生成的代码",
                    Severity = 8,
                    Category = "DynamicExecution"
                },
                new ObfuscationPattern
                {
                    Name = "字符串编码（十六进制）",
                    Pattern = @"\\x[0-9a-fA-F]{2}",
                    Description = "使用十六进制编码字符串",
                    Severity = 6,
                    Category = "StringEncoding"
                },
                new ObfuscationPattern
                {
                    Name = "字符串编码（Unicode）",
                    Pattern = @"\\u[0-9a-fA-F]{4}",
                    Description = "使用Unicode编码字符串",
                    Severity = 7,
                    Category = "StringEncoding"
                },
                new ObfuscationPattern
                {
                    Name = "字符代码转换",
                    Pattern = @"String\.fromCharCode\([^)]+\)",
                    Description = "使用fromCharCode动态构建字符串",
                    Severity = 7,
                    Category = "StringEncoding"
                },
                new ObfuscationPattern
                {
                    Name = "数组混淆",
                    Pattern = @"\['[^']+'\][\s\S]{1,50}\.join\s*\(\s*['""]['""]\s*\)",
                    Description = "使用数组和join方法混淆字符串",
                    Severity = 8,
                    Category = "ArrayObfuscation"
                },
                new ObfuscationPattern
                {
                    Name = "控制流平坦化",
                    Pattern = @"while\s*\(\s*!!?\[]\)\s*\{[\s\S]*?switch[\s\S]*?break;[\s\S]*?\}",
                    Description = "使用while+switch实现控制流平坦化",
                    Severity = 9,
                    Category = "ControlFlow"
                },
                new ObfuscationPattern
                {
                    Name = "死代码插入",
                    Pattern = @"if\s*\(\s*(?:true|false|!!?\[\])\s*\)\s*\{[^}]+\}",
                    Description = "插入永远不会执行的死代码",
                    Severity = 5,
                    Category = "DeadCode"
                },
                new ObfuscationPattern
                {
                    Name = "标识符混淆",
                    Pattern = @"_0x[0-9a-fA-F]+",
                    Description = "使用十六进制标识符名称",
                    Severity = 6,
                    Category = "IdentifierObfuscation"
                },
                new ObfuscationPattern
                {
                    Name = "函数包装",
                    Pattern = @"\(function\([^)]*\)\{[\s\S]*?\}\)\([^)]*\)",
                    Description = "使用IIFE（立即执行函数）包装代码",
                    Severity = 4,
                    Category = "FunctionWrapping"
                },
                new ObfuscationPattern
                {
                    Name = "正则表达式混淆",
                    Pattern = @"\/[^\/]+\/[gim]*\.exec\s*\([^)]+\)",
                    Description = "使用正则表达式执行进行混淆",
                    Severity = 7,
                    Category = "RegexObfuscation"
                },
                new ObfuscationPattern
                {
                    Name = "Base64编码",
                    Pattern = @"atob\s*\([^)]+\)",
                    Description = "使用Base64编码数据",
                    Severity = 6,
                    Category = "Encoding"
                },
                new ObfuscationPattern
                {
                    Name = "域名锁定",
                    Pattern = @"location\.[^.]+\s*===\s*['""][^'""]+['""]",
                    Description = "检查特定域名限制执行",
                    Severity = 3,
                    Category = "DomainLocking"
                },
                new ObfuscationPattern
                {
                    Name = "调试器检测",
                    Pattern = @"debugger;|console\.log",
                    Description = "包含调试器语句或日志输出",
                    Severity = 2,
                    Category = "AntiDebugging"
                },
                new ObfuscationPattern
                {
                    Name = "代码压缩",
                    Pattern = @";{2,}|(\w)\1{3,}",
                    Description = "高度压缩的代码特征",
                    Severity = 3,
                    Category = "Compression"
                }
            ];
        }

        private double CalculateOverallScore(List<PatternDetection> detections)
        {
            if (detections.Count == 0)
                return 0;

            var totalScore = detections.Sum(d => d.Score);
            var maxPossibleScore = _patterns.Sum(p => p.Severity * 5); // 假设每个模式最多出现5次

            return Math.Min((double)totalScore / maxPossibleScore * 100, 100);
        }

        private static ObfuscationLevel DetermineObfuscationLevel(double score)
        {
            if (score >= 80) return ObfuscationLevel.Heavy;
            if (score >= 50) return ObfuscationLevel.Medium;
            if (score >= 20) return ObfuscationLevel.Light;
            return ObfuscationLevel.None;
        }

        private static void PerformAdvancedAnalysis(string code, ObfuscationDetectionResult result)
        {
            // 熵分析
            result.Entropy = CalculateEntropy(code);

            // 标识符分析
            AnalyzeIdentifiers(code, result);

            // 控制流分析
            AnalyzeControlFlow(code, result);

            // 字符串分析
            AnalyzeStrings(code, result);
        }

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

            return entropy;
        }

        private static void AnalyzeIdentifiers(string code, ObfuscationDetectionResult result)
        {
            var identifierPattern = @"\b[a-zA-Z_][a-zA-Z0-9_]*\b";
            var matches = Regex.Matches(code, identifierPattern);

            var lengths = matches.Select(m => m.Length).ToList();
            result.AverageIdentifierLength = lengths.Count != 0 ? lengths.Average() : 0;
            result.IdentifierLengthVariance = lengths.Count != 0 ?
                lengths.Sum(l => Math.Pow(l - result.AverageIdentifierLength, 2)) / lengths.Count : 0;
        }

        private static void AnalyzeControlFlow(string code, ObfuscationDetectionResult result)
        {
            var controlFlowKeywords = new[] { "if", "else", "for", "while", "switch", "case", "break", "continue", "return", "throw" };
            result.ControlFlowComplexity = controlFlowKeywords.Sum(keyword =>
                Regex.Matches(code, $@"\b{keyword}\b").Count);
        }

        private static void AnalyzeStrings(string code, ObfuscationDetectionResult result)
        {
            var stringPattern = @"(['""])(?:\\.|[^\\])*?\1";
            var matches = Regex.Matches(code, stringPattern);

            result.StringCount = matches.Count;
            result.AverageStringLength = matches.Count != 0 ?
                matches.Average(m => m.Length) : 0;

            // 计算编码字符串的比例
            var encodedStrings = matches.Count(m =>
                m.Value.Contains("\\x") || m.Value.Contains("\\u"));
            result.EncodedStringRatio = matches.Count > 0 ?
                (double)encodedStrings / matches.Count : 0;
        }

        private static string AnnotateObfuscation(string code, ObfuscationDetectionResult result)
        {
            var annotation = new StringBuilder();
            annotation.AppendLine("/*");
            annotation.AppendLine(" * 🔍 代码混淆检测报告");
            annotation.AppendLine(" *");
            annotation.AppendLine($" * 总体混淆分数: {result.OverallScore:F1}/100");
            annotation.AppendLine($" * 混淆等级: {result.ObfuscationLevel}");
            annotation.AppendLine($" * 检测到的模式: {result.DetectedPatterns.Count} 种");
            annotation.AppendLine(" *");

            if (result.DetectedPatterns.Count != 0)
            {
                annotation.AppendLine(" * 📋 检测到的混淆模式:");
                var groupedPatterns = result.DetectedPatterns
                    .OrderByDescending(p => p.Score)
                    .GroupBy(p => p.Pattern.Category);

                foreach (var group in groupedPatterns)
                {
                    annotation.AppendLine($" *   {group.Key}:");
                    foreach (var detection in group.Take(3)) // 显示每个类别的前3个
                    {
                        annotation.AppendLine($" *     - {detection.Pattern.Name}: {detection.MatchCount} 次");
                    }
                }
                annotation.AppendLine(" *");
            }

            annotation.AppendLine(" * 📊 高级分析:");
            annotation.AppendLine($" *   信息熵: {result.Entropy:F2}");
            annotation.AppendLine($" *   平均标识符长度: {result.AverageIdentifierLength:F1}");
            annotation.AppendLine($" *   控制流复杂度: {result.ControlFlowComplexity}");
            annotation.AppendLine($" *   字符串数量: {result.StringCount}");
            annotation.AppendLine($" *   编码字符串比例: {result.EncodedStringRatio:P1}");
            annotation.AppendLine(" *");

            annotation.AppendLine(" * 💡 建议:");
            var suggestions = GetSuggestions(result);
            foreach (var suggestion in suggestions)
            {
                annotation.AppendLine($" *   {suggestion}");
            }

            annotation.AppendLine(" */");
            annotation.AppendLine();

            return annotation.ToString() + code;
        }

        private static List<string> GetSuggestions(ObfuscationDetectionResult result)
        {
            var suggestions = new List<string>();

            if (result.ObfuscationLevel >= ObfuscationLevel.Medium)
            {
                suggestions.Add("此代码使用了中等或高级混淆技术");
            }

            if (result.DetectedPatterns.Any(p => p.Pattern.Category == "DynamicExecution"))
            {
                suggestions.Add("检测到动态代码执行(eval)，可能存在安全风险");
            }

            if (result.EncodedStringRatio > 0.3)
            {
                suggestions.Add("大量字符串被编码，建议进行字符串解密");
            }

            if (result.ControlFlowComplexity > 50)
            {
                suggestions.Add("控制流复杂度较高，可能包含控制流平坦化");
            }

            if (suggestions.Count == 0)
            {
                suggestions.Add("代码相对清晰，混淆程度较低");
            }

            return suggestions;
        }
    }

    /// <summary>
    /// 混淆模式定义
    /// </summary>
    public class ObfuscationPattern
    {
        public string Name { get; set; } = string.Empty;
        public string Pattern { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Severity { get; set; } // 1-10
        public string Category { get; set; } = string.Empty;
    }

    /// <summary>
    /// 混淆检测结果
    /// </summary>
    public class ObfuscationDetectionResult
    {
        public List<PatternDetection> DetectedPatterns { get; set; } = [];
        public double OverallScore { get; set; }
        public ObfuscationLevel ObfuscationLevel { get; set; }
        public double Entropy { get; set; }
        public double AverageIdentifierLength { get; set; }
        public double IdentifierLengthVariance { get; set; }
        public int ControlFlowComplexity { get; set; }
        public int StringCount { get; set; }
        public double AverageStringLength { get; set; }
        public double EncodedStringRatio { get; set; }
    }

    /// <summary>
    /// 模式检测结果
    /// </summary>
    public class PatternDetection
    {
        public ObfuscationPattern Pattern { get; set; } = new();
        public int MatchCount { get; set; }
        public int Score { get; set; }
    }

    /// <summary>
    /// 混淆等级
    /// </summary>
    public enum ObfuscationLevel
    {
        None,
        Light,
        Medium,
        Heavy
    }
}