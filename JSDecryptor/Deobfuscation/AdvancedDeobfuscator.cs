using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation
{
    /// <summary>
    /// 高级JavaScript反混淆器
    /// 提供更复杂的反混淆技术，包括数组还原、函数重建等
    /// </summary>
    public partial class AdvancedDeobfuscator
    {
        /// <summary>
        /// 反混淆结果
        /// </summary>
        public class DeobfuscationResult
        {
            public string Code { get; set; } = string.Empty;
            public List<string> AppliedTechniques { get; set; } = [];
            public List<string> Warnings { get; set; } = [];
            public bool Success { get; set; }
            public string ErrorMessage { get; set; } = string.Empty;
            public TimeSpan ProcessingTime { get; set; }
        }

        private readonly JsDeobfuscator _basicDeobfuscator;

        public AdvancedDeobfuscator()
        {
            _basicDeobfuscator = new JsDeobfuscator();
        }

        // 正则表达式定义
        [GeneratedRegex(@"var\s+(\w+)\s*=\s*\[(.*?)\];", RegexOptions.Singleline)]
        private static partial Regex ArrayDefinitionRegex();

        [GeneratedRegex(@"function\s+(\w+)\s*\((.*?)\)\s*\{([^\}]*)\}", RegexOptions.Singleline)]
        private static partial Regex FunctionDefinitionRegex();

        [GeneratedRegex(@"\b(\w+)\[(\d+)\]")]
        private static partial Regex ArrayAccessRegex();

        [GeneratedRegex(@"\b(\w+)\s*\((.*?)\)")]
        private static partial Regex FunctionCallRegex();

        [GeneratedRegex(@"var\s+(\w+)\s*=\s*(.+?);")]
        private static partial Regex VariableAssignmentRegex();

        [GeneratedRegex(@"^(\d+|""[^""]*""|'[^']*'|true|false|null)$")]
        private static partial Regex SimpleConstantRegex();

        [GeneratedRegex(@"true\s*\?\s*([^:]+)\s*:\s*([^;]+)")]
        private static partial Regex TrueTernaryRegex();

        [GeneratedRegex(@"false\s*\?\s*([^:]+)\s*:\s*([^;]+)")]
        private static partial Regex FalseTernaryRegex();

        [GeneratedRegex(@"'[^']*'")]
        private static partial Regex SingleQuoteStringRegex();

        [GeneratedRegex(@"""[^""]*""")]
        private static partial Regex DoubleQuoteStringRegex();

        [GeneratedRegex(@"\b(function|var|let|const|if|else|for|while|do|return|break|continue|try|catch|finally|throw|new|typeof|instanceof|delete|void|null|undefined|true|false|this|arguments)\b")]
        private static partial Regex JavaScriptKeywordRegex();

        [GeneratedRegex(@"\b[a-zA-Z_$][a-zA-Z0-9_$]*\b")]
        private static partial Regex IdentifierRegex();

        [GeneratedRegex(@"\b\w{1,2}\b")]
        private static partial Regex ShortIdentifierRegex();

        /// <summary>
        /// 执行高级反混淆
        /// </summary>
        /// <param name="cancellationToken">取消令牌，在各阶段之间检查，避免取消后继续跑完整条流水线</param>
        public DeobfuscationResult Deobfuscate(
            string code, DeobfuscationConfig? options = null, CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new DeobfuscationResult
            {
                AppliedTechniques = [],
                Success = true
            };

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                options ??= new DeobfuscationConfig();

                string processedCode = code;

                // 分析代码特征
                var codeFeatures = AnalyzeCode(processedCode);

                // Dean Edwards packer 是独立外壳，先解包再重新识别特征。
                if (options.EnableBasicDeobfuscation && PackerDecoder.TryUnpack(processedCode, out var unpacked))
                {
                    processedCode = unpacked;
                    codeFeatures = AnalyzeCode(processedCode);
                    result.AppliedTechniques.Add("Packer 解包");
                }

                cancellationToken.ThrowIfCancellationRequested();

                // 根据代码特征选择反混淆策略
                if (codeFeatures.HasArrayEncryption && options.EnableArrayDecryption)
                {
                    processedCode = ApplyGuardedStage(
                        processedCode, DecryptArrays, "数组解密", result);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (codeFeatures.HasFunctionWrapping && options.EnableFunctionUnwrapping)
                {
                    processedCode = ApplyGuardedStage(
                        processedCode, UnwrapFunctions, "函数解包", result);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (options.EnableExpressionSimplification)
                {
                    processedCode = ApplyGuardedStage(
                        processedCode, SimplifyExpressions, "表达式简化", result);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (options.EnableStringExtraction)
                {
                    // 仅做统计，不修改代码，因此不计入已应用技术。
                    ExtractStrings(processedCode);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (options.EnableConstantPropagation)
                {
                    processedCode = ApplyGuardedStage(
                        processedCode, ConstantPropagation, "常量传播", result);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (options.EnableDeadCodeRemoval)
                {
                    // 正则级“未使用变量”删除同样可能误伤字符串或初始化副作用，
                    // 因此和前面几个正则阶段共用字符串字面量护栏。
                    processedCode = ApplyGuardedStage(
                        processedCode, RemoveDeadCode, "死代码移除", result);
                    // 正则级删除之后再跑一次 AST 级保守删除：只折叠常量分支、
                    // 删除 return/throw 之后纯表达式的不可达尾部，解析失败自动回滚。
                    processedCode = AstDeadCodeRemover.Remove(processedCode);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (options.EnableNameRestoration)
                {
                    var beforeNameRestoration = processedCode;
                    // 先做 AST 级改名，让能推断语义的短名（a → element / text / items）
                    // 优先拿到有意义的名字；正则改名只兜底它处理不了的其余短名。
                    processedCode = AstVariableRenamer.Rename(processedCode);
                    processedCode = RestoreMeaningfulNames(processedCode, codeFeatures);

                    if (!string.Equals(processedCode, beforeNameRestoration, StringComparison.Ordinal))
                        result.AppliedTechniques.Add("变量名还原");
                }

                cancellationToken.ThrowIfCancellationRequested();

                // 应用基本反混淆器
                if (options.EnableBasicDeobfuscation)
                {
                    processedCode = _basicDeobfuscator.Deobfuscate(processedCode, cancellationToken);
                    result.AppliedTechniques.Add("基本反混淆");
                }

                cancellationToken.ThrowIfCancellationRequested();

                // 格式化代码
                if (options.EnableCodeFormatting)
                {
                    processedCode = FormatCode(processedCode);
                    result.AppliedTechniques.Add("代码格式化");
                }

                cancellationToken.ThrowIfCancellationRequested();

                // 最后一道保险：括号/引号不闭合，或已经无法被 JavaScript 解析器解析，
                // 都说明某一步破坏了结构，整段回滚。
                if (!JsCodeScanner.HasBalancedDelimiters(processedCode) ||
                    !JsAstValidator.IsValid(processedCode, out _))
                {
                    result.Success = false;
                    result.ErrorMessage = "反混淆后结构校验失败，已回滚为原始内容";
                    result.AppliedTechniques.Clear();
                    processedCode = code;
                }

                result.Code = processedCode;
            }
            catch (OperationCanceledException)
            {
                // 取消不是“反混淆失败”，必须原样向上抛，让批量入口停止调度。
                throw;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }
            finally
            {
                stopwatch.Stop();
                result.ProcessingTime = stopwatch.Elapsed;
            }

            return result;
        }

        /// <summary>
        /// 执行一个正则级变换，并用字符串字面量做语义护栏。
        /// 变换后若有旧字符串整段消失，说明可能改坏了语义，直接跳过该阶段。
        /// </summary>
        private static string ApplyGuardedStage(
            string before, Func<string, string> transform, string stage, DeobfuscationResult result)
        {
            var after = transform(before);

            if (DeobfuscationSemanticGuard.PreservesStringLiterals(before, after, out var missing))
            {
                result.AppliedTechniques.Add(stage);
                return after;
            }

            result.Warnings.Add(
                $"{stage} 会丢失字符串字面量（{missing}），已跳过该阶段");
            return before;
        }

        /// <summary>
        /// 解密数组加密
        /// </summary>
        private static string DecryptArrays(string code)
        {
            string processedCode = code;

            // 查找所有数组定义
            var arrayMatches = ArrayDefinitionRegex().Matches(processedCode);
            var arrays = new Dictionary<string, List<string>>();

            foreach (Match match in arrayMatches)
            {
                string arrayName = match.Groups[1].Value;
                string arrayContent = match.Groups[2].Value;
                
                // 解析数组元素
                var elements = ParseStringArray(arrayContent);
                arrays[arrayName] = elements;
            }

            // 替换数组访问
            processedCode = ReplaceArrayAccesses(processedCode, arrays);

            // 删除原始数组定义
            foreach (var arrayName in arrays.Keys)
            {
                // 删除原始数组定义。注意必须保留 \s 的转义，
                // 否则正则会变成 "vars+"，永远匹配不到 var 声明。
                var definitionPattern = new Regex(
                    $@"var\s+{Regex.Escape(arrayName)}\s*=\s*\[[^\]]*\];",
                    RegexOptions.Multiline);
                processedCode = JsCodeScanner.ReplaceOutsideLiterals(processedCode, definitionPattern, _ => string.Empty);
            }

            return processedCode;
        }

        /// <summary>
        /// 解析字符串数组
        /// </summary>
        private static List<string> ParseStringArray(string arrayContent)
        {
            var elements = new List<string>();
            bool inString = false;
            char stringDelimiter = ' ';
            var currentElement = new StringBuilder();
            bool inEscape = false;

            for (int i = 0; i < arrayContent.Length; i++)
            {
                char c = arrayContent[i];

                if (inEscape)
                {
                    currentElement.Append(c);
                    inEscape = false;
                    continue;
                }

                if (c == '\\')
                {
                    currentElement.Append(c);
                    inEscape = true;
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    if (!inString)
                    {
                        inString = true;
                        stringDelimiter = c;
                        currentElement.Append(c);
                    }
                    else if (c == stringDelimiter)
                    {
                        inString = false;
                        currentElement.Append(c);
                        // 检查是否为数组末尾或下一个元素的开始
                        if (i == arrayContent.Length - 1 || arrayContent[i + 1] == ',')
                        {
                            elements.Add(currentElement.ToString());
                            currentElement.Clear();
                        }
                    }
                    else
                    {
                        currentElement.Append(c);
                    }
                    continue;
                }

                if (!inString && c == ',')
                {
                    if (currentElement.Length > 0)
                    {
                        elements.Add(currentElement.ToString().Trim());
                        currentElement.Clear();
                    }
                    continue;
                }

                currentElement.Append(c);
            }

            if (currentElement.Length > 0)
            {
                elements.Add(currentElement.ToString().Trim());
            }

            return elements;
        }

        /// <summary>
        /// 替换数组访问
        /// </summary>
        private static string ReplaceArrayAccesses(string code, Dictionary<string, List<string>> arrays)
        {
            return JsCodeScanner.ReplaceOutsideLiterals(code, ArrayAccessRegex(), match =>
            {
                var arrayName = match.Groups[1].Value;
                var indexStr = match.Groups[2].Value;

                if (arrays.TryGetValue(arrayName, out var arrayElements) &&
                    int.TryParse(indexStr, out var index) &&
                    index >= 0 && index < arrayElements.Count)
                {
                    return arrayElements[index];
                }

                return match.Value;
            });
        }

        /// <summary>
        /// 解包函数
        /// </summary>
        private static string UnwrapFunctions(string code)
        {
            string processedCode = code;

            // 查找所有函数定义
            var functionMatches = FunctionDefinitionRegex().Matches(processedCode);
            var functions = new Dictionary<string, string>();

            foreach (Match match in functionMatches)
            {
                string functionName = match.Groups[1].Value;
                string parameters = match.Groups[2].Value.Trim();
                string functionBody = match.Groups[3].Value;

                // 只解包“无参且函数体不含 return/throw/声明”的简单函数。
                // 带参函数需要把实参代入形参，含 return 的函数替换到表达式位置会产生非法语法，
                // 这些都必须等 AST 支持后再做。
                if (parameters.Length != 0)
                    continue;

                if (Regex.IsMatch(functionBody, @"\b(return|throw|var|let|const)\b"))
                    continue;

                functions[functionName] = functionBody;
            }

            // 替换函数调用
            processedCode = ReplaceFunctionCalls(processedCode, functions);

            // 删除原始函数定义。同样保留 \s 与花括号转义。
            foreach (var functionName in functions.Keys)
            {
                var definitionPattern = new Regex(
                    $@"function\s+{Regex.Escape(functionName)}\s*\([^)]*\)\s*\{{[^}}]*\}}",
                    RegexOptions.Singleline);
                processedCode = JsCodeScanner.ReplaceOutsideLiterals(processedCode, definitionPattern, _ => string.Empty);
            }

            return processedCode;
        }

        /// <summary>
        /// 替换函数调用
        /// </summary>
        private static string ReplaceFunctionCalls(string code, Dictionary<string, string> functions)
        {
            var processedCode = code;
            var current = code;
            var callPattern = new Regex(@"(?<![\w$.])(\w+)\s*\(\s*\)");

            processedCode = JsCodeScanner.ReplaceOutsideLiterals(current, callPattern, match =>
            {
                var functionName = match.Groups[1].Value;
                if (!functions.TryGetValue(functionName, out var functionBody))
                    return match.Value;

                // 跳过函数定义中的 "function f(...)"，否则会把定义处也替换成函数体
                var prefixLength = Math.Min(10, match.Index);
                var prefix = current.Substring(match.Index - prefixLength, prefixLength);
                if (Regex.IsMatch(prefix, @"function\s+$"))
                    return match.Value;

                return functionBody;
            });

            return processedCode;
        }

        /// <summary>
        /// 简化表达式
        /// </summary>
        private static string SimplifyExpressions(string code)
        {
            string processedCode = code;

            // 简化三元表达式
            processedCode = TrueTernaryRegex().Replace(processedCode, "$1");
            processedCode = FalseTernaryRegex().Replace(processedCode, "$2");

            // 简化数学表达式
            // 这部分可以根据需要扩展

            return processedCode;
        }

        /// <summary>
        /// 常量传播
        /// </summary>
        private static string ConstantPropagation(string code)
        {
            string processedCode = code;

            // 收集变量赋值
            var variableValues = new Dictionary<string, string>();
            var assignmentMatches = VariableAssignmentRegex().Matches(processedCode);

            foreach (Match match in assignmentMatches)
            {
                string varName = match.Groups[1].Value;
                string value = match.Groups[2].Value;

                if (IsSimpleConstant(value))
                {
                    variableValues[varName] = value;
                }
            }

            // 替换变量使用（保留声明处，跳过字符串、属性访问和对象键）
            foreach (var kvp in variableValues)
            {
                var current = processedCode;
                var pattern = new Regex($@"(?<![\w$.]){Regex.Escape(kvp.Key)}(?![\w$])(?!\s*:)");

                processedCode = JsCodeScanner.ReplaceOutsideLiterals(current, pattern, match =>
                {
                    var prefixLength = Math.Min(8, match.Index);
                    var prefix = current.Substring(match.Index - prefixLength, prefixLength);

                    // var/let/const 后面的标识符是声明，不能替换成常量值
                    if (Regex.IsMatch(prefix, @"\b(var|let|const)\s+$"))
                        return match.Value;

                    return kvp.Value;
                });
            }

            return processedCode;
        }

        /// <summary>
        /// 检查是否为简单常量
        /// </summary>
        private static bool IsSimpleConstant(string value)
        {
            return SimpleConstantRegex().IsMatch(value.Trim());
        }

        /// <summary>
        /// 提取字符串
        /// </summary>
        private static List<string> ExtractStrings(string code)
        {
            var strings = new List<string>();

            // 提取单引号字符串
            var singleQuoteMatches = SingleQuoteStringRegex().Matches(code);
            foreach (Match match in singleQuoteMatches)
            {
                strings.Add(match.Value);
            }

            // 提取双引号字符串
            var doubleQuoteMatches = DoubleQuoteStringRegex().Matches(code);
            foreach (Match match in doubleQuoteMatches)
            {
                strings.Add(match.Value);
            }

            return strings;
        }

        [GeneratedRegex(@"var\s+(\w+)\s*=\s*([^;]+);")]
        private static partial Regex UnusedVariableRegex();

        [GeneratedRegex(@"\{\s*\}")]
        private static partial Regex EmptyBlockRegex();

        [GeneratedRegex(@"(return|break|continue|throw)\s+[^;]+;\s*([^}]*?)\}")]
        private static partial Regex UnreachableCodeRegex();

        [GeneratedRegex(@"\b(\w+)\b")]
        private static partial Regex WordRegex();

        /// <summary>
        /// 移除死代码
        /// </summary>
        private static string RemoveDeadCode(string code)
        {
            string processedCode = code;

            // 1. 移除空代码块
            processedCode = EmptyBlockRegex().Replace(processedCode, "");

            // 2. 不可达代码删除暂时下线。
            // 原实现的正则只有两个捕获组，替换串却写了 $3，会在输出中残留字面 "$3"；
            // 同时 [^}]* 无法区分嵌套代码块。等接入 AST 后用作用域分析重做。
            // processedCode = UnreachableCodeRegex().Replace(processedCode, "$1 $2}");

            // 3. 移除未使用的变量。
            //    旧实现把所有标识符（包括声明里的变量名本身）都当作“使用”，
            //    导致 var x = 1; 永远不会被删除。这里改为：
            //    - 变量名在全文中只出现一次（即只有声明）；
            //    - 初始化表达式是无副作用的简单常量。
            //    两条同时满足才删除，避免把 foo() 这类有副作用的初始化器删掉。
            var variableMatches = UnusedVariableRegex().Matches(processedCode);

            for (int i = variableMatches.Count - 1; i >= 0; i--)
            {
                Match match = variableMatches[i];
                string varName = match.Groups[1].Value;
                string initializer = match.Groups[2].Value.Trim();

                if (!SimpleConstantRegex().IsMatch(initializer))
                    continue;

                var occurrences = Regex.Matches(
                    processedCode, $@"\b{Regex.Escape(varName)}\b").Count;
                if (occurrences == 1)
                {
                    processedCode = processedCode.Remove(match.Index, match.Length);
                }
            }

            return processedCode;
        }

        /// <summary>
        /// 还原有意义的名称
        /// </summary>
        private static string RestoreMeaningfulNames(string code, CodeFeatures features)
        {
            if (!features.HasShortNames)
            {
                return code;
            }

            string processedCode = code;
            var shortIdentifiers = new Dictionary<string, string>();
            var identifierCounts = new Dictionary<string, int> { { "var", 0 }, { "func", 0 }, { "arr", 0 }, { "param", 0 } };

            // 只从声明和参数位置收集短名。
            // 原实现用 \b\w{1,2}\b 会把数字常量（如 1、42）也当成标识符重命名。
            var declarationPattern = new Regex(@"\b(?:var|let|const|function)\s+([A-Za-z_$][\w$]{0,1})\b");
            var parameterPattern = new Regex(@"[\(,]\s*([A-Za-z_$][\w$]{0,1})\s*[,\)]");
            var allIdentifiers = new HashSet<string>();

            foreach (Match match in declarationPattern.Matches(processedCode))
            {
                var identifier = match.Groups[1].Value;
                if (!JavaScriptKeywordRegex().IsMatch(identifier))
                    allIdentifiers.Add(identifier);
            }

            foreach (Match match in parameterPattern.Matches(processedCode))
            {
                var identifier = match.Groups[1].Value;
                if (!JavaScriptKeywordRegex().IsMatch(identifier))
                    allIdentifiers.Add(identifier);
            }

            // 为每个短标识符生成有意义的名称
            foreach (string identifier in allIdentifiers)
            {
                string prefix = "var";
                
                // 根据上下文猜测变量类型
                if (processedCode.Contains($"function {identifier}") || processedCode.Contains($"{identifier} = function"))
                {
                    prefix = "func";
                }
                else if (processedCode.Contains($"{identifier} = ["))
                {
                    prefix = "arr";
                }
                else if (processedCode.Contains($"{identifier}("))
                {
                    // 检查是否为函数参数
                    var funcMatches = FunctionDefinitionRegex().Matches(processedCode);
                    foreach (Match funcMatch in funcMatches)
                    {
                        string paramsPart = funcMatch.Groups[2].Value;
                        if (paramsPart.Contains(identifier))
                        {
                            prefix = "param";
                            break;
                        }
                    }
                }

                // 生成唯一名称
                int count = identifierCounts[prefix];
                string newName = $"{prefix}{count}";
                identifierCounts[prefix]++;
                
                shortIdentifiers[identifier] = newName;
            }

            // 替换短标识符（跳过字符串、属性访问和对象键）
            foreach (var kvp in shortIdentifiers)
            {
                var current = processedCode;
                var pattern = new Regex($@"(?<![\w$.]){Regex.Escape(kvp.Key)}(?![\w$])(?!\s*:)");
                processedCode = JsCodeScanner.ReplaceOutsideLiterals(current, pattern, _ => kvp.Value);
            }

            return processedCode;
        }

        [GeneratedRegex(@"([{}();,:+\-*/%&|^!<>]=?)")]
        private static partial Regex OperatorRegex();

        [GeneratedRegex(@"\s+")]
        private static partial Regex WhitespaceRegex();

        [GeneratedRegex(@"([{}\[\];,])")]
        private static partial Regex PunctuationRegex();

        [GeneratedRegex(@"\b(if|else|for|while|do|switch|case|default|try|catch|finally|return|break|continue|throw|function|var|let|const)\b")]
        private static partial Regex ControlKeywordRegex();

        [GeneratedRegex(@"\((\s*[^)]+?\s*)\)")]
        private static partial Regex ParenthesesRegex();

        /// <summary>
        /// 格式化代码
        /// </summary>
        private static string FormatCode(string code)
        {
            string processedCode = code;

            // 1. 标准化空白字符
            processedCode = WhitespaceRegex().Replace(processedCode, " ");

            // 2. 在操作符周围添加空格
            processedCode = OperatorRegex().Replace(processedCode, " $1 ");

            // 3. 在标点符号前后处理空格
            processedCode = PunctuationRegex().Replace(processedCode, " $1 ");

            // 4. 标准化括号内的空格
            processedCode = ParenthesesRegex().Replace(processedCode, "($1)");

            // 5. 为控制关键字添加空格
            processedCode = ControlKeywordRegex().Replace(processedCode, " $0 ");

            // 6. 处理代码块缩进
            processedCode = IndentCodeBlocks(processedCode);

            // 7. 移除多余的空格
            processedCode = WhitespaceRegex().Replace(processedCode, " ");
            processedCode = processedCode.Replace(" ( ", "(");
            processedCode = processedCode.Replace(" ) ", ")");
            processedCode = processedCode.Replace(" [ ", "[");
            processedCode = processedCode.Replace(" ] ", "]");

            return processedCode.Trim();
        }

        /// <summary>
        /// 为代码块添加缩进
        /// </summary>
        private static string IndentCodeBlocks(string code)
        {
            var result = new StringBuilder();
            int indentLevel = 0;
            const string indent = "    ";
            bool inString = false;
            char stringDelimiter = ' ';
            bool inEscape = false;

            for (int i = 0; i < code.Length; i++)
            {
                char c = code[i];

                if (inEscape)
                {
                    result.Append(c);
                    inEscape = false;
                    continue;
                }

                if (c == '\\')
                {
                    result.Append(c);
                    inEscape = true;
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    if (!inString)
                    {
                        inString = true;
                        stringDelimiter = c;
                        result.Append(c);
                    }
                    else if (c == stringDelimiter)
                    {
                        inString = false;
                        result.Append(c);
                    }
                    else
                    {
                        result.Append(c);
                    }
                    continue;
                }

                if (inString)
                {
                    result.Append(c);
                    continue;
                }

                if (c == '{')
                {
                    result.AppendLine();
                    result.Append(new string(' ', indentLevel * indent.Length));
                    result.Append(c);
                    indentLevel++;
                    result.AppendLine();
                    result.Append(new string(' ', indentLevel * indent.Length));
                }
                else if (c == '}')
                {
                    indentLevel = Math.Max(0, indentLevel - 1);
                    result.AppendLine();
                    result.Append(new string(' ', indentLevel * indent.Length));
                    result.Append(c);
                    result.AppendLine();
                    result.Append(new string(' ', indentLevel * indent.Length));
                }
                else if (c == ';')
                {
                    result.Append(c);
                    result.AppendLine();
                    result.Append(new string(' ', indentLevel * indent.Length));
                }
                else
                {
                    result.Append(c);
                }
            }

            return result.ToString();
        }

        /// <summary>
        /// 分析代码特征
        /// </summary>
        public CodeFeatures AnalyzeCode(string code)
        {
            var features = new CodeFeatures
            {
                // 计算代码行数
                TotalLines = code.Split(['\n'], StringSplitOptions.RemoveEmptyEntries).Length,

                // 检测数组加密
                HasArrayEncryption = ArrayDefinitionRegex().IsMatch(code) && ArrayAccessRegex().IsMatch(code),

                // 检测函数包装
                HasFunctionWrapping = FunctionDefinitionRegex().IsMatch(code) && FunctionCallRegex().IsMatch(code),
                // 计算函数数量
                FunctionCount = FunctionDefinitionRegex().Matches(code).Count,

                // 计算变量数量
                VariableCount = VariableAssignmentRegex().Matches(code).Count
            };

            // 检测短标识符
            var identifierMatches = IdentifierRegex().Matches(code);
            var shortIdentifierMatches = ShortIdentifierRegex().Matches(code);
            features.HasShortNames = shortIdentifierMatches.Count > identifierMatches.Count * 0.5;

            // 检测字符串加密
            features.HasStringEncryption = ExtractStrings(code).Count > 0;

            // 检测控制流混淆
            features.HasControlFlowObfuscation = code.Contains("while(1)") || code.Contains("for(;;)") || code.Contains("switch({");

            return features;
        }

        /// <summary>
        /// 代码特征
        /// </summary>
        public class CodeFeatures
        {
            public bool HasArrayEncryption { get; set; }
            public bool HasFunctionWrapping { get; set; }
            public bool HasShortNames { get; set; }
            public bool HasStringEncryption { get; set; }
            public bool HasControlFlowObfuscation { get; set; }
            public int TotalLines { get; set; }
            public int FunctionCount { get; set; }
            public int VariableCount { get; set; }
        }
    }
}