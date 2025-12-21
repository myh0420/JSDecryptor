using JSDecryptor.Crypto;
using JSDecryptor.Network;
using JSDecryptor.TestExample;
using Microsoft.Extensions.DependencyInjection;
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

        static async Task Main(string[] args)
        {
            // 配置依赖注入
            ConfigureServices();
            
            // 解析服务
            _decryptionService = _serviceProvider!.GetRequiredService<DecryptionService>();
            _resourceCollector = _serviceProvider!.GetRequiredService<ResourceCollector>();
            
            Console.WriteLine("=== JavaScript解密器 ===");
            Console.WriteLine("版本: 1.0.0");
            Console.WriteLine("开发环境: .NET 8.0 + VS2022");
            Console.WriteLine();

            if (args.Length == 0)
            {
                ShowUsage();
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
        }
        
        /// <summary>
        /// 配置依赖注入服务
        /// </summary>
        private static void ConfigureServices()
        {
            var services = new ServiceCollection();
            
            // 注册核心服务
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
            Console.WriteLine("  JSDecryptor <URL>            从URL收集并解密资源");
            Console.WriteLine("  JSDecryptor -f <文件路径>     处理本地文件");
            Console.WriteLine("  JSDecryptor -e <加密内容>     直接解密内容");
            Console.WriteLine("  JSDecryptor -i               进入交互模式");
            Console.WriteLine("  JSDecryptor -b               运行性能基准测试");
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
        static async Task ProcessCollectedResources(CollectionResult collectionResult)
        {
            // 创建输出目录
            var outputDir = $"Output_{DateTime.Now:yyyyMMdd_HHmmss}";
            Directory.CreateDirectory(outputDir);

            // 处理内嵌脚本
            for (int i = 0; i < collectionResult.EmbeddedScripts.Count; i++)
            {
                var script = collectionResult.EmbeddedScripts[i];
                await ProcessAndSaveScript(script, Path.Combine(outputDir, $"embedded_script_{i + 1}.js"), "内嵌脚本");
            }

            // 处理外部脚本
            for (int i = 0; i < collectionResult.ExternalScripts.Count; i++)
            {
                var script = collectionResult.ExternalScripts[i];
                var fileName = Path.GetFileName(script.Url) ?? $"external_script_{i + 1}.js";
                await ProcessAndSaveScript(script.Content, Path.Combine(outputDir, fileName), $"外部脚本: {script.Url}");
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
        /// 处理并保存脚本
        /// </summary>
        static async Task ProcessAndSaveScript(string content, string filePath, string description)
        {
            Console.WriteLine($"处理 {description}...");

            var result = _decryptionService!.AutoDecrypt(content);
            
            if (result.Success)
            {
                await File.WriteAllTextAsync(filePath, result.DecryptedContent);
                Console.WriteLine($"  ✓ 解密成功: {result.EncryptionType} -> {result.DecryptionMethod}");
                Console.WriteLine($"  ✓ 已保存到: {filePath}");
            }
            else
            {
                // 如果解密失败，保存原始内容
                await File.WriteAllTextAsync(filePath, content);
                Console.WriteLine($"  ⚠ 解密失败，保存原始内容: {result.ErrorMessage}");
            }
        }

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
                
                await File.WriteAllTextAsync(filePath, beautified);
                Console.WriteLine($"  ✓ JSON已美化保存: {filePath}");
            }
            catch
            {
                // 如果JSON解析失败，保存原始内容
                await File.WriteAllTextAsync(filePath, content);
                Console.WriteLine($"  ⚠ JSON解析失败，保存原始内容: {filePath}");
            }
        }

        /// <summary>
        /// 处理命令行参数
        /// </summary>
        static async Task ProcessCommandLineArgs(string[] args)
        {
            try
            {
                if (args[0].StartsWith("http://") || args[0].StartsWith("https://"))
                {
                    await ProcessUrl(args[0]);
                }
                else if (args[0] == "-f" && args.Length > 1)
                {
                    await ProcessFile(args[1]);
                }
                else if (args[0] == "-e" && args.Length > 1)
                {
                    await ProcessContent(args[1]);
                }
                else
                {
                    Console.WriteLine("无效的参数。");
                    ShowUsage();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"处理过程中发生错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 处理URL
        /// </summary>
        static async Task ProcessUrl(string url)
        {
            Console.WriteLine($"处理URL: {url}");
            var collectionResult = await _resourceCollector!.CollectFromUrlAsync(url);
            await ProcessCollectedResources(collectionResult);
        }

        /// <summary>
        /// 处理文件
        /// </summary>
        static async Task ProcessFile(string filePath)
        {
            if (!File.Exists(filePath))
            {
                Console.WriteLine($"文件不存在: {filePath}");
                return;
            }

            var content = await File.ReadAllTextAsync(filePath);
            await ProcessContent(content, filePath);
        }

        /// <summary>
        /// 处理内容
        /// </summary>
        static async Task ProcessContent(string content, string sourceInfo = "直接输入")
        {
            await Task.Run(() =>
            {
                Console.WriteLine($"处理内容 ({sourceInfo})...");
                var result = _decryptionService!.AutoDecrypt(content);

                if (result.Success)
                {
                    Console.WriteLine($"解密成功:");
                    Console.WriteLine($"  加密类型: {result.EncryptionType}");
                    Console.WriteLine($"  解密方法: {result.DecryptionMethod}");
                    Console.WriteLine($"  耗时: {result.ElapsedTime}ms");
                    Console.WriteLine();
                    Console.WriteLine("解密内容:");
                    Console.WriteLine("=== 开始 ===");
                    Console.WriteLine(result.DecryptedContent);
                    Console.WriteLine("=== 结束 ===");
                }
                else
                {
                    Console.WriteLine($"解密失败: {result.ErrorMessage}");
                }
            });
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
    }
}