using JSDecryptor.Core;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Analysis
{
    /// <summary>
    /// 依赖分析插件
    /// 分析JavaScript代码中的依赖关系和外部引用
    /// </summary>
    public class DependencyAnalyzerPlugin : IJsDecryptorPlugin
    {
        public string Name => "依赖分析器";
        public string Version => "1.0.0";
        public string Description => "分析代码中的依赖关系和外部引用";

        public bool CanHandle(string content)
        {
            return !string.IsNullOrEmpty(content) &&
                   (content.Contains("require(") ||
                    content.Contains("import ") ||
                    content.Contains("from ") ||
                    content.Contains("XMLHttpRequest") ||
                    content.Contains("fetch("));
        }

        public PluginResult Process(string content, PluginContext context)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = new PluginResult();

            try
            {
                var analysis = AnalyzeDependencies(content);
                var annotatedContent = AnnotateDependencies(content, analysis);

                result.ProcessedContent = annotatedContent;
                result.Success = true;
                result.Metadata["DependencyCount"] = analysis.Dependencies.Count;
                result.Metadata["ExternalAPICount"] = analysis.ExternalAPIs.Count;
                result.Metadata["Analysis"] = analysis;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"依赖分析失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        private static DependencyAnalysis AnalyzeDependencies(string code)
        {
            var analysis = new DependencyAnalysis();

            // 分析CommonJS require
            AnalyzeCommonJSDependencies(code, analysis);

            // 分析ES6 imports
            AnalyzeES6Imports(code, analysis);

            // 分析外部API调用
            AnalyzeExternalAPIs(code, analysis);

            // 分析全局变量使用
            AnalyzeGlobalVariables(code, analysis);

            return analysis;
        }

        private static void AnalyzeCommonJSDependencies(string code, DependencyAnalysis analysis)
        {
            var requirePattern = @"require\s*\(\s*['""]([^'""]+)['""]\s*\)";
            var matches = Regex.Matches(code, requirePattern);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 1)
                {
                    var module = match.Groups[1].Value;
                    analysis.Dependencies.Add(new Dependency
                    {
                        Type = DependencyType.CommonJS,
                        Name = module,
                        Location = GetLineNumber(code, match.Index)
                    });
                }
            }
        }

        private static void AnalyzeES6Imports(string code, DependencyAnalysis analysis)
        {
            var importPatterns = new[]
            {
                @"import\s+.*\s+from\s+['""]([^'""]+)['""]",
                @"import\s+['""]([^'""]+)['""]",
                @"export\s+.*\s+from\s+['""]([^'""]+)['""]"
            };

            foreach (var pattern in importPatterns)
            {
                var matches = Regex.Matches(code, pattern);
                foreach (Match match in matches)
                {
                    if (match.Groups.Count > 1)
                    {
                        var module = match.Groups[1].Value;
                        analysis.Dependencies.Add(new Dependency
                        {
                            Type = DependencyType.ES6,
                            Name = module,
                            Location = GetLineNumber(code, match.Index)
                        });
                    }
                }
            }
        }

        private static void AnalyzeExternalAPIs(string code, DependencyAnalysis analysis)
        {
            var apiPatterns = new Dictionary<string, string[]>
            {
                {
                    "DOM API", [
                        @"document\.(getElementById|querySelector|createElement)",
                        @"window\.(location|localStorage|sessionStorage)",
                        @"XMLHttpRequest",
                        @"fetch\s*\("
                    ]
                },
                {
                    "Console API", [
                        @"console\.(log|warn|error|info)"
                    ]
                },
                {
                    "Timer API", [
                        @"setTimeout\s*\(",
                        @"setInterval\s*\(",
                        @"clearTimeout\s*\(",
                        @"clearInterval\s*\("
                    ]
                },
                {
                    "Storage API", [
                        @"localStorage\.",
                        @"sessionStorage\.",
                        @"IndexedDB",
                        @"WebSQL"
                    ]
                }
            };

            foreach (var apiCategory in apiPatterns)
            {
                foreach (var pattern in apiCategory.Value)
                {
                    var matches = Regex.Matches(code, pattern);
                    foreach (Match match in matches)
                    {
                        analysis.ExternalAPIs.Add(new ExternalAPI
                        {
                            Category = apiCategory.Key,
                            Method = match.Value,
                            Location = GetLineNumber(code, match.Index)
                        });
                    }
                }
            }
        }

        private static void AnalyzeGlobalVariables(string code, DependencyAnalysis analysis)
        {
            // 检测可能的全局变量使用
            var globalPattern = @"(window|global|document)\.(\w+)";
            var matches = Regex.Matches(code, globalPattern);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 2)
                {
                    analysis.GlobalVariables.Add(new GlobalVariable
                    {
                        Object = match.Groups[1].Value,
                        Property = match.Groups[2].Value,
                        Location = GetLineNumber(code, match.Index)
                    });
                }
            }
        }

        private static string AnnotateDependencies(string code, DependencyAnalysis analysis)
        {
            var result = new StringBuilder();
            result.AppendLine("/*");
            result.AppendLine(" * 📊 依赖分析报告");
            result.AppendLine(" *");

            if (analysis.Dependencies.Count != 0)
            {
                result.AppendLine(" * 📦 模块依赖:");
                foreach (var dep in analysis.Dependencies)
                {
                    result.AppendLine($" *   - {dep.Type}: {dep.Name} (第{dep.Location}行)");
                }
                result.AppendLine(" *");
            }

            if (analysis.ExternalAPIs.Count != 0)
            {
                result.AppendLine(" * 🔗 外部API调用:");
                var groupedAPIs = analysis.ExternalAPIs.GroupBy(api => api.Category);
                foreach (var group in groupedAPIs)
                {
                    result.AppendLine($" *   {group.Key}:");
                    foreach (var api in group.Take(5)) // 只显示前5个
                    {
                        result.AppendLine($" *     - {api.Method} (第{api.Location}行)");
                    }
                    if (group.Count() > 5)
                    {
                        result.AppendLine($" *     ... 还有 {group.Count() - 5} 个调用");
                    }
                }
                result.AppendLine(" *");
            }

            result.AppendLine(" */");
            result.AppendLine();
            result.Append(code);

            return result.ToString();
        }

        private static int GetLineNumber(string code, int position)
        {
            if (position < 0 || position >= code.Length)
                return 1;

            var lines = code[..position].Split('\n');
            return lines.Length;
        }
    }

    /// <summary>
    /// 依赖分析结果
    /// </summary>
    public class DependencyAnalysis
    {
        public List<Dependency> Dependencies { get; set; } = [];
        public List<ExternalAPI> ExternalAPIs { get; set; } = [];
        public List<GlobalVariable> GlobalVariables { get; set; } = [];
    }

    /// <summary>
    /// 依赖项
    /// </summary>
    public class Dependency
    {
        public DependencyType Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Location { get; set; }
    }

    /// <summary>
    /// 外部API
    /// </summary>
    public class ExternalAPI
    {
        public string Category { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
        public int Location { get; set; }
    }

    /// <summary>
    /// 全局变量
    /// </summary>
    public class GlobalVariable
    {
        public string Object { get; set; } = string.Empty;
        public string Property { get; set; } = string.Empty;
        public int Location { get; set; }
    }

    /// <summary>
    /// 依赖类型
    /// </summary>
    public enum DependencyType
    {
        CommonJS,
        ES6,
        AMD,
        Global
    }
}