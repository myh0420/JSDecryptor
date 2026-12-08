using JSDecryptor.Core;
using JSDecryptor.Deobfuscation;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Decompression
{
    /// <summary>
    /// 压缩代码还原插件
    /// 检测和还原被压缩的JavaScript代码，提高可读性
    /// </summary>
    public partial class CompressionRestorePlugin : IJsDecryptorPlugin
    {
        public string Name => "压缩代码还原器";
        public string Version => "1.0.0";
        public string Description => "检测和还原被压缩的JavaScript代码，格式化变量名和代码结构";

        public bool CanHandle(string content)
        {
            if (string.IsNullOrEmpty(content))
                return false;

            return IsCompressedCode(content);
        }

        public PluginResult Process(string content, PluginContext context)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = new PluginResult();

            try
            {
                var analysis = AnalyzeCompression(content);
                var restoredCode = RestoreCompressedCode(content, analysis);

                result.ProcessedContent = restoredCode;
                result.Success = true;
                result.Metadata["CompressionType"] = analysis.CompressionType;
                result.Metadata["OriginalSize"] = content.Length;
                result.Metadata["RestoredSize"] = restoredCode.Length;
                result.Metadata["RestorationRate"] = (double)restoredCode.Length / content.Length;
                result.Metadata["VariableRenames"] = analysis.VariableRenames.Count;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"压缩代码还原失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        private static bool IsCompressedCode(string code)
        {
            if (string.IsNullOrEmpty(code))
                return false;

            // 检查压缩代码的特征
            var compressionIndicators = new[]
            {
                // 单字符变量名
                @"\bvar\s+[a-zA-Z]\s*=",
                @"\blet\s+[a-zA-Z]\s*=",
                @"\bconst\s+[a-zA-Z]\s*=",
                
                // 没有空格的代码
                @"function\([^)]*\)\{[^\}]*[^\s]\}[,;]",
                
                // 连续的分号
                @";;",
                
                // 压缩的字符串连接
                @"['""][^'""]+['""]\s*\+\s*['""][^'""]+['""]",
                
                // 简化的控制结构
                @"if\([^)]+\)[^{]",
                @"for\([^)]+\)[^{]",
                @"while\([^)]+\)[^{]"
            };

            var score = 0;
            foreach (var pattern in compressionIndicators)
            {
                if (Regex.IsMatch(code, pattern))
                    score++;
            }

            // 检查代码密度（非空白字符比例）
            var nonWhitespaceRatio = (double)code.Where(c => !char.IsWhiteSpace(c)).Count() / code.Length;
            if (nonWhitespaceRatio > 0.9)
                score++;

            return score >= 3;
        }

        private static CompressionAnalysis AnalyzeCompression(string code)
        {
            var analysis = new CompressionAnalysis();

            // 分析变量名模式
            AnalyzeVariableNames(code, analysis);

            // 分析代码结构
            AnalyzeCodeStructure(code, analysis);

            // 分析字符串使用
            AnalyzeStringUsage(code, analysis);

            // 确定压缩类型
            analysis.CompressionType = DetermineCompressionType(analysis);

            return analysis;
        }

        private static void AnalyzeVariableNames(string code, CompressionAnalysis analysis)
        {
            // 查找单字符变量名
            var singleCharVarPattern = @"\b(var|let|const)\s+([a-zA-Z])\s*=";
            var matches = Regex.Matches(code, singleCharVarPattern);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 2)
                {
                    var varName = match.Groups[2].Value;
                    analysis.SingleCharVariables.Add(varName);
                }
            }

            // 查找短变量名（1-2个字符）
            var shortVarPattern = @"\b(var|let|const)\s+([a-zA-Z_][a-zA-Z0-9_]{0,2})\s*=";
            var shortMatches = Regex.Matches(code, shortVarPattern);

            foreach (Match match in shortMatches)
            {
                if (match.Groups.Count > 2)
                {
                    var varName = match.Groups[2].Value;
                    if (varName.Length <= 2 && !analysis.ShortVariables.Contains(varName))
                    {
                        analysis.ShortVariables.Add(varName);
                    }
                }
            }
        }

        private static void AnalyzeCodeStructure(string code, CompressionAnalysis analysis)
        {
            // 分析代码密度
            analysis.WhitespaceRatio = (double)code.Count(char.IsWhiteSpace) / code.Length;

            // 分析换行符数量
            analysis.LineCount = code.Count(c => c == '\n') + 1;
            analysis.AverageLineLength = (double)code.Length / analysis.LineCount;

            // 分析括号使用
            analysis.BracketDensity = (double)code.Count(c => c == '{' || c == '}') / code.Length;
        }

        private static void AnalyzeStringUsage(string code, CompressionAnalysis analysis)
        {
            // 分析字符串连接模式
            var concatPattern = @"['""][^'""]*['""]\s*\+\s*['""][^'""]*['""]";
            analysis.StringConcatenations = Regex.Matches(code, concatPattern).Count;

            // 分析转义序列
            var escapePattern = @"\\[xu][0-9a-fA-F]+";
            analysis.EscapeSequences = Regex.Matches(code, escapePattern).Count;
        }

        private static string DetermineCompressionType(CompressionAnalysis analysis)
        {
            if (analysis.SingleCharVariables.Count > 5)
                return "Minified";

            if (analysis.WhitespaceRatio < 0.1)
                return "WhitespaceRemoved";

            if (analysis.StringConcatenations > 3)
                return "StringOptimized";

            return "LightlyCompressed";
        }

        private static string RestoreCompressedCode(string code, CompressionAnalysis analysis)
        {
            var result = code;

            // 1. 还原变量名
            result = RestoreVariableNames(result, analysis);

            // 2. 添加适当的空格（只处理多字符操作符，跳过字符串与注释）
            result = NormalizeSpacing(result);

            // 3. 格式化控制结构
            result = FormatControlStructures(result);

            // 4. 处理字符串连接
            result = RestoreStringConcatenations(result);

            // 5. 还原报告只放在 Metadata，不再往代码头插注释：
            // 注释会污染输出，插在 #! 或 "use strict" 前还会改变语义。
            return result;
        }

        private static string RestoreVariableNames(string code, CompressionAnalysis analysis)
        {
            var result = code;
            var renameMap = new Dictionary<string, string>();
            var usedNames = new HashSet<string>();

            // 为单字符变量生成有意义的名称
            foreach (var varName in analysis.SingleCharVariables)
            {
                var meaningfulName = GenerateMeaningfulName(varName, usedNames);
                renameMap[varName] = meaningfulName;
                usedNames.Add(meaningfulName);
            }

            // 应用变量重命名（跳过字符串、属性访问和对象键）
            foreach (var rename in renameMap)
            {
                var pattern = new Regex($@"(?<![\w$.]){Regex.Escape(rename.Key)}(?![\w$])(?!\s*:)");
                result = JsCodeScanner.ReplaceOutsideLiterals(result, pattern, _ => rename.Value);
                analysis.VariableRenames[rename.Key] = rename.Value;
            }

            return result;
        }

        private static string GenerateMeaningfulName(string shortName, HashSet<string> usedNames)
        {
            var baseNames = new Dictionary<char, string[]>
            {
                ['a'] = ["array", "amount", "active"],
                ['b'] = ["buffer", "base", "boolean"],
                ['c'] = ["count", "callback", "config"],
                ['d'] = ["data", "document", "date"],
                ['e'] = ["element", "error", "event"],
                ['f'] = ["function", "file", "flag"],
                ['g'] = ["global", "group", "generator"],
                ['i'] = ["index", "item", "iterator"],
                ['j'] = ["json", "joint", "jquery"],
                ['k'] = ["key", "kind", "known"],
                ['l'] = ["length", "list", "local"],
                ['m'] = ["module", "method", "map"],
                ['n'] = ["number", "name", "node"],
                ['o'] = ["object", "options", "output"],
                ['p'] = ["parameter", "property", "promise"],
                ['r'] = ["result", "response", "request"],
                ['s'] = ["string", "source", "settings"],
                ['t'] = ["temp", "time", "type"],
                ['u'] = ["user", "util", "unique"],
                ['v'] = ["value", "variable", "view"],
                ['x'] = ["xAxis", "xml", "extra"],
                ['y'] = ["yAxis", "year", "yield"],
                ['z'] = ["zero", "zone", "zip"]
            };

            if (baseNames.TryGetValue(shortName[0], out var candidates))
            {
                foreach (var candidate in candidates)
                {
                    if (!usedNames.Contains(candidate))
                        return candidate;
                }
            }

            // 如果所有候选名都被使用，添加数字后缀
            var baseName = shortName + "Value";
            var finalName = baseName;
            var counter = 1;

            while (usedNames.Contains(finalName))
            {
                finalName = baseName + counter++;
            }

            return finalName;
        }

        private static string NormalizeSpacing(string code)
        {
            var result = code;

            // 只处理多字符操作符，并从长到短匹配。
            // 旧实现先替换 "=" 再替换 "=="，会把 a==b 改成 a = =b；
            // 也不处理单个 "+" "-" "*" "/"，避免破坏 ++、--、/* */ 与正则字面量。
            var operators = new[]
            {
                "===", "!==", "**=", "??=", "&&=", "||=",
                "==", "!=", "<=", ">=", "&&", "||", "=>", "??", "**",
                "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^="
            };
            foreach (var op in operators)
            {
                // 不用 $@"...\{...}"：逐字插值里的 \{ 会留下一个反斜杠，
                // 让 Regex.Escape("*=") 变成 \\*=，进而把普通的 "=" 也匹配掉。
                var pattern = new Regex("(?<=[^\\s])" + Regex.Escape(op) + "(?=[^\\s])");
                result = JsCodeScanner.ReplaceOutsideLiterals(result, pattern, _ => $" {op} ");
            }

            // 在逗号后添加空格
            result = JsCodeScanner.ReplaceOutsideLiterals(
                result, CommaSpaceRegex(), match => $", {match.Groups[1].Value}");

            return result;
        }

        private static string FormatControlStructures(string code)
        {
            var result = code;

            // 格式化 if 语句
            result = JsCodeScanner.ReplaceOutsideLiterals(
                result, IfStatementRegex(), match => $"if ({match.Groups[1].Value}) {match.Groups[2].Value}");

            // 格式化 for 循环
            result = JsCodeScanner.ReplaceOutsideLiterals(
                result, ForLoopRegex(), match => $"for ({match.Groups[1].Value}) {match.Groups[2].Value}");

            // 格式化 while 循环
            result = JsCodeScanner.ReplaceOutsideLiterals(
                result, WhileLoopRegex(), match => $"while ({match.Groups[1].Value}) {match.Groups[2].Value}");

            return result;
        }

        [GeneratedRegex(@",(\S)")]
        private static partial Regex CommaSpaceRegex();

        [GeneratedRegex(@"if\(([^)]+)\)([^\{])")]
        private static partial Regex IfStatementRegex();

        [GeneratedRegex(@"for\(([^)]+)\)([^\{])")]
        private static partial Regex ForLoopRegex();

        [GeneratedRegex(@"while\(([^)]+)\)([^\{])")]
        private static partial Regex WhileLoopRegex();

        private static string RestoreStringConcatenations(string code)
        {
            // 字符串拼接合并需要 AST 才能保证引号、转义与模板字符串语义不变。
            // 正则版本会把 'a'+'b' 统一改成 "ab"，内容含引号或转义时会直接破坏代码，
            // 因此这里不再处理，交给上游压缩器或后续 AST 管线。
            return code;
        }

        private static string AddRestorationComment(string code, CompressionAnalysis analysis)
        {
            var comment = new StringBuilder();
            comment.AppendLine("/*");
            comment.AppendLine(" * 🔄 压缩代码还原报告");
            comment.AppendLine(" *");
            comment.AppendLine($" * 压缩类型: {analysis.CompressionType}");
            comment.AppendLine($" * 变量重命名: {analysis.VariableRenames.Count} 个");
            comment.AppendLine($" * 原始大小: {analysis.OriginalSize} 字符");
            comment.AppendLine($" * 还原后大小: {code.Length} 字符");
            comment.AppendLine(" *");

            if (analysis.VariableRenames.Count != 0)
            {
                comment.AppendLine(" * 变量重命名映射:");
                foreach (var rename in analysis.VariableRenames)
                {
                    comment.AppendLine($" *   {rename.Key} → {rename.Value}");
                }
                comment.AppendLine(" *");
            }

            comment.AppendLine(" * 注: 此代码已从压缩状态还原，变量名已重新命名以提高可读性");
            comment.AppendLine(" */");
            comment.AppendLine();

            return comment.ToString() + code;
        }
    }

    /// <summary>
    /// 压缩分析结果
    /// </summary>
    public class CompressionAnalysis
    {
        public List<string> SingleCharVariables { get; set; } = [];
        public List<string> ShortVariables { get; set; } = [];
        public Dictionary<string, string> VariableRenames { get; set; } = [];
        public double WhitespaceRatio { get; set; }
        public int LineCount { get; set; }
        public double AverageLineLength { get; set; }
        public double BracketDensity { get; set; }
        public int StringConcatenations { get; set; }
        public int EscapeSequences { get; set; }
        public string CompressionType { get; set; } = "Unknown";
        public int OriginalSize { get; set; }
    }
}