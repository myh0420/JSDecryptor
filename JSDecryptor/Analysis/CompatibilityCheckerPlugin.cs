using JSDecryptor.Core;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Analysis
{
    /// <summary>
    /// 兼容性检查插件
    /// 检查JavaScript代码在不同浏览器和环境中的兼容性
    /// </summary>
    public class CompatibilityCheckerPlugin : IJsDecryptorPlugin
    {
        public string Name => "兼容性检查器";
        public string Version => "1.0.0";
        public string Description => "检查JavaScript代码在不同浏览器和环境中的兼容性问题";

        private readonly List<BrowserFeature> _browserFeatures;

        public CompatibilityCheckerPlugin()
        {
            _browserFeatures = LoadBrowserFeatures();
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
                var compatibilityResult = CheckCompatibility(content);
                var annotatedContent = AnnotateCompatibility(content, compatibilityResult);

                result.ProcessedContent = annotatedContent;
                result.Success = true;
                result.Metadata["CompatibilityScore"] = compatibilityResult.OverallCompatibility;
                result.Metadata["BrowserSupport"] = compatibilityResult.BrowserSupport;
                result.Metadata["ESVersion"] = compatibilityResult.ESVersion;
                result.Metadata["CompatibilityIssues"] = compatibilityResult.Issues.Count;
                result.Metadata["DetailedAnalysis"] = compatibilityResult;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"兼容性检查失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        private CompatibilityResult CheckCompatibility(string code)
        {
            var result = new CompatibilityResult();

            // 检测ES版本特性
            DetectESFeatures(code, result);

            // 检查浏览器特定API
            CheckBrowserAPIs(code, result);

            // 检查已废弃的特性
            CheckDeprecatedFeatures(code, result);

            // 检查实验性特性
            CheckExperimentalFeatures(code, result);

            // 计算总体兼容性
            CalculateOverallCompatibility(result);

            return result;
        }

        private static List<BrowserFeature> LoadBrowserFeatures()
        {
            return [
                // ES6+ 特性
                new BrowserFeature
                {
                    Name = "箭头函数",
                    Pattern = @"\([^)]*\)\s*=>",
                    ESVersion = "ES6",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "45+",
                        ["Firefox"] = "22+",
                        ["Safari"] = "10+",
                        ["Edge"] = "12+",
                        ["IE"] = "不支持"
                    }
                },
                new BrowserFeature
                {
                    Name = "let/const",
                    Pattern = @"\b(let|const)\s+",
                    ESVersion = "ES6",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "49+",
                        ["Firefox"] = "44+",
                        ["Safari"] = "10+",
                        ["Edge"] = "12+",
                        ["IE"] = "不支持"
                    }
                },
                new BrowserFeature
                {
                    Name = "模板字符串",
                    Pattern = @"`[^`]*\$\{[^}]+\}[^`]*`",
                    ESVersion = "ES6",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "41+",
                        ["Firefox"] = "34+",
                        ["Safari"] = "9+",
                        ["Edge"] = "12+",
                        ["IE"] = "不支持"
                    }
                },
                new BrowserFeature
                {
                    Name = "解构赋值",
                    Pattern = @"const\s*\{[^}]+\}\s*=|let\s*\{[^}]+\}\s*=|var\s*\{[^}]+\}\s*=",
                    ESVersion = "ES6",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "49+",
                        ["Firefox"] = "41+",
                        ["Safari"] = "8+",
                        ["Edge"] = "14+",
                        ["IE"] = "不支持"
                    }
                },

                // ES2016+ 特性
                new BrowserFeature
                {
                    Name = "async/await",
                    Pattern = @"async\s+function|\basync\s*\([^)]*\)\s*=>|await\s+",
                    ESVersion = "ES2017",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "55+",
                        ["Firefox"] = "52+",
                        ["Safari"] = "10.1+",
                        ["Edge"] = "15+",
                        ["IE"] = "不支持"
                    }
                },
                new BrowserFeature
                {
                    Name = "指数操作符",
                    Pattern = @"\*\*",
                    ESVersion = "ES2016",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "52+",
                        ["Firefox"] = "52+",
                        ["Safari"] = "10.1+",
                        ["Edge"] = "14+",
                        ["IE"] = "不支持"
                    }
                },

                // ES2020+ 特性
                new BrowserFeature
                {
                    Name = "可选链操作符",
                    Pattern = @"\?\.",
                    ESVersion = "ES2020",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "80+",
                        ["Firefox"] = "74+",
                        ["Safari"] = "13.1+",
                        ["Edge"] = "80+",
                        ["IE"] = "不支持"
                    }
                },
                new BrowserFeature
                {
                    Name = "空值合并操作符",
                    Pattern = @"\?\?",
                    ESVersion = "ES2020",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "80+",
                        ["Firefox"] = "72+",
                        ["Safari"] = "13.1+",
                        ["Edge"] = "80+",
                        ["IE"] = "不支持"
                    }
                },

                // 浏览器特定API
                new BrowserFeature
                {
                    Name = "fetch API",
                    Pattern = @"fetch\s*\(",
                    ESVersion = "Living Standard",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "42+",
                        ["Firefox"] = "39+",
                        ["Safari"] = "10.1+",
                        ["Edge"] = "14+",
                        ["IE"] = "不支持"
                    }
                },
                new BrowserFeature
                {
                    Name = "Promise",
                    Pattern = @"new Promise|Promise\.(all|race|resolve|reject)",
                    ESVersion = "ES6",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "32+",
                        ["Firefox"] = "29+",
                        ["Safari"] = "8+",
                        ["Edge"] = "12+",
                        ["IE"] = "不支持"
                    }
                },
                new BrowserFeature
                {
                    Name = "localStorage",
                    Pattern = @"localStorage",
                    ESVersion = "HTML5",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "4+",
                        ["Firefox"] = "3.5+",
                        ["Safari"] = "4+",
                        ["Edge"] = "12+",
                        ["IE"] = "8+"
                    }
                },

                // 已废弃特性
                new BrowserFeature
                {
                    Name = "document.write",
                    Pattern = @"document\.write",
                    ESVersion = "Deprecated",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "所有版本",
                        ["Firefox"] = "所有版本",
                        ["Safari"] = "所有版本",
                        ["Edge"] = "所有版本",
                        ["IE"] = "所有版本"
                    },
                    IsDeprecated = true,
                    DeprecationNote = "不推荐使用，可能阻塞页面渲染"
                },
                new BrowserFeature
                {
                    Name = "innerHTML性能问题",
                    Pattern = @"\.innerHTML\s*=",
                    ESVersion = "Performance Issue",
                    BrowserSupport = new Dictionary<string, string>
                    {
                        ["Chrome"] = "所有版本",
                        ["Firefox"] = "所有版本",
                        ["Safari"] = "所有版本",
                        ["Edge"] = "所有版本",
                        ["IE"] = "所有版本"
                    },
                    IsPerformanceIssue = true
                }
            ];
        }

        private void DetectESFeatures(string code, CompatibilityResult result)
        {
            var esVersions = new Dictionary<string, int>();

            foreach (var feature in _browserFeatures)
            {
                var matches = Regex.Matches(code, feature.Pattern, RegexOptions.Multiline);
                if (matches.Count > 0)
                {
                    result.DetectedFeatures.Add(new FeatureDetection
                    {
                        Feature = feature,
                        MatchCount = matches.Count
                    });

                    // 统计ES版本使用
                    if (esVersions.ContainsKey(feature.ESVersion))
                    {
                        esVersions[feature.ESVersion] += matches.Count;
                    }
                    else
                    {
                        esVersions[feature.ESVersion] = matches.Count;
                    }

                    // 检查兼容性问题
                    if (feature.IsDeprecated || feature.IsPerformanceIssue)
                    {
                        result.Issues.Add(new CompatibilityIssue
                        {
                            Type = feature.IsDeprecated ? IssueType.Deprecated : IssueType.Performance,
                            Feature = feature.Name,
                            Description = feature.DeprecationNote ?? "可能存在性能问题",
                            Severity = feature.IsDeprecated ? IssueSeverity.Warning : IssueSeverity.Info
                        });
                    }

                    // 检查IE不支持的特性
                    if (feature.BrowserSupport.TryGetValue("IE", out string? value) && value == "不支持")
                    {
                        result.Issues.Add(new CompatibilityIssue
                        {
                            Type = IssueType.BrowserSupport,
                            Feature = feature.Name,
                            Description = $"Internet Explorer 不支持 {feature.Name}",
                            Severity = IssueSeverity.Warning,
                            AffectedBrowsers = [ "IE" ]
                        });
                    }
                }
            }

            // 确定主要ES版本
            result.ESVersion = esVersions.OrderByDescending(kv => kv.Value).FirstOrDefault().Key ?? "ES5";
        }

        private static void CheckBrowserAPIs(string code, CompatibilityResult result)
        {
            // 检查现代浏览器API
            var modernAPIs = new[]
            {
                @"IntersectionObserver",
                @"MutationObserver",
                @"ResizeObserver",
                @"PerformanceObserver",
                @"Web Workers",
                @"Service Worker",
                @"WebGL",
                @"WebRTC"
            };

            foreach (var api in modernAPIs)
            {
                if (Regex.IsMatch(code, api))
                {
                    result.Issues.Add(new CompatibilityIssue
                    {
                        Type = IssueType.BrowserSupport,
                        Feature = api,
                        Description = $"{api} 在旧浏览器中可能不受支持",
                        Severity = IssueSeverity.Info,
                        AffectedBrowsers = [ "IE" ]
                    });
                }
            }
        }

        private static void CheckDeprecatedFeatures(string code, CompatibilityResult result)
        {
            var deprecatedPatterns = new[]
            {
                @"\bwith\s*\(",
                @"\barguments\.callee",
                @"\bescape\s*\(",
                @"\bunescape\s*\("
            };

            foreach (var pattern in deprecatedPatterns)
            {
                if (Regex.IsMatch(code, pattern))
                {
                    result.Issues.Add(new CompatibilityIssue
                    {
                        Type = IssueType.Deprecated,
                        Feature = "已废弃语法",
                        Description = "使用了已废弃的JavaScript语法",
                        Severity = IssueSeverity.Warning
                    });
                }
            }
        }

        private static void CheckExperimentalFeatures(string code, CompatibilityResult result)
        {
            var experimentalPatterns = new[]
            {
                @"#.*private|public", // 私有字段（Stage 3）
                @"\.at\s*\(",         // Array.at (Stage 4)
                @"Object\.hasOwn"     // Object.hasOwn (Stage 4)
            };

            foreach (var pattern in experimentalPatterns)
            {
                if (Regex.IsMatch(code, pattern))
                {
                    result.Issues.Add(new CompatibilityIssue
                    {
                        Type = IssueType.Experimental,
                        Feature = "实验性特性",
                        Description = "使用了实验性JavaScript特性，浏览器支持可能有限",
                        Severity = IssueSeverity.Info
                    });
                }
            }
        }

        private static void CalculateOverallCompatibility(CompatibilityResult result)
        {
            if (result.DetectedFeatures.Count == 0)
            {
                result.OverallCompatibility = 100;
                result.BrowserSupport = "Excellent";
                return;
            }

            var totalIssues = result.Issues.Count(i => i.Severity == IssueSeverity.Warning);
            var maxPossibleIssues = result.DetectedFeatures.Count;

            var compatibilityScore = maxPossibleIssues > 0 ?
                (1 - (double)totalIssues / maxPossibleIssues) * 100 : 100;

            result.OverallCompatibility = compatibilityScore;
            result.BrowserSupport = compatibilityScore switch
            {
                >= 90 => "Excellent",
                >= 75 => "Good",
                >= 60 => "Fair",
                _ => "Poor"
            };
        }

        private static string AnnotateCompatibility(string code, CompatibilityResult result)
        {
            var annotation = new StringBuilder();
            annotation.AppendLine("/*");
            annotation.AppendLine(" * 🌐 浏览器兼容性报告");
            annotation.AppendLine(" *");
            annotation.AppendLine($" * 兼容性分数: {result.OverallCompatibility:F1}/100");
            annotation.AppendLine($" * 浏览器支持: {result.BrowserSupport}");
            annotation.AppendLine($" * ES版本: {result.ESVersion}");
            annotation.AppendLine(" *");

            if (result.DetectedFeatures.Count != 0)
            {
                annotation.AppendLine(" * 📋 检测到的特性:");
                var groupedFeatures = result.DetectedFeatures.GroupBy(f => f.Feature.ESVersion);

                foreach (var group in groupedFeatures)
                {
                    annotation.AppendLine($" *   {group.Key}:");
                    foreach (var feature in group.Take(5))
                    {
                        annotation.AppendLine($" *     - {feature.Feature.Name}: {feature.MatchCount} 次");
                    }
                }
                annotation.AppendLine(" *");
            }

            if (result.Issues.Count != 0)
            {
                annotation.AppendLine(" * ⚠️ 兼容性问题:");
                var groupedIssues = result.Issues.GroupBy(i => i.Type);

                foreach (var group in groupedIssues)
                {
                    annotation.AppendLine($" *   {group.Key}:");
                    foreach (var issue in group)
                    {
                        var icon = issue.Severity switch
                        {
                            IssueSeverity.Critical => "🔴",
                            IssueSeverity.Warning => "🟡",
                            IssueSeverity.Info => "🔵",
                            _ => "⚪"
                        };

                        annotation.AppendLine($" *     {icon} {issue.Feature}: {issue.Description}");
                        if (issue.AffectedBrowsers?.Count > 0)
                        {
                            annotation.AppendLine($" *        受影响浏览器: {string.Join(", ", issue.AffectedBrowsers)}");
                        }
                    }
                }
                annotation.AppendLine(" *");
            }

            annotation.AppendLine(" * 💡 建议:");
            if (result.OverallCompatibility >= 80)
            {
                annotation.AppendLine(" *   代码兼容性良好，支持大多数现代浏览器");
            }
            else if (result.ESVersion == "ES5")
            {
                annotation.AppendLine(" *   使用ES5语法，兼容性优秀");
            }
            else
            {
                annotation.AppendLine(" *   考虑为旧浏览器提供polyfill或降级方案");
            }

            annotation.AppendLine(" */");
            annotation.AppendLine();

            return annotation.ToString() + code;
        }
    }

    /// <summary>
    /// 浏览器特性定义
    /// </summary>
    public class BrowserFeature
    {
        public string Name { get; set; } = string.Empty;
        public string Pattern { get; set; } = string.Empty;
        public string ESVersion { get; set; } = string.Empty;
        public Dictionary<string, string> BrowserSupport { get; set; } = [];
        public bool IsDeprecated { get; set; }
        public bool IsPerformanceIssue { get; set; }
        public string DeprecationNote { get; set; } = string.Empty;
    }

    /// <summary>
    /// 兼容性检查结果
    /// </summary>
    public class CompatibilityResult
    {
        public List<FeatureDetection> DetectedFeatures { get; set; } = [];
        public List<CompatibilityIssue> Issues { get; set; } = [];
        public double OverallCompatibility { get; set; }
        public string BrowserSupport { get; set; } = string.Empty;
        public string ESVersion { get; set; } = string.Empty;
    }

    /// <summary>
    /// 特性检测结果
    /// </summary>
    public class FeatureDetection
    {
        public BrowserFeature Feature { get; set; } = new();
        public int MatchCount { get; set; }
    }

    /// <summary>
    /// 兼容性问题
    /// </summary>
    public class CompatibilityIssue
    {
        public IssueType Type { get; set; }
        public string Feature { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public IssueSeverity Severity { get; set; }
        public List<string> AffectedBrowsers { get; set; } = [];
    }

    /// <summary>
    /// 问题类型
    /// </summary>
    public enum IssueType
    {
        BrowserSupport,  // 浏览器支持问题
        Deprecated,      // 已废弃特性
        Experimental,    // 实验性特性
        Performance      // 性能问题
    }

    /// <summary>
    /// 问题严重程度
    /// </summary>
    public enum IssueSeverity
    {
        Critical, // 严重
        Warning,  // 警告
        Info      // 信息
    }
}