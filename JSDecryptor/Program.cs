using JSDecryptor.Core;
using JSDecryptor.Crypto;
using JSDecryptor.Models;
using JSDecryptor.Network;
using JSDecryptor.TestExample;
using JSDecryptor.Utils;
using Microsoft.Extensions.DependencyInjection;
using System.Text;
using System.Text.Json;

namespace JSDecryptor
{
    /// <summary>
    /// JavaScript解密器主程序
    /// 提供命令行界面和核心处理逻辑
    /// </summary>
    class Program
    {
        private static ServiceProvider? _serviceProvider;
        private static DecryptionService? _decryptionService;
        private static ResourceCollector? _resourceCollector;
        private static ApplicationCore? _pipelineCore;
        private static readonly object _pipelineCoreLock = new();

        // 是否走完整的“解密 + 解压 + 混淆评分 + 反混淆”链路，由 --deobfuscate 开启。
        private static bool _useFullPipeline;

        // 非 0 表示本次运行有文件失败，供脚本/CI 判断。
        private static int _exitCode;

        static async Task<int> Main(string[] args)
        {
            // Windows 控制台默认代码页会把中文输出成乱码；重定向环境可能不支持，失败就保持原样。
            try
            {
                Console.OutputEncoding = System.Text.Encoding.UTF8;
            }
            catch (IOException)
            {
            }

            // 配置依赖注入
            ConfigureServices(respectRobots: !args.Contains("--ignore-robots", StringComparer.Ordinal));
            
            // 解析服务
            _decryptionService = _serviceProvider!.GetRequiredService<DecryptionService>();
            _resourceCollector = _serviceProvider!.GetRequiredService<ResourceCollector>();
            
            // --json 模式不打印横幅，保证 stdout 是纯 JSON。
            if (!args.Contains("--json", StringComparer.Ordinal))
            {
                Console.WriteLine("=== JavaScript解密器 ===");
                Console.WriteLine("版本: 1.0.0");
                Console.WriteLine("开发环境: .NET 8.0 + VS2022");
                Console.WriteLine();
            }

            if (args.Length == 0)
            {
                ShowUsage();
                await InteractiveMode();
            }
            else if (args[0] is "-h" or "--help")
            {
                ShowUsage();
            }
            else if (args[0] is "-i" or "--interactive")
            {
                // README 一直写着 -i，之前没有分支，会落到“无效的参数”。
                await InteractiveMode();
            }
            else if (args[0] == "-b" || args[0] == "--benchmark")
            {
                // 运行性能基准测试
                PerformanceBenchmark.RunBenchmarks();
            }
            else
            {
                await ProcessCommandLineArgs(args);
            }

            _pipelineCore?.Dispose();
            return _exitCode;
        }
        
        /// <summary>
        /// 配置依赖注入服务
        /// </summary>
        private static void ConfigureServices(bool respectRobots)
        {
            var services = new ServiceCollection();
            
            // 注册核心服务
            services.AddSingleton(new RequestConfig { RespectRobotsTxt = respectRobots });
            services.AddSingleton<DecryptionService>();
            services.AddSingleton<ResourceCollector>();
            
            _serviceProvider = services.BuildServiceProvider() ?? throw new InvalidOperationException("无法创建服务提供程序");
        }

        /// <summary>
        /// 显示使用说明
        /// </summary>
        static void ShowUsage()
        {
            Console.WriteLine("使用方法:");
            Console.WriteLine("  JSDecryptor <URL> [--out <目录>] [-k <口令>] [--ignore-robots] [--deobfuscate]  从URL收集并解密资源");
            Console.WriteLine("  JSDecryptor -f <文件路径> [-k <口令>] [--out <输出文件>] [--deobfuscate]  处理本地文件");
            Console.WriteLine("  JSDecryptor -d <目录> [--out <目录>] [-k <口令>] [--recursive] [--jobs N] [--verbose] [--json] [--deobfuscate]  批量解密目录（默认只处理一层）");
            Console.WriteLine("  JSDecryptor -e <加密内容> [-k <口令>] [--out <输出文件>] [--json] [--deobfuscate]  直接解密内容（支持 CryptoJS OpenSSL）");
            Console.WriteLine("  JSDecryptor -i               进入交互模式");
            Console.WriteLine("  JSDecryptor -b               运行性能基准测试");
            Console.WriteLine("  JSDecryptor -h, --help       显示帮助");
            Console.WriteLine();
            Console.WriteLine("  --deobfuscate  在解密/解压后继续做混淆评分与反混淆，输出最终脚本");
            Console.WriteLine();
        }

        /// <summary>
        /// 交互模式
        /// </summary>
        static async Task InteractiveMode()
        {
            while (true)
            {
                Console.WriteLine("请选择操作:");
                Console.WriteLine("1. 从URL收集资源");
                Console.WriteLine("2. 解密本地文件");
                Console.WriteLine("3. 直接解密内容");
                Console.WriteLine("4. 设置解密密钥");
                Console.WriteLine("5. 退出");
                Console.Write("选择: ");

                var choice = Console.ReadLine();
                switch (choice)
                {
                    case "1":
                        await ProcessUrlInteractive();
                        break;
                    case "2":
                        await ProcessFileInteractive();
                        break;
                    case "3":
                        await ProcessContentInteractive();
                        break;
                    case "4":
                        SetKeyInteractive();
                        break;
                    case "5":
                        return;
                    default:
                        Console.WriteLine("无效选择，请重新输入。");
                        break;
                }
            }
        }

        /// <summary>
        /// 处理URL交互
        /// </summary>
        static async Task ProcessUrlInteractive()
        {
            Console.Write("请输入URL: ");
            var url = Console.ReadLine();

            if (string.IsNullOrEmpty(url))
            {
                Console.WriteLine("URL不能为空。");
                return;
            }

            try
            {
                Console.WriteLine($"正在从 {url} 收集资源...");
                var collectionResult = await _resourceCollector!.CollectFromUrlAsync(url);

                if (collectionResult.Success)
                {
                    Console.WriteLine($"收集完成:");
                    Console.WriteLine($"  - 内嵌脚本: {collectionResult.EmbeddedScripts.Count} 个");
                    Console.WriteLine($"  - 外部脚本: {collectionResult.ExternalScripts.Count} 个");
                    Console.WriteLine($"  - JSON资源: {collectionResult.JsonResources.Count} 个");

                    // 处理收集到的资源
                    await ProcessCollectedResources(collectionResult);
                }
                else
                {
                    Console.WriteLine($"收集失败: {collectionResult.ErrorMessage}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"处理URL时发生错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 处理收集到的资源
        /// </summary>
        static async Task ProcessCollectedResources(CollectionResult collectionResult, string? outputDirectory = null, string? passphrase = null)
        {
            // 默认输出到当前工作目录；若从系统盘启动，则回退到程序所在目录，
            // 避免把抓取结果写进 C 盘。需要指定位置时用 --out。
            var outputDir = Path.GetFullPath(
                outputDirectory ?? Path.Combine(GetDefaultOutputRoot(), $"Output_{DateTime.Now:yyyyMMdd_HHmmss}"));
            Directory.CreateDirectory(outputDir);

            // 处理内嵌脚本
            for (int i = 0; i < collectionResult.EmbeddedScripts.Count; i++)
            {
                var script = collectionResult.EmbeddedScripts[i];
                await ProcessAndSaveScript(script, Path.Combine(outputDir, $"embedded_script_{i + 1}.js"), "内嵌脚本", passphrase, collectionResult.SourceUrl);
            }

            // 处理外部脚本。URL 可能带 query 或重复文件名，必须做安全化和去重，
            // 否则 "app.js?v=1" 在 Windows 上会因非法字符直接抛异常。
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < collectionResult.ExternalScripts.Count; i++)
            {
                var script = collectionResult.ExternalScripts[i];
                var fileName = BuildExternalScriptFileName(script.Url, i, usedNames);
                await ProcessAndSaveScript(script.Content, Path.Combine(outputDir, fileName), $"外部脚本: {script.Url}", passphrase, script.Url);
            }

            var options = new JsonSerializerOptions { WriteIndented = true };
            // 处理JSON资源
            for (int i = 0; i < collectionResult.JsonResources.Count; i++)
            {
                var json = collectionResult.JsonResources[i];
                await ProcessAndSaveJson(json.Content, Path.Combine(outputDir, $"{json.Type}_{i + 1}.json"), options);
            }

            Console.WriteLine($"所有资源已保存到: {outputDir}");
        }

        /// <summary>
        /// 从 URL 生成安全且不重复的输出文件名。
        /// </summary>
        static string BuildExternalScriptFileName(string url, int index, HashSet<string> usedNames)
        {
            string candidate = $"external_script_{index + 1}.js";

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                var pathName = Path.GetFileName(uri.AbsolutePath);
                if (!string.IsNullOrWhiteSpace(pathName))
                    candidate = pathName;
            }
            else
            {
                var pathName = Path.GetFileName(url);
                if (!string.IsNullOrWhiteSpace(pathName))
                    candidate = pathName;
            }

            candidate = FileHelper.GetSafeFileName(candidate, '_');
            if (!candidate.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                candidate += ".js";

            var uniqueName = candidate;
            var counter = 2;
            while (!usedNames.Add(uniqueName))
            {
                var name = Path.GetFileNameWithoutExtension(candidate);
                var extension = Path.GetExtension(candidate);
                uniqueName = $"{name}_{counter++}{extension}";
            }

            return uniqueName;
        }

        /// <summary>
        /// 统一入口：默认只做解密；--deobfuscate 时走 ApplicationCore 的完整链路。
        /// </summary>
        static async Task<CliProcessOutcome> ProcessScriptAsync(
            string content, string description, string? passphrase, string sourceUrl,
            CancellationToken cancellationToken = default)
        {
            if (!_useFullPipeline)
            {
                var decrypted = _decryptionService!.AutoDecrypt(content, sourceUrl, passphrase);
                return new CliProcessOutcome
                {
                    Success = decrypted.Success,
                    Output = decrypted.DecryptedContent,
                    EncryptionType = decrypted.EncryptionType,
                    Method = decrypted.DecryptionMethod,
                    Error = decrypted.ErrorMessage ?? "",
                    ElapsedMs = (long)decrypted.ElapsedTime
                };
            }

            if (_pipelineCore == null)
            {
                lock (_pipelineCoreLock)
                {
                    _pipelineCore ??= new ApplicationCore();
                }
            }
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var processed = await _pipelineCore.ProcessScriptAsync(
                content, description, passphrase, sourceUrl, cancellationToken,
                forceDeobfuscation: true);
            stopwatch.Stop();

            return new CliProcessOutcome
            {
                Success = processed.Success,
                Output = processed.FinalContent,
                EncryptionType = processed.DecryptionResult?.EncryptionType ?? "",
                Method = processed.DecryptionResult?.DecryptionMethod ?? "",
                Error = processed.ErrorMessage ?? "",
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                ObfuscationScore = processed.ObfuscationScore,
                DecompressionApplied = processed.DecompressionApplied,
                BasicDeobfuscationApplied = processed.BasicDeobfuscationApplied,
                AdvancedDeobfuscationApplied = processed.AdvancedDeobfuscationApplied,
                DeobfuscationWarnings = processed.AdvancedDeobfuscationResult?.Warnings ?? new List<string>(),
                FullPipeline = true
            };
        }

        /// <summary>
        /// 处理并保存脚本
        /// </summary>
        static async Task ProcessAndSaveScript(string content, string filePath, string description, string? passphrase = null, string sourceUrl = "")
        {
            Console.WriteLine($"处理 {description}...");

            var result = await ProcessScriptAsync(content, description, passphrase, sourceUrl);

            if (result.Success)
            {
                await FileHelper.WriteAllTextSafeAsync(filePath, result.Output);
                Console.WriteLine($"  ✓ 解密成功: {result.EncryptionType} -> {result.Method}");
                if (result.FullPipeline)
                {
                    Console.WriteLine($"  ✓ 混淆评分: {result.ObfuscationScore}（基础: {YesNo(result.BasicDeobfuscationApplied)}，高级: {YesNo(result.AdvancedDeobfuscationApplied)}）");
                }
                Console.WriteLine($"  ✓ 已保存到: {filePath}");
            }
            else
            {
                // 如果解密失败，保存原始内容
                await FileHelper.WriteAllTextSafeAsync(filePath, content);
                Console.WriteLine($"  ⚠ 解密失败，保存原始内容: {result.Error}");
            }
        }

        static string YesNo(bool value) => value ? "是" : "否";

        /// <summary>
        /// 处理并保存JSON
        /// </summary>
        static async Task ProcessAndSaveJson(string content, string filePath, JsonSerializerOptions options)
        {
            try
            {
                // 尝试美化JSON
                var jsonDoc = JsonDocument.Parse(content);
                
                var beautified = JsonSerializer.Serialize(jsonDoc, options);
                
                await FileHelper.WriteAllTextSafeAsync(filePath, beautified);
                Console.WriteLine($"  ✓ JSON已美化保存: {filePath}");
            }
            catch
            {
                // 如果JSON解析失败，保存原始内容
                await FileHelper.WriteAllTextSafeAsync(filePath, content);
                Console.WriteLine($"  ⚠ JSON解析失败，保存原始内容: {filePath}");
            }
        }

        /// <summary>
        /// 处理命令行参数
        /// </summary>
        static async Task ProcessCommandLineArgs(string[] args)
        {
            _useFullPipeline = HasFlag(args, "--deobfuscate");

            try
            {
                if (args[0].StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    args[0].StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    await ProcessUrl(args[0], GetOption(args, "--out"), ReadPassphrase(args, 1));
                }
                else if (args[0] == "-d" && args.Length > 1)
                {
                    await ProcessDirectory(args[1], GetOption(args, "--out"), ReadPassphrase(args, 2), HasFlag(args, "--json"), HasFlag(args, "--recursive"), GetJobs(args), HasFlag(args, "--verbose"));
                }
                else if (args[0] == "-f" && args.Length > 1)
                {
                    await ProcessFile(args[1], ReadPassphrase(args, 2), HasFlag(args, "--json"), GetOption(args, "--out"));
                }
                else if (args[0] == "-e" && args.Length > 1)
                {
                    await ProcessContent(args[1], "直接输入", ReadPassphrase(args, 2), HasFlag(args, "--json"), GetOption(args, "--out"));
                }
                else
                {
                    Console.WriteLine("无效的参数。");
                    ShowUsage();
                    _exitCode = 1;
                }
            }
            catch (OperationCanceledException)
            {
                if (HasFlag(args, "--json"))
                {
                    Console.WriteLine(JsonSerializer.Serialize(new
                    {
                        success = false,
                        error = "操作已取消"
                    }, new JsonSerializerOptions
                    {
                        WriteIndented = true,
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    }));
                }
                else
                {
                    Console.WriteLine("操作已取消");
                }

                _exitCode = 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"处理过程中发生错误: {ex.Message}");
                _exitCode = 1;
            }
        }

        /// <summary>
        /// 处理URL
        /// </summary>
        static async Task ProcessUrl(string url, string? outputDirectory = null, string? passphrase = null)
        {
            Console.WriteLine($"处理URL: {url}");
            var collectionResult = await _resourceCollector!.CollectFromUrlAsync(url);

            if (!collectionResult.Success)
            {
                Console.WriteLine($"收集失败: {collectionResult.ErrorMessage}");
                _exitCode = 1;
                return;
            }

            await ProcessCollectedResources(collectionResult, outputDirectory, passphrase);
        }

        /// <summary>
        /// 从参数中读取 -k/--key 指定的口令。
        /// 支持 "-e &lt;content&gt; -k &lt;passphrase&gt;" 与 "-f &lt;file&gt; --key &lt;passphrase&gt;"。
        /// </summary>
        static string? ReadPassphrase(string[] args, int startIndex)
        {
            for (var i = startIndex; i < args.Length - 1; i++)
            {
                if (args[i] is "-k" or "--key")
                    return args[i + 1];
            }

            return null;
        }

        static bool HasFlag(string[] args, string flag) =>
            args.Contains(flag, StringComparer.OrdinalIgnoreCase);

        static string? GetOption(string[] args, string flag)
        {
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i].Equals(flag, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }

            return null;
        }

        /// <summary>
        /// 读取 --jobs：默认单线程，限制在 1..8，避免一次打开过多文件。
        /// </summary>
        static int GetJobs(string[] args)
        {
            var value = GetOption(args, "--jobs");
            if (!int.TryParse(value, out var jobs))
                return 1;

            return Math.Clamp(jobs, 1, 8);
        }

        /// <summary>
        /// 默认输出根目录：优先当前工作目录，从系统盘启动时回退到程序目录。
        /// </summary>
        static string GetDefaultOutputRoot() => FileHelper.GetDefaultOutputRoot();

        /// <summary>
        /// 批量解密目录：逐文件走 AutoDecrypt，只输出解密结果，不生成分析报告。
        /// </summary>
        static async Task ProcessDirectory(string inputDirectory, string? outputDirectory = null, string? passphrase = null, bool json = false, bool recursive = false, int jobs = 1, bool verbose = false, CancellationToken cancellationToken = default)
        {
            if (!Directory.Exists(inputDirectory))
            {
                if (json)
                {
                    Console.WriteLine(JsonSerializer.Serialize(new
                    {
                        success = false,
                        error = $"目录不存在: {inputDirectory}"
                    }, new JsonSerializerOptions
                    {
                        WriteIndented = true,
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    }));
                }
                else
                {
                    Console.WriteLine($"目录不存在: {inputDirectory}");
                }

                _exitCode = 1;
                return;
            }

            var output = Path.GetFullPath(
                outputDirectory ?? Path.Combine(GetDefaultOutputRoot(), $"Output_{DateTime.Now:yyyyMMdd_HHmmss}"));

            // 原地覆盖会一边读一边写同一批文件，语义不明确，直接拒绝。
            var inputRoot = Path.GetFullPath(inputDirectory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var outputRoot = output.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(inputRoot, outputRoot, StringComparison.OrdinalIgnoreCase))
            {
                var message = "输出目录不能与输入目录相同，请换一个 --out 路径。";
                if (json)
                {
                    Console.WriteLine(JsonSerializer.Serialize(new { success = false, error = message },
                        new JsonSerializerOptions
                        {
                            WriteIndented = true,
                            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                        }));
                }
                else
                {
                    Console.WriteLine(message);
                }

                _exitCode = 1;
                return;
            }

            Directory.CreateDirectory(output);

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = recursive,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            // 误选盘符根目录时，先枚举再逐个解密会跑几个小时；先限制数量再决定是否执行。
            const int maxFiles = 100_000;
            var files = Directory.EnumerateFiles(inputDirectory, "*", options)
                // 递归时输出目录可能就在输入目录下，必须排除，避免重复处理自己的产物。
                .Where(file => !IsUnderDirectory(file, output)
                    // .git/node_modules 里通常有成千上万个非目标文件，递归时默认跳过。
                    && !IsInDefaultSkippedDirectory(file, inputDirectory)
                    // .bak/.tmp 是上一个任务留下的中间文件，不应再当作输入解密。
                    && !file.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)
                    && !file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                .Take(maxFiles + 1)
                .ToList();

            if (files.Count > maxFiles)
            {
                var message = $"文件数超过单次上限 {maxFiles}，请缩小目录范围或分批处理。";
                if (json)
                {
                    Console.WriteLine(JsonSerializer.Serialize(new { success = false, error = message },
                        new JsonSerializerOptions
                        {
                            WriteIndented = true,
                            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                        }));
                }
                else
                {
                    Console.WriteLine(message);
                }

                _exitCode = 1;
                return;
            }
            var items = new List<(string File, bool Success, string Method, string Error, bool Skipped)>();
            var itemsLock = new object();
            var succeeded = 0;
            var failed = 0;
            var skipped = 0;

            // 用于判断去掉 .gz 后是否会和同目录的真实 app.js 撞名；撞名时保留原后缀。
            var inputFiles = new HashSet<string>(
                files.Select(Path.GetFullPath),
                StringComparer.OrdinalIgnoreCase);

            void AddItem((string File, bool Success, string Method, string Error, bool Skipped) item)
            {
                lock (itemsLock)
                {
                    items.Add(item);

                    // --verbose 时逐文件回显，长时间批量任务能看到进度；--json 必须保持纯 JSON。
                    if (verbose && !json)
                    {
                        var status = item.Skipped ? "跳过" : item.Success ? "成功" : "失败";
                        var method = string.IsNullOrEmpty(item.Method) ? "" : $" [{item.Method}]";
                        var error = string.IsNullOrEmpty(item.Error) ? "" : $" - {item.Error}";
                        Console.WriteLine($"  {status}: {item.File}{method}{error}");
                    }
                }
            }

            // 每个文件互相独立，可以并行；写入时按相对路径保留目录结构，不会互相覆盖。
            // Ctrl+C 只取消尚未开始的文件；正在执行的单个文件会先跑完，避免留下半写文件。
            using var cancelSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            ConsoleCancelEventHandler cancelHandler = (_, e) =>
            {
                e.Cancel = true;
                cancelSource.Cancel();
                if (!json)
                {
                    Console.WriteLine("正在取消，等待当前文件处理完成...");
                }
            };
            Console.CancelKeyPress += cancelHandler;

            try
            {
                await Parallel.ForEachAsync(
                files,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Max(1, jobs),
                    CancellationToken = cancelSource.Token
                },
                async (file, _) =>
                {
                    // 递归时保留相对目录结构，避免不同子目录的同名文件互相覆盖。
                    var relativePath = Path.GetRelativePath(inputDirectory, file);
                    var destination = Path.Combine(output, relativePath);

                    try
                    {
                        // 批量目录里偶尔混进打包产物或视频，整文件读入会直接把内存打满。
                        const long maxFileBytes = 64L * 1024 * 1024;
                        var fileInfo = new FileInfo(file);
                        if (fileInfo.Length > maxFileBytes)
                        {
                            Interlocked.Increment(ref skipped);
                            AddItem((relativePath, false, "", $"文件超过 {maxFileBytes / 1024 / 1024}MB，已跳过", true));
                            return;
                        }

                        // 与 -f 一致：GZip/Deflate 等二进制负载按 Latin1 保留原始字节；
                        // 文本用严格 UTF-8，失败回退 GB18030。
                        var (content, isGzip, hasNul) = await FileHelper.ReadScriptWithFlagsAsync(file);

                        var result = await ProcessScriptAsync(content, relativePath, passphrase, "");

                        // 图片/压缩包这类二进制解不出可读内容：计入 skipped，而不是失败。
                        if (!result.Success && hasNul && !isGzip)
                        {
                            Interlocked.Increment(ref skipped);
                            AddItem((relativePath, false, "", "二进制文件，已跳过", true));
                            return;
                        }

                        if (result.Success)
                        {
                            // 输入是 app.js.gz 这类 GZip 包装时，解出来的是纯 JS；
                            // 继续沿用 .gz 后缀会让输出文件看起来仍是压缩包。
                            // 同目录已有真实 app.js 时不动后缀，避免两个输入写同一个输出。
                            var destinationPath = destination;
                            if (isGzip &&
                                destinationPath.Length > 3 &&
                                destinationPath.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
                            {
                                var strippedRelative = relativePath[..^3];
                                // 只叫 a.gz 的 GZip 负载去掉后缀后没有扩展名，补成 a.js 更像解密产物。
                                if (string.IsNullOrEmpty(Path.GetExtension(strippedRelative)))
                                {
                                    strippedRelative += ".js";
                                }

                                var strippedInputPath = Path.GetFullPath(
                                    Path.Combine(inputDirectory, strippedRelative));
                                var strippedDestination = Path.Combine(output, strippedRelative);

                                if (!inputFiles.Contains(strippedInputPath))
                                {
                                    destinationPath = strippedDestination;
                                }
                            }

                            var destinationDirectory = Path.GetDirectoryName(destinationPath);
                            if (!string.IsNullOrEmpty(destinationDirectory))
                                Directory.CreateDirectory(destinationDirectory);

                            await FileHelper.WriteAllTextSafeAsync(destinationPath, result.Output);
                            Interlocked.Increment(ref succeeded);
                            AddItem((relativePath, true, result.Method, "", false));
                        }
                        else
                        {
                            Interlocked.Increment(ref failed);
                            AddItem((relativePath, false, result.Method, result.Error, false));
                        }
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref failed);
                        AddItem((relativePath, false, "", ex.Message, false));
                    }
                });
            }
            finally
            {
                Console.CancelKeyPress -= cancelHandler;
            }

            // 并行完成顺序不固定，输出前按相对路径排序，保证日志/JSON 可复现。
            items.Sort(static (a, b) => string.CompareOrdinal(a.File, b.File));

            if (failed > 0)
            {
                _exitCode = 1;
            }

            if (json)
            {
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    success = failed == 0,
                    total = files.Count,
                    succeeded,
                    failed,
                    skipped,
                    output,
                    items = items.Select(i => new
                    {
                        file = i.File,
                        success = i.Success,
                        skipped = i.Skipped,
                        method = i.Method,
                        error = i.Error
                    })
                }, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                }));
                return;
            }

            Console.WriteLine($"批量处理完成: 共 {files.Count} 个文件，成功 {succeeded}，失败 {failed}，跳过 {skipped}");
            Console.WriteLine($"输出目录: {output}");

            if (failed > 0)
            {
                _exitCode = 1;
                foreach (var item in items.Where(i => !i.Success && !i.Skipped))
                {
                    Console.WriteLine($"  失败: {item.File} - {item.Error}");
                }
            }
        }

        /// <summary>
        /// 递归批量处理时默认跳过的目录：.git 与 node_modules 几乎不可能存放待解密的业务脚本。
        /// </summary>
        private static readonly string[] DefaultSkippedDirectories = [".git", "node_modules"];

        private static bool IsInDefaultSkippedDirectory(string filePath, string rootDirectory)
        {
            var relative = Path.GetRelativePath(rootDirectory, filePath);
            var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);

            return segments.Any(segment =>
                DefaultSkippedDirectories.Contains(segment, StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 判断文件是否位于指定目录之下（用于排除输出目录）。
        /// </summary>
        private static bool IsUnderDirectory(string filePath, string directoryPath)
        {
            var fullFile = Path.GetFullPath(filePath);
            var prefix = Path.GetFullPath(directoryPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            return fullFile.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 处理文件
        /// </summary>
        static async Task ProcessFile(string filePath, string? passphrase = null, bool json = false, string? outputFile = null)
        {
            if (!File.Exists(filePath))
            {
                if (json)
                {
                    Console.WriteLine(JsonSerializer.Serialize(new
                    {
                        success = false,
                        error = $"文件不存在: {filePath}"
                    }, new JsonSerializerOptions
                    {
                        WriteIndented = true,
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    }));
                }
                else
                {
                    Console.WriteLine($"文件不存在: {filePath}");
                }

                _exitCode = 1;
                return;
            }

            // GZip/Deflate 等二进制格式不能按 UTF-8 解码（0x8B 等高字节会变成 U+FFFD），
            // 这里统一走 FileHelper：二进制保留原始字节，文本严格 UTF-8 后回退 GB18030。
            var content = await FileHelper.ReadScriptAsync(filePath);

            await ProcessContent(content, filePath, passphrase, json, outputFile);
        }

        /// <summary>
        /// 处理内容；指定 outputFile 时把解密结果写入文件。
        /// </summary>
        static async Task ProcessContent(string content, string sourceInfo = "直接输入", string? passphrase = null, bool json = false, string? outputFile = null)
        {
            // --json 模式只输出 JSON，避免摘要文字污染管道解析。
            if (!json)
            {
                Console.WriteLine($"处理内容 ({sourceInfo})...");
            }

            var result = await ProcessScriptAsync(content, sourceInfo, passphrase, "");

            if (!result.Success)
            {
                _exitCode = 1;
            }

            if (!json)
            {
                if (result.Success)
                {
                    Console.WriteLine($"解密成功:");
                    Console.WriteLine($"  加密类型: {result.EncryptionType}");
                    Console.WriteLine($"  解密方法: {result.Method}");
                    Console.WriteLine($"  耗时: {result.ElapsedMs}ms");
                    if (result.FullPipeline)
                    {
                        Console.WriteLine($"  混淆评分: {result.ObfuscationScore}");
                        Console.WriteLine($"  解压: {YesNo(result.DecompressionApplied)}  基础反混淆: {YesNo(result.BasicDeobfuscationApplied)}  高级反混淆: {YesNo(result.AdvancedDeobfuscationApplied)}");
                        if (result.DeobfuscationWarnings.Count > 0)
                        {
                            Console.WriteLine($"  反混淆告警: {string.Join("；", result.DeobfuscationWarnings)}");
                        }
                    }
                    Console.WriteLine();
                    Console.WriteLine("解密内容:");
                    Console.WriteLine("=== 开始 ===");
                    Console.WriteLine(result.Output);
                    Console.WriteLine("=== 结束 ===");
                }
                else
                {
                    Console.WriteLine($"解密失败: {result.Error}");
                }
            }

            // 失败时不写文件，避免把原文/空串当成解密结果落盘。
            if (result.Success && !string.IsNullOrWhiteSpace(outputFile))
            {
                await FileHelper.WriteAllTextSafeAsync(outputFile, result.Output);
                if (!json)
                {
                    Console.WriteLine($"已保存到: {outputFile}");
                }
            }

            if (json)
            {
                double? obfuscationScore = result.FullPipeline ? result.ObfuscationScore : null;
                bool? decompressionApplied = result.FullPipeline ? result.DecompressionApplied : null;
                bool? basicApplied = result.FullPipeline ? result.BasicDeobfuscationApplied : null;
                bool? advancedApplied = result.FullPipeline ? result.AdvancedDeobfuscationApplied : null;
                IReadOnlyList<string>? deobfuscationWarnings = result.FullPipeline
                    ? result.DeobfuscationWarnings
                    : null;

                var payload = new
                {
                    success = result.Success,
                    encryptionType = result.EncryptionType,
                    method = result.Method,
                    elapsedMs = result.ElapsedMs,
                    output = string.IsNullOrWhiteSpace(outputFile) ? null : outputFile,
                    content = result.Output,
                    obfuscationScore,
                    decompressionApplied,
                    basicDeobfuscationApplied = basicApplied,
                    advancedDeobfuscationApplied = advancedApplied,
                    deobfuscationWarnings,
                    error = result.Error
                };

                Console.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                }));
            }
        }

        /// <summary>
        /// 设置密钥交互
        /// </summary>
        static void SetKeyInteractive()
        {
            Console.Write("请输入URL: ");
            var url = Console.ReadLine();
            Console.Write("请输入密钥: ");
            var key = Console.ReadLine();

            if (!string.IsNullOrEmpty(url) && !string.IsNullOrEmpty(key))
            {
                _decryptionService!.AddKeyForUrl(url, key);
                Console.WriteLine("密钥设置成功。");
            }
            else
            {
                Console.WriteLine("URL和密钥不能为空。");
            }
        }

        /// <summary>
        /// 处理文件交互
        /// </summary>
        static async Task ProcessFileInteractive()
        {
            Console.Write("请输入文件路径: ");
            var filePath = Console.ReadLine();

            if (File.Exists(filePath))
            {
                await ProcessFile(filePath);
            }
            else
            {
                Console.WriteLine("文件不存在。");
            }
        }

        /// <summary>
        /// 处理内容交互
        /// </summary>
        static async Task ProcessContentInteractive()
        {
            Console.Write("请输入要解密的内容: ");
            var content = Console.ReadLine();

            if (!string.IsNullOrEmpty(content))
            {
                await ProcessContent(content);
            }
            else
            {
                Console.WriteLine("内容不能为空。");
            }
        }

        /// <summary>
        /// CLI 统一结果：屏蔽“只解密”和“完整管线”两种返回结构的差异。
        /// </summary>
        private sealed class CliProcessOutcome
        {
            public bool Success { get; init; }
            public string Output { get; init; } = "";
            public string EncryptionType { get; init; } = "";
            public string Method { get; init; } = "";
            public string Error { get; init; } = "";
            public long ElapsedMs { get; init; }
            public int ObfuscationScore { get; init; }
            public bool DecompressionApplied { get; init; }
            public bool BasicDeobfuscationApplied { get; init; }
            public bool AdvancedDeobfuscationApplied { get; init; }
            public IReadOnlyList<string> DeobfuscationWarnings { get; init; } = Array.Empty<string>();
            public bool FullPipeline { get; init; }
        }
    }
}