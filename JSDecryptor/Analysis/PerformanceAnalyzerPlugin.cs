using JSDecryptor.Core;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Analysis
{
    /// <summary>
    /// 性能分析插件
    /// 分析JavaScript代码的性能特征和潜在优化点
    /// </summary>
    public class PerformanceAnalyzerPlugin : IJsDecryptorPlugin
    {
        public string Name => "性能分析器";
        public string Version => "1.0.0";
        public string Description => "分析JavaScript代码的性能特征，识别性能瓶颈和优化机会";

        public bool CanHandle(string content)
        {
            return !string.IsNullOrEmpty(content) && content.Length > 50;
        }

        public PluginResult Process(string content, PluginContext context)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = new PluginResult();

            try
            {
                var analysis = AnalyzePerformance(content);
                var annotatedContent = AnnotatePerformance(content, analysis);

                result.ProcessedContent = annotatedContent;
                result.Success = true;
                result.Metadata["PerformanceScore"] = analysis.PerformanceScore;
                result.Metadata["PerformanceLevel"] = analysis.PerformanceLevel;
                result.Metadata["OptimizationSuggestions"] = analysis.OptimizationSuggestions.Count;
                result.Metadata["DetailedAnalysis"] = analysis;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"性能分析失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        private PerformanceAnalysis AnalyzePerformance(string code)
        {
            var analysis = new PerformanceAnalysis();

            // 分析循环性能
            AnalyzeLoops(code, analysis);

            // 分析函数调用
            AnalyzeFunctionCalls(code, analysis);

            // 分析DOM操作
            AnalyzeDomOperations(code, analysis);

            // 分析内存使用
            AnalyzeMemoryUsage(code, analysis);

            // 分析算法复杂度
            AnalyzeAlgorithmComplexity(code, analysis);

            // 计算总体性能分数
            analysis.PerformanceScore = CalculatePerformanceScore(analysis);
            analysis.PerformanceLevel = DeterminePerformanceLevel(analysis.PerformanceScore);

            // 生成优化建议
            analysis.OptimizationSuggestions = GenerateOptimizationSuggestions(analysis);

            return analysis;
        }

        private void AnalyzeLoops(string code, PerformanceAnalysis analysis)
        {
            // 检测循环类型和复杂度
            var forLoops = Regex.Matches(code, @"for\s*\(\s*[^;]+;[^;]+;[^)]+\)").Count;
            var whileLoops = Regex.Matches(code, @"while\s*\([^)]+\)").Count;
            var forEachLoops = Regex.Matches(code, @"forEach\s*\([^)]+\)").Count;

            analysis.LoopCount = forLoops + whileLoops + forEachLoops;
            analysis.ForLoopCount = forLoops;
            analysis.WhileLoopCount = whileLoops;
            analysis.ForEachLoopCount = forEachLoops;

            // 检测嵌套循环
            var nestedPattern = @"for\s*\([^)]+\)\s*\{[^{}]*for\s*\([^)]+\)";
            analysis.NestedLoopCount = Regex.Matches(code, nestedPattern).Count;

            // 检测可能的无限循环
            var infiniteLoopPattern = @"while\s*\(\s*true\s*\)|for\s*\(\s*;;\s*\)";
            analysis.PotentialInfiniteLoops = Regex.Matches(code, infiniteLoopPattern).Count;
        }

        private void AnalyzeFunctionCalls(string code, PerformanceAnalysis analysis)
        {
            // 分析递归函数
            var functionPattern = @"function\s+(\w+)\s*\([^)]*\)\s*\{[^}]*\b\1\s*\(";
            analysis.RecursiveFunctions = Regex.Matches(code, functionPattern).Count;

            // 分析闭包使用
            var closurePattern = @"function\s*\([^)]*\)\s*\{[^}]*return[^}]*\}";
            analysis.ClosureCount = Regex.Matches(code, closurePattern).Count;

            // 分析事件监听器
            var eventPattern = @"addEventListener\s*\([^)]+\)";
            analysis.EventListeners = Regex.Matches(code, eventPattern).Count;

            // 分析定时器
            var timerPattern = @"set(Timeout|Interval)\s*\([^)]+\)";
            analysis.TimerCount = Regex.Matches(code, timerPattern).Count;
        }

        private void AnalyzeDomOperations(string code, PerformanceAnalysis analysis)
        {
            // DOM查询操作
            var queryPatterns = new[]
            {
                @"document\.(getElementById|getElementsByClassName|getElementsByTagName|querySelector|querySelectorAll)",
                @"\.innerHTML\s*=",
                @"\.outerHTML\s*=",
                @"\.insertAdjacentHTML"
            };

            foreach (var pattern in queryPatterns)
            {
                analysis.DomOperations += Regex.Matches(code, pattern).Count;
            }

            // 重绘/重排操作
            var reflowPatterns = new[]
            {
                @"\.offsetWidth|\.offsetHeight|\.offsetTop|\.offsetLeft",
                @"\.clientWidth|\.clientHeight|\.clientTop|\.clientLeft",
                @"\.scrollWidth|\.scrollHeight|\.scrollTop|\.scrollLeft",
                @"\.getComputedStyle",
                @"\.getBoundingClientRect"
            };

            foreach (var pattern in reflowPatterns)
            {
                analysis.PotentialReflows += Regex.Matches(code, pattern).Count;
            }
        }

        private void AnalyzeMemoryUsage(string code, PerformanceAnalysis analysis)
        {
            // 分析全局变量
            analysis.GlobalVariables = Regex.Matches(code, @"var\s+(\w+)\s*=[^;]+;").Count;

            // 分析可能的内存泄漏模式
            var leakPatterns = new[]
            {
                @"setInterval\s*\([^)]+\)", // 未清理的定时器
                @"addEventListener[^}]+function[^}]+\)", // 未移除的事件监听器
                @"\.innerHTML\s*=\s*['""]['""]" // 清空内容但可能保留引用
            };

            analysis.PotentialMemoryLeaks = leakPatterns.Sum(pattern => Regex.Matches(code, pattern).Count);

            // 分析大对象创建
            var largeObjectPattern = @"JSON\.parse\s*\([^)]+\)|Array\s*\(\d+\)";
            analysis.LargeObjectCreations = Regex.Matches(code, largeObjectPattern).Count;
        }

        private void AnalyzeAlgorithmComplexity(string code, PerformanceAnalysis analysis)
        {
            // 检测可能的O(n²)操作
            var nestedLoopPattern = @"for\s*\([^)]+\)\s*\{[^{}]*for\s*\([^)]+\)";
            analysis.ON2Operations = Regex.Matches(code, nestedLoopPattern).Count;

            // 检测字符串连接在循环中
            var stringConcatInLoop = @"for\s*\([^)]+\)\s*\{[^}]*\+=['""][^'""]*['""]";
            analysis.StringConcatenationInLoops = Regex.Matches(code, stringConcatInLoop).Count;

            // 检测正则表达式在循环中
            var regexInLoop = @"for\s*\([^)]+\)\s*\{[^}]*new RegExp";
            analysis.RegexInLoops = Regex.Matches(code, regexInLoop).Count;
        }

        private double CalculatePerformanceScore(PerformanceAnalysis analysis)
        {
            var score = 100.0;

            // 扣分项
            score -= analysis.NestedLoopCount * 5;        // 嵌套循环
            score -= analysis.PotentialInfiniteLoops * 20; // 无限循环
            score -= analysis.PotentialReflows * 3;       // 重绘操作
            score -= analysis.PotentialMemoryLeaks * 10;  // 内存泄漏
            score -= analysis.ON2Operations * 8;          // O(n²)操作
            score -= analysis.StringConcatenationInLoops * 5; // 循环内字符串连接
            score -= analysis.RegexInLoops * 6;           // 循环内正则表达式

            // 限制在0-100范围内
            return Math.Max(0, Math.Min(100, score));
        }

        private PerformanceLevel DeterminePerformanceLevel(double score)
        {
            if (score >= 80) return PerformanceLevel.Excellent;
            if (score >= 60) return PerformanceLevel.Good;
            if (score >= 40) return PerformanceLevel.Fair;
            return PerformanceLevel.Poor;
        }

        private List<OptimizationSuggestion> GenerateOptimizationSuggestions(PerformanceAnalysis analysis)
        {
            var suggestions = new List<OptimizationSuggestion>();

            if (analysis.NestedLoopCount > 0)
            {
                suggestions.Add(new OptimizationSuggestion
                {
                    Type = SuggestionType.Warning,
                    Title = "嵌套循环检测",
                    Description = $"发现 {analysis.NestedLoopCount} 个嵌套循环，可能影响性能",
                    Recommendation = "考虑使用更高效的算法或数据结构优化嵌套循环"
                });
            }

            if (analysis.PotentialInfiniteLoops > 0)
            {
                suggestions.Add(new OptimizationSuggestion
                {
                    Type = SuggestionType.Critical,
                    Title = "潜在无限循环",
                    Description = $"发现 {analysis.PotentialInfiniteLoops} 个可能无限循环的模式",
                    Recommendation = "确保循环有正确的终止条件"
                });
            }

            if (analysis.PotentialReflows > 10)
            {
                suggestions.Add(new OptimizationSuggestion
                {
                    Type = SuggestionType.Warning,
                    Title = "频繁的DOM重排",
                    Description = $"发现 {analysis.PotentialReflows} 个可能导致DOM重排的操作",
                    Recommendation = "批量DOM操作，减少重排次数"
                });
            }

            if (analysis.StringConcatenationInLoops > 0)
            {
                suggestions.Add(new OptimizationSuggestion
                {
                    Type = SuggestionType.Info,
                    Title = "循环内字符串连接",
                    Description = $"在循环内进行字符串连接可能影响性能",
                    Recommendation = "考虑使用数组的join方法替代字符串连接"
                });
            }

            if (analysis.ON2Operations > 0)
            {
                suggestions.Add(new OptimizationSuggestion
                {
                    Type = SuggestionType.Warning,
                    Title = "高时间复杂度操作",
                    Description = $"发现 {analysis.ON2Operations} 个O(n²)时间复杂度操作",
                    Recommendation = "考虑优化算法复杂度，使用更高效的数据结构"
                });
            }

            if (analysis.PotentialMemoryLeaks > 0)
            {
                suggestions.Add(new OptimizationSuggestion
                {
                    Type = SuggestionType.Critical,
                    Title = "潜在内存泄漏",
                    Description = $"发现 {analysis.PotentialMemoryLeaks} 个可能的内存泄漏模式",
                    Recommendation = "确保定时器和事件监听器在不需要时正确清理"
                });
            }

            // 如果没有发现问题，添加积极的反馈
            if (!suggestions.Any())
            {
                suggestions.Add(new OptimizationSuggestion
                {
                    Type = SuggestionType.Positive,
                    Title = "代码性能良好",
                    Description = "未发现明显的性能问题",
                    Recommendation = "继续保持良好的编码实践"
                });
            }

            return suggestions;
        }

        private string AnnotatePerformance(string code, PerformanceAnalysis analysis)
        {
            var annotation = new StringBuilder();
            annotation.AppendLine("/*");
            annotation.AppendLine(" * ⚡ 性能分析报告");
            annotation.AppendLine(" *");
            annotation.AppendLine($" * 性能分数: {analysis.PerformanceScore:F1}/100");
            annotation.AppendLine($" * 性能等级: {analysis.PerformanceLevel}");
            annotation.AppendLine(" *");

            annotation.AppendLine(" * 📊 性能指标:");
            annotation.AppendLine($" *   循环数量: {analysis.LoopCount}");
            annotation.AppendLine($" *   嵌套循环: {analysis.NestedLoopCount}");
            annotation.AppendLine($" *   递归函数: {analysis.RecursiveFunctions}");
            annotation.AppendLine($" *   DOM操作: {analysis.DomOperations}");
            annotation.AppendLine($" *   潜在重排: {analysis.PotentialReflows}");
            annotation.AppendLine($" *   内存泄漏风险: {analysis.PotentialMemoryLeaks}");
            annotation.AppendLine($" *   O(n²)操作: {analysis.ON2Operations}");
            annotation.AppendLine(" *");

            if (analysis.OptimizationSuggestions.Any())
            {
                annotation.AppendLine(" * 💡 优化建议:");
                foreach (var suggestion in analysis.OptimizationSuggestions)
                {
                    var icon = suggestion.Type switch
                    {
                        SuggestionType.Critical => "🔴",
                        SuggestionType.Warning => "🟡",
                        SuggestionType.Info => "🔵",
                        SuggestionType.Positive => "🟢",
                        _ => "⚪"
                    };

                    annotation.AppendLine($" *   {icon} {suggestion.Title}");
                    annotation.AppendLine($" *     描述: {suggestion.Description}");
                    annotation.AppendLine($" *     建议: {suggestion.Recommendation}");
                    annotation.AppendLine(" *");
                }
            }

            annotation.AppendLine(" */");
            annotation.AppendLine();

            return annotation.ToString() + code;
        }
    }

    /// <summary>
    /// 性能分析结果
    /// </summary>
    public class PerformanceAnalysis
    {
        // 循环分析
        public int LoopCount { get; set; }
        public int ForLoopCount { get; set; }
        public int WhileLoopCount { get; set; }
        public int ForEachLoopCount { get; set; }
        public int NestedLoopCount { get; set; }
        public int PotentialInfiniteLoops { get; set; }

        // 函数分析
        public int RecursiveFunctions { get; set; }
        public int ClosureCount { get; set; }
        public int EventListeners { get; set; }
        public int TimerCount { get; set; }

        // DOM分析
        public int DomOperations { get; set; }
        public int PotentialReflows { get; set; }

        // 内存分析
        public int GlobalVariables { get; set; }
        public int PotentialMemoryLeaks { get; set; }
        public int LargeObjectCreations { get; set; }

        // 算法分析
        public int ON2Operations { get; set; }
        public int StringConcatenationInLoops { get; set; }
        public int RegexInLoops { get; set; }

        // 总体评估
        public double PerformanceScore { get; set; }
        public PerformanceLevel PerformanceLevel { get; set; }
        public List<OptimizationSuggestion> OptimizationSuggestions { get; set; } = new List<OptimizationSuggestion>();
    }

    /// <summary>
    /// 优化建议
    /// </summary>
    public class OptimizationSuggestion
    {
        public SuggestionType Type { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Recommendation { get; set; } = string.Empty;
    }

    /// <summary>
    /// 建议类型
    /// </summary>
    public enum SuggestionType
    {
        Critical,  // 严重问题
        Warning,   // 警告
        Info,      // 信息
        Positive   // 积极反馈
    }

    /// <summary>
    /// 性能等级
    /// </summary>
    public enum PerformanceLevel
    {
        Excellent, // 优秀
        Good,      // 良好  
        Fair,      // 一般
        Poor       // 较差
    }
}