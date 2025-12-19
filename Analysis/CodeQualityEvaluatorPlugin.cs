using JSDecryptor.Core;
using JSDecryptor.RegexSet;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Analysis
{
    /// <summary>
    /// 代码质量评估插件
    /// 全面评估JavaScript代码的质量，包括可读性、维护性和最佳实践
    /// </summary>
    public partial class CodeQualityEvaluatorPlugin : IJsDecryptorPlugin
    {
        public string Name => "代码质量评估器";
        public string Version => "1.0.0";
        public string Description => "全面评估JavaScript代码质量，包括可读性、维护性和最佳实践";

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
                var qualityResult = EvaluateCodeQuality(content);
                var annotatedContent = AnnotateQuality(content, qualityResult);

                result.ProcessedContent = annotatedContent;
                result.Success = true;
                result.Metadata["QualityScore"] = qualityResult.OverallQuality;
                result.Metadata["QualityLevel"] = qualityResult.QualityLevel;
                result.Metadata["ReadabilityScore"] = qualityResult.ReadabilityScore;
                result.Metadata["MaintainabilityScore"] = qualityResult.MaintainabilityScore;
                result.Metadata["BestPracticesScore"] = qualityResult.BestPracticesScore;
                result.Metadata["QualityIssues"] = qualityResult.Issues.Count;
                result.Metadata["DetailedAnalysis"] = qualityResult;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"代码质量评估失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        private static CodeQualityResult EvaluateCodeQuality(string code)
        {
            var result = new CodeQualityResult();

            // 评估可读性
            EvaluateReadability(code, result);

            // 评估可维护性
            EvaluateMaintainability(code, result);

            // 评估最佳实践
            EvaluateBestPractices(code, result);

            // 评估代码结构
            EvaluateCodeStructure(code, result);

            // 计算总体质量分数
            CalculateOverallQuality(result);

            return result;
        }

        private static void EvaluateReadability(string code, CodeQualityResult result)
        {
            var readabilityScore = 100.0;

            // 1. 注释比例
            //var commentPattern = @"\/\/[^\n]*|\/\*[\s\S]*?\*\/";
            var comments = RegexConfig.CommentLineRegex().Matches(code);
            var commentRatio = (double)comments.Sum(c => c.Length) / code.Length;

            if (commentRatio < 0.05)
            {
                readabilityScore -= 10;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.Readability,
                    Description = "代码注释不足，建议添加更多注释",
                    Severity = IssueSeverity.Warning
                });
            }

            // 2. 标识符命名质量
            //var poorNamingPattern = @"\b(var|let|const)\s+([a-z]|[0-9]|_)\b";
            var poorNames = RegexConfig.PoorNamingPatternRegex().Matches(code).Count;
            if (poorNames > 0)
            {
                readabilityScore -= poorNames * 2;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.Naming,
                    Description = $"发现 {poorNames} 个命名不佳的变量",
                    Severity = IssueSeverity.Info
                });
            }

            // 3. 代码复杂度（基于McCabe复杂度）
            var complexity = CalculateCyclomaticComplexity(code);
            if (complexity > 20)
            {
                readabilityScore -= 15;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.Complexity,
                    Description = $"代码复杂度较高 (Cyclomatic: {complexity})",
                    Severity = IssueSeverity.Warning
                });
            }

            // 4. 行长度检查
            var lines = code.Split('\n');
            var longLines = lines.Count(line => line.Length > 120);
            if (longLines > 0)
            {
                readabilityScore -= longLines;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.Formatting,
                    Description = $"发现 {longLines} 行代码超过120字符",
                    Severity = IssueSeverity.Info
                });
            }

            result.ReadabilityScore = Math.Max(0, readabilityScore);
        }

        private static void EvaluateMaintainability(string code, CodeQualityResult result)
        {
            var maintainabilityScore = 100.0;

            // 1. 函数长度
            //var functionPattern = @"function\s+(\w+)\s*\([^)]*\)\s*\{([^}]+)\}";
            var functions = RegexConfig.FunctionPatternRegex().Matches(code);

            foreach (Match function in functions)
            {
                var functionBody = function.Groups[2].Value;
                var functionLines = functionBody.Split('\n').Length;

                if (functionLines > 50)
                {
                    maintainabilityScore -= 5;
                    result.Issues.Add(new QualityIssue
                    {
                        Category = QualityCategory.Maintainability,
                        Description = $"函数 '{function.Groups[1].Value}' 过长 ({functionLines} 行)",
                        Severity = IssueSeverity.Warning
                    });
                }
            }

            // 2. 重复代码检测
            //var duplicatePattern = @"(\b\w+\s*=\s*[^;]+;)[\s\S]{1,100}\1";
            var duplicates = RegexConfig.DuplicatePatternRegex().Matches(code).Count;
            if (duplicates > 0)
            {
                maintainabilityScore -= duplicates * 3;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.Duplication,
                    Description = $"发现 {duplicates} 处可能的代码重复",
                    Severity = IssueSeverity.Warning
                });
            }

            // 3. 魔法数字检测
            //var magicNumberPattern = @"\b(?!0\.5|1|2|100|1000\b)\d+(\.\d+)?\b";
            var magicNumbers = RegexConfig.MagicNumberRegex().Matches(code).Count;
            if (magicNumbers > 5)
            {
                maintainabilityScore -= 10;
                result.Issues.Add(new()
                {
                    Category = QualityCategory.Maintainability,
                    Description = $"发现 {magicNumbers} 个魔法数字，建议使用常量代替",
                    Severity = IssueSeverity.Info
                });
            }

            result.MaintainabilityScore = Math.Max(0, maintainabilityScore);
        }

        private static void EvaluateBestPractices(string code, CodeQualityResult result)
        {
            var bestPracticesScore = 100.0;

            // 1. 使用严格模式
            if (!code.Contains("use strict"))
            {
                bestPracticesScore -= 5;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.BestPractices,
                    Description = "未使用严格模式('use strict')",
                    Severity = IssueSeverity.Info
                });
            }

            // 2. 变量声明检查
            //var globalVarPattern = @"\bvar\s+(\w+)\s*=[^;]+;(?![^{]*\})";
            var globalVars = RegexConfig.GlobalVarPatternRegex().Matches(code).Count;
            if (globalVars > 0)
            {
                bestPracticesScore -= globalVars * 2;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.Scope,
                    Description = $"发现 {globalVars} 个可能的全局变量",
                    Severity = IssueSeverity.Warning
                });
            }

            // 3. 使用 === 代替 ==
            var looseEqualityPattern = @"[^=]=[^=]";
            var looseEqualities = RegexConfig.LooseEqualityPatternRegex().Matches(code).Count;
            if (looseEqualities > 0)
            {
                bestPracticesScore -= looseEqualities;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.BestPractices,
                    Description = $"建议使用 === 代替 == ({looseEqualities} 处)",
                    Severity = IssueSeverity.Info
                });
            }

            // 4. 错误处理
            //var errorHandlingPattern = @"try\s*\{[^}]+\}\s*catch\s*\([^)]+\)";
            var errorHandlers = RegexConfig.ErrorHandlingPatternRegex().Matches(code).Count;
            var potentialErrorPoints = RegexConfig.PotentialErrorPointsRegex().Matches(code).Count;
            //RegexSet.RegexConfig.PotentialErrorPointsRegex()

            if (potentialErrorPoints > errorHandlers * 2)
            {
                bestPracticesScore -= 10;
                result.Issues.Add(new QualityIssue
                {
                    Category = QualityCategory.ErrorHandling,
                    Description = "错误处理可能不足，建议添加更多try-catch",
                    Severity = IssueSeverity.Warning
                });
            }

            result.BestPracticesScore = Math.Max(0, bestPracticesScore);
        }

        private static void EvaluateCodeStructure(string code, CodeQualityResult result)
        {
            // 1. 函数数量
            var functionCount = RegexConfig.FuntionRegex().Matches(code).Count +
                               RegexConfig.ConstRegex().Matches(code).Count;
            result.FunctionCount = functionCount;

            // 2. 平均函数长度
            var totalLines = code.Split('\n').Length;
            result.AverageFunctionLength = functionCount > 0 ? (double)totalLines / functionCount : 0;

            // 3. 嵌套深度
            result.MaxNestingDepth = CalculateMaxNestingDepth(code);

            // 4. 代码行统计
            var nonEmptyLines = code.Split('\n').Count(line => !string.IsNullOrWhiteSpace(line));
            result.NonEmptyLineCount = nonEmptyLines;
            result.CommentLineCount = RegexConfig.CommentLineRegex().Matches(code).Count;
        }

        private static int CalculateCyclomaticComplexity(string code)
        {
            var complexity = 1; // 基础复杂度

            // 决策点增加复杂度
            complexity += RegexConfig.IfRegex().Matches(code).Count;
            complexity += RegexConfig.ForRegex().Matches(code).Count;
            complexity += RegexConfig.WhileRegex().Matches(code).Count;
            complexity += RegexConfig.CaseRegex().Matches(code).Count;
            complexity += RegexConfig.CatchRegex().Matches(code).Count;
            complexity += RegexConfig.ANDORRegex().Matches(code).Count / 2;

            return complexity;
        }

        private static int CalculateMaxNestingDepth(string code)
        {
            int depth = 0;
            int maxDepth = 0;
            bool inString = false;
            char stringChar = '\0';
            bool escapeNext = false;

            foreach (char c in code)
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
                        depth++;
                        maxDepth = Math.Max(maxDepth, depth);
                    }
                    else if (c == '}' || c == ']' || c == ')')
                    {
                        depth = Math.Max(0, depth - 1);
                    }
                }
            }

            return maxDepth;
        }

        private static void CalculateOverallQuality(CodeQualityResult result)
        {
            // 加权平均计算总体质量
            result.OverallQuality = (
                result.ReadabilityScore * 0.4 +
                result.MaintainabilityScore * 0.3 +
                result.BestPracticesScore * 0.3
            );

            result.QualityLevel = result.OverallQuality switch
            {
                >= 90 => QualityLevel.Excellent,
                >= 75 => QualityLevel.Good,
                >= 60 => QualityLevel.Fair,
                _ => QualityLevel.Poor
            };

            // 根据问题数量调整质量等级
            //var warningCount = result.Issues.Count(i => i.Severity == IssueSeverity.Warning);
            //var criticalCount = result.Issues.Count(i => i.Severity == IssueSeverity.Critical);

            //if (criticalCount > 0)
            //    result.QualityLevel = QualityLevel.Poor;
            //else if (warningCount > 5)
            //    result.QualityLevel = Math.Min(result.QualityLevel, QualityLevel.Fair);
            AdjustQualityLevelByIssues(result);
        }
        /// <summary>
        /// 根据问题数量调整质量等级
        /// </summary>
        private static void AdjustQualityLevelByIssues(CodeQualityResult result)
        {
            var warningCount = result.Issues.Count(i => i.Severity == IssueSeverity.Warning);
            var criticalCount = result.Issues.Count(i => i.Severity == IssueSeverity.Critical);

            // 严重问题直接设为 Poor
            if (criticalCount > 0)
            {
                result.QualityLevel = QualityLevel.Poor;
                return;
            }

            // 警告数量过多时降低质量等级
            if (warningCount > 5)
            {
                // 根据当前等级和警告数量确定降级程度
                result.QualityLevel = DowngradeQualityLevel(result.QualityLevel, warningCount);
            }
        }
        /// <summary>
        /// 根据警告数量降低质量等级
        /// </summary>
        private static QualityLevel DowngradeQualityLevel(QualityLevel currentLevel, int warningCount)
        {
            return currentLevel switch
            {
                QualityLevel.Excellent when warningCount > 10 => QualityLevel.Fair,
                QualityLevel.Excellent when warningCount > 5 => QualityLevel.Good,
                QualityLevel.Good when warningCount > 8 => QualityLevel.Fair,
                QualityLevel.Good when warningCount > 5 => QualityLevel.Good, // 保持当前等级
                QualityLevel.Fair when warningCount > 5 => QualityLevel.Fair, // 保持当前等级
                QualityLevel.Poor => QualityLevel.Poor, // 已经是最差等级
                _ => currentLevel
            };
        }
        private static string AnnotateQuality(string code, CodeQualityResult result)
        {
            var annotation = new StringBuilder();
            annotation.AppendLine("/*");
            annotation.AppendLine(" * 🏆 代码质量评估报告");
            annotation.AppendLine(" *");
            annotation.AppendLine($" * 总体质量: {result.OverallQuality:F1}/100");
            annotation.AppendLine($" * 质量等级: {result.QualityLevel}");
            annotation.AppendLine(" *");

            annotation.AppendLine(" * 📊 质量指标:");
            annotation.AppendLine($" *   可读性: {result.ReadabilityScore:F1}/100");
            annotation.AppendLine($" *   可维护性: {result.MaintainabilityScore:F1}/100");
            annotation.AppendLine($" *   最佳实践: {result.BestPracticesScore:F1}/100");
            annotation.AppendLine(" *");

            annotation.AppendLine(" * 📋 代码统计:");
            annotation.AppendLine($" *   函数数量: {result.FunctionCount}");
            annotation.AppendLine($" *   平均函数长度: {result.AverageFunctionLength:F1} 行");
            annotation.AppendLine($" *   最大嵌套深度: {result.MaxNestingDepth}");
            annotation.AppendLine($" *   非空行数: {result.NonEmptyLineCount}");
            annotation.AppendLine($" *   注释行数: {result.CommentLineCount}");
            annotation.AppendLine(" *");

            if (result.Issues.Count != 0)
            {
                annotation.AppendLine(" * ⚠️ 质量问题:");
                var groupedIssues = result.Issues.GroupBy(i => i.Category);

                foreach (var group in groupedIssues)
                {
                    annotation.AppendLine($" *   {group.Key}:");
                    foreach (var issue in group.Take(3)) // 每个类别显示前3个问题
                    {
                        var icon = issue.Severity switch
                        {
                            IssueSeverity.Critical => "🔴",
                            IssueSeverity.Warning => "🟡",
                            IssueSeverity.Info => "🔵",
                            _ => "⚪"
                        };

                        annotation.AppendLine($" *     {icon} {issue.Description}");
                    }
                }
                annotation.AppendLine(" *");
            }

            annotation.AppendLine(" * 💡 改进建议:");
            var suggestions = GenerateQualitySuggestions(result);
            foreach (var suggestion in suggestions)
            {
                annotation.AppendLine($" *   • {suggestion}");
            }

            annotation.AppendLine(" */");
            annotation.AppendLine();

            return annotation.ToString() + code;
        }

        private static List<string> GenerateQualitySuggestions(CodeQualityResult result)
        {
            var suggestions = new List<string>();

            if (result.ReadabilityScore < 70)
            {
                suggestions.Add("提高代码可读性：添加注释、改善变量命名、减少复杂度");
            }

            if (result.MaintainabilityScore < 70)
            {
                suggestions.Add("提高可维护性：拆分长函数、消除重复代码、使用常量代替魔法数字");
            }

            if (result.BestPracticesScore < 70)
            {
                suggestions.Add("遵循最佳实践：使用严格模式、避免全局变量、使用===比较");
            }

            if (result.MaxNestingDepth > 5)
            {
                suggestions.Add("减少嵌套深度：重构深层嵌套的代码");
            }

            if (result.AverageFunctionLength > 30)
            {
                suggestions.Add("函数过长：考虑将大函数拆分为多个小函数");
            }

            if (suggestions.Count == 0)
            {
                suggestions.Add("代码质量良好，继续保持!");
            }

            return suggestions;
        }

        
    }

    /// <summary>
    /// 代码质量评估结果
    /// </summary>
    public class CodeQualityResult
    {
        // 质量分数
        public double OverallQuality { get; set; }
        public double ReadabilityScore { get; set; }
        public double MaintainabilityScore { get; set; }
        public double BestPracticesScore { get; set; }
        public QualityLevel QualityLevel { get; set; }

        // 代码统计
        public int FunctionCount { get; set; }
        public double AverageFunctionLength { get; set; }
        public int MaxNestingDepth { get; set; }
        public int NonEmptyLineCount { get; set; }
        public int CommentLineCount { get; set; }

        // 质量问题
        public List<QualityIssue> Issues { get; set; } = [];
    }

    /// <summary>
    /// 质量问题
    /// </summary>
    public class QualityIssue
    {
        public QualityCategory Category { get; set; }
        public string Description { get; set; } = string.Empty;
        public IssueSeverity Severity { get; set; }
    }

    /// <summary>
    /// 质量类别
    /// </summary>
    public enum QualityCategory
    {
        Readability,     // 可读性
        Maintainability, // 可维护性
        BestPractices,   // 最佳实践
        Naming,          // 命名
        Complexity,      // 复杂度
        Formatting,      // 格式化
        Duplication,     // 重复代码
        Scope,           // 作用域
        ErrorHandling    // 错误处理
    }

    /// <summary>
    /// 质量等级
    /// </summary>
    public enum QualityLevel
    {
        Excellent, // 优秀
        Good,      // 良好
        Fair,      // 一般
        Poor       // 较差
    }
}