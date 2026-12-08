using System.IO.Compression;
using System.Text;
using JSDecryptor.Core;
using JSDecryptor.Crypto;
using JSDecryptor.Deobfuscation;
using JSDecryptor.Utils;
using Xunit;

namespace JSDecryptor.Tests;

/// <summary>
/// 核心链路回归测试。
/// 这些用例对应修复过的 P0 缺陷，防止再次退化为“能编译但主流程不可用”。
/// </summary>
public class CoreRegressionTests
{
    [Fact]
    public void AutoDecrypt_PlainJavaScript_DoesNotThrow()
    {
        var service = new DecryptionService();
        const string code = "var a=1;console.log(a);";

        var result = service.AutoDecrypt(code);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(code, result.DecryptedContent);
    }

    [Fact]
    public void AutoDecrypt_EmptyContent_Fails()
    {
        var result = new DecryptionService().AutoDecrypt("   ");

        Assert.False(result.Success);
    }

    [Fact]
    public void AutoDecrypt_EncryptVariableName_TreatedAsPlainText()
    {
        // "encrypt" 只是普通变量名，不该被当成 AES 密文。
        const string code = "var encrypt = 1;";

        var result = new DecryptionService().AutoDecrypt(code);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(code, result.DecryptedContent);
        Assert.DoesNotContain("AES", result.DecryptionMethod);
    }

    [Fact]
    public void AutoDecrypt_RsaKeywordWithoutImplementation_KeepsOriginalAndMarksMethod()
    {
        const string code = "var RSA = 1;";

        var result = new DecryptionService().AutoDecrypt(code);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(code, result.DecryptedContent);
        Assert.Contains("不支持", result.DecryptionMethod);
    }

    [Fact]
    public void AutoDecrypt_EvalWithFunction_IsNotTruncatedAtFirstParen()
    {
        // 旧实现 eval\(([^)]+)\) 会截成 "eval(function(){return 1)" 这种残缺代码。
        const string code = "eval(function(){return 1})";

        var result = new DecryptionService().AutoDecrypt(code);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.DoesNotContain("return 1)", result.DecryptedContent);
    }

    [Fact]
    public void AutoDecrypt_Base64PrintableText_Decodes()
    {
        var service = new DecryptionService();
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes("Hello World!"));

        var result = service.AutoDecrypt(encoded);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("Hello World!", result.DecryptedContent);
        Assert.Contains("Base64", result.DecryptionMethod);
    }

    [Fact]
    public void AutoDecrypt_RawDeflate_IsDetectedAndDecompressed()
    {
        var payload = Encoding.UTF8.GetBytes("var a=1;");
        using var output = new MemoryStream();
        using (var deflate = new DeflateStream(output, CompressionMode.Compress, leaveOpen: true))
        {
            deflate.Write(payload, 0, payload.Length);
        }

        // 真实文件是按字节读入的，这里用 Latin1 模拟同样的 1:1 字节映射。
        var content = Encoding.Latin1.GetString(output.ToArray());

        var result = new DecryptionService().AutoDecrypt(content);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("var a=1;", result.DecryptedContent);
        Assert.Contains("Deflate", result.DecryptionMethod);
    }

    [Fact]
    public void AutoDecrypt_BinaryBytes_FailsInsteadOfReturningGarbage()
    {
        // PNG 头 + 控制字节：不能以 Success=true 把乱码当解密结果返回。
        var content = Encoding.Latin1.GetString([0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x02]);

        var result = new DecryptionService().AutoDecrypt(content);

        Assert.False(result.Success);
    }

    [Fact]
    public void AutoDecrypt_Utf8Bom_IsIgnored()
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes("Hello World!"));

        var result = new DecryptionService().AutoDecrypt("\uFEFF" + encoded);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("Hello World!", result.DecryptedContent);
    }

    [Fact]
    public void AutoDecrypt_Base64WrappedJavaScript_UsesDecodedContent()
    {
        var service = new DecryptionService();
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes("var a=1;"));

        var result = service.AutoDecrypt(encoded);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var a=1;", result.DecryptedContent);
        Assert.Contains("Base64", result.DecryptionMethod);
    }

    [Fact]
    public void AutoDecrypt_OrdinaryWord_IsNotTreatedAsBase64()
    {
        var service = new DecryptionService();

        var result = service.AutoDecrypt("test");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("test", result.DecryptedContent);
        Assert.Equal("AutoDetection", result.DecryptionMethod);
    }

    [Fact]
    public void AdvancedDeobfuscator_ArrayDefinition_IsRemovedWithoutLeavingReferences()
    {
        var deobfuscator = new AdvancedDeobfuscator();
        const string code = "var _0xabc=['hello','world'];console.log(_0xabc[0]);";

        var result = deobfuscator.Deobfuscate(code);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.DoesNotContain("var _0xabc", result.Code);
        Assert.Contains("'hello'", result.Code);
    }

    [Fact]
    public void AdvancedDeobfuscator_UnreachableCode_DoesNotEmitPlaceholder()
    {
        var deobfuscator = new AdvancedDeobfuscator();
        const string code = "function f(){return 1;var x=2;}";

        var result = deobfuscator.Deobfuscate(code);

        Assert.DoesNotContain("$3", result.Code);
    }

    [Fact]
    public void AdvancedDeobfuscator_UnpacksDeanEdwardsPacker()
    {
        // 最小可运行的 packer 外壳：payload 中的 0/1/2/3 按字典还原为 var/alert/hello/world。
        const string packed =
            "eval(function(p,a,c,k,e,d){e=function(c){return c};return p}('0 1=2;1(\"3\");',4,4,'var|alert|hello|world'.split('|'),0,{}))";

        var result = new AdvancedDeobfuscator().Deobfuscate(packed);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("Packer 解包", result.AppliedTechniques);
        Assert.Contains("alert", result.Code);
    }

    [Fact]
    public void AdvancedDeobfuscator_KeepsParameterizedFunctionsIntact()
    {
        var deobfuscator = new AdvancedDeobfuscator();
        const string code = "function add(a,b){return a+b;}var c=add(1,2);console.log(c);";

        var result = deobfuscator.Deobfuscate(code);

        Assert.Contains("function add", result.Code);
        Assert.Contains("add(1,2)", result.Code);
    }

    [Fact]
    public async Task EnhancedBatch_WritesProcessedFiles()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"batch_test_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            Directory.CreateDirectory(source);
            await File.WriteAllTextAsync(Path.Combine(source, "a.js"), "var a=1;");

            using var core = new EnhancedApplicationCore();
            var result = await core.ProcessDirectoryOptimizedAsync(source, output);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.True(File.Exists(Path.Combine(output, "a.js")), "批量处理没有写出处理后的脚本");
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task EnhancedBatch_DuplicateContent_KeepsBothOutputFiles()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"dup_batch_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            // 两个文件内容相同：缓存会命中同一个对象，不能因此把 FilePath 互相覆盖。
            Directory.CreateDirectory(Path.Combine(source, "a"));
            Directory.CreateDirectory(Path.Combine(source, "b"));
            await File.WriteAllTextAsync(Path.Combine(source, "a", "same.js"), "var same=1;");
            await File.WriteAllTextAsync(Path.Combine(source, "b", "same.js"), "var same=1;");

            using var core = new EnhancedApplicationCore();
            var result = await core.ProcessDirectoryOptimizedAsync(source, output);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.True(File.Exists(Path.Combine(output, "a", "same.js")), "子目录 a 的产物丢失");
            Assert.True(File.Exists(Path.Combine(output, "b", "same.js")), "子目录 b 的产物丢失");
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task EnhancedBatch_RetainContentsFalse_WritesFilesAndReleasesBuffers()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"lean_batch_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            Directory.CreateDirectory(Path.Combine(source, "sub"));
            await File.WriteAllTextAsync(Path.Combine(source, "sub", "a.js"), "var a=1;");

            using var core = new EnhancedApplicationCore();
            var result = await core.ProcessDirectoryOptimizedAsync(source, output, retainContents: false);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.True(File.Exists(Path.Combine(output, "sub", "a.js")), "流式落盘没有保留子目录结构");
            Assert.True(new FileInfo(Path.Combine(output, "sub", "a.js")).Length > 0);

            Assert.All(result.ProcessedFiles.Where(f => f.Success), f =>
            {
                Assert.Empty(f.FinalContent);
                Assert.Empty(f.OriginalContent);
            });
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ApplicationCore_ProcessDirectory_ParallelReportsEveryFile()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"parallel_batch_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            Directory.CreateDirectory(source);
            for (var i = 0; i < 12; i++)
            {
                await File.WriteAllTextAsync(Path.Combine(source, $"f{i}.js"), $"var a{i}={i};");
            }

            var core = new ApplicationCore();
            var result = await core.ProcessDirectoryAsync(
                source, output, maxDegreeOfParallelism: 4);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.Equal(12, result.ProcessedFiles.Count);
            Assert.All(result.ProcessedFiles, f => Assert.True(f.Success, f.ErrorMessage));
            Assert.Equal(12, Directory.GetFiles(output, "*.js", SearchOption.AllDirectories).Length);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ApplicationCore_ProcessDirectory_EmptyDirectoryIsNotSuccess()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"empty_batch_{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(root);

            var core = new ApplicationCore();
            var result = await core.ProcessDirectoryAsync(root);

            Assert.False(result.Success);
            Assert.Contains("没有", result.ErrorMessage);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ApplicationCore_ProcessDirectory_RetainContentsFalse_WritesFilesAndReleasesBuffers()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"plain_lean_batch_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            Directory.CreateDirectory(Path.Combine(source, "sub"));
            await File.WriteAllTextAsync(Path.Combine(source, "sub", "a.js"), "var a=1;");
            // 二进制文件会进入失败分支，验证失败项也会把原文件复制到输出目录。
            await File.WriteAllBytesAsync(Path.Combine(source, "bad.js"), new byte[64]);

            var core = new ApplicationCore();
            var result = await core.ProcessDirectoryAsync(
                source, output, maxDegreeOfParallelism: 2, retainContents: false);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.True(File.Exists(Path.Combine(output, "sub", "a.js")), "流式落盘没有保留子目录结构");
            Assert.True(File.Exists(Path.Combine(output, "bad.js")), "失败项没有复制原始文件");
            Assert.True(File.Exists(Path.Combine(output, "batch_processing_report.txt")));

            Assert.All(result.ProcessedFiles.Where(f => f.Success), f =>
            {
                Assert.Empty(f.FinalContent);
                Assert.Empty(f.OriginalContent);
            });
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ApplicationCore_ProcessDirectory_CanceledTokenStopsBatch()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"cancel_batch_{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(root);
            await File.WriteAllTextAsync(Path.Combine(root, "a.js"), "var a=1;");
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var core = new ApplicationCore();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => core.ProcessDirectoryAsync(root, cancellationToken: cts.Token));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task EnhancedBatch_CanceledTokenStopsBeforeProcessing()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"cancel_enhanced_{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(root);
            await File.WriteAllTextAsync(Path.Combine(root, "a.js"), "var a=1;");
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            using var core = new EnhancedApplicationCore();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => core.ProcessDirectoryOptimizedAsync(root, cancellationToken: cts.Token));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ApplicationCore_ProcessDirectory_PreservesRelativePaths()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"plain_batch_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            Directory.CreateDirectory(Path.Combine(source, "sub"));
            await File.WriteAllTextAsync(Path.Combine(source, "sub", "a.js"), "var a=1;");

            var core = new ApplicationCore();
            var result = await core.ProcessDirectoryAsync(source, output);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.True(File.Exists(Path.Combine(output, "sub", "a.js")),
                "ApplicationCore 批量输出没有保留相对目录结构");
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ApplicationCore_ProcessDirectory_IgnoresOutputDirectoryOnRerun()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"rerun_batch_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(source, "out");

        try
        {
            Directory.CreateDirectory(source);
            await File.WriteAllTextAsync(Path.Combine(source, "a.js"), "var a=1;");

            var core = new ApplicationCore();
            var first = await core.ProcessDirectoryAsync(source, output);
            Assert.True(first.Success, first.ErrorMessage);

            // 输出目录在输入目录内：第二次运行不能再把 out/a.js 当成输入。
            var second = await core.ProcessDirectoryAsync(source, output);
            Assert.True(second.Success, second.ErrorMessage);
            Assert.Single(second.ProcessedFiles);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task EnhancedBatch_GZipScriptFile_IsDecompressed()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"gzip_batch_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            Directory.CreateDirectory(source);
            var plain = Encoding.UTF8.GetBytes("var a=1;console.log(a);");
            using (var buffer = new MemoryStream())
            {
                using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
                    gzip.Write(plain, 0, plain.Length);
                await File.WriteAllBytesAsync(Path.Combine(source, "a.js"), buffer.ToArray());
            }

            using var core = new EnhancedApplicationCore();
            var result = await core.ProcessDirectoryOptimizedAsync(source, output);

            Assert.True(result.Success, result.ErrorMessage);
            var saved = await File.ReadAllTextAsync(Path.Combine(output, "a.js"));
            Assert.Contains("console.log", saved);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ApplicationCore_ProcessScriptAsync_ForwardsPassphrase()
    {        // CryptoJS OpenSSL 密文，口令 secret；库层 API 也要能透传口令，而不是只有 CLI 的 -k 生效
        const string cipher = "U2FsdGVkX1+q4SLEg5AjED8ipckXWRm7lLIIP3Qh5D9jEVXboDO7MAM2j4rzgyPT";
        var core = new ApplicationCore();

        var withKey = await core.ProcessScriptAsync(cipher, "test", "secret");
        Assert.True(withKey.Success, withKey.ErrorMessage);
        Assert.Contains("console.log", withKey.FinalContent);

        var withoutKey = await core.ProcessScriptAsync(cipher, "test");
        Assert.False(withoutKey.Success, "没有口令时不应把未解密的密文当成成功结果");
    }

    [Fact]
    public async Task ApplicationCore_LowScore_DoesNotRunAdvancedByDefault()
    {
        const string code = "function f(){var unused=1;console.log('kept');}f();";
        var core = new ApplicationCore();

        var processed = await core.ProcessScriptAsync(code, "test");

        Assert.True(processed.Success, processed.ErrorMessage);
        Assert.False(processed.AdvancedDeobfuscationApplied);
        Assert.Contains("var unused", processed.FinalContent);
    }

    [Fact]
    public async Task ApplicationCore_ForceDeobfuscation_RunsAdvancedOnLowScore()
    {
        const string code = "function f(){var unused=1;console.log('kept');}f();";
        var core = new ApplicationCore();

        var processed = await core.ProcessScriptAsync(
            code, "test", forceDeobfuscation: true);

        Assert.True(processed.Success, processed.ErrorMessage);
        Assert.True(processed.AdvancedDeobfuscationApplied);
        Assert.DoesNotContain("var unused", processed.FinalContent);
    }
}

public class FileNameSafetyTests
{
    [Theory]
    [InlineData("https://cdn.example.com/js/app.js?v=1", "app.js")]
    [InlineData("https://cdn.example.com/js/app.js#fragment", "app.js")]
    public void GetSafeFileName_RemovesUrlQueryAndFragment(string input, string expected)
    {
        Assert.Equal(expected, FileHelper.GetSafeFileName(input));
    }

    [Fact]
    public void GetSafeFileName_HandlesWindowsReservedName()
    {
        var result = FileHelper.GetSafeFileName("CON");

        Assert.NotEqual("CON", result);
        Assert.StartsWith("_", result);
    }

    [Fact]
    public void GetSafeFileName_ReplacesInvalidCharacters()
    {
        var result = FileHelper.GetSafeFileName("a<b>.js");

        Assert.DoesNotContain('<', result);
        Assert.DoesNotContain('>', result);
        Assert.EndsWith(".js", result);
    }

    [Fact]
    public void JsDeobfuscator_RemovesUnusedLiteralVariable()
    {
        var output = new JsDeobfuscator().Deobfuscate("var unused=1;var used=2;console.log(used);");

        Assert.DoesNotContain("unused", output);
        Assert.Contains("used", output);
    }

    [Fact]
    public void JsDeobfuscator_KeepsUnusedVariableWithSideEffect()
    {
        // 原实现会删掉整个 var x=sideEffect();，丢掉函数调用的副作用。
        var output = new JsDeobfuscator().Deobfuscate("var x=sideEffect();var used=2;console.log(used);");

        Assert.Contains("sideEffect()", output);
        Assert.Contains("x", output);
    }

    [Fact]
    public void JsDeobfuscator_DoesNotCountPropertyOrStringAsUsage()
    {
        // obj.x 和字符串里的 x 不应算作变量 x 的使用，否则未使用变量永远删不掉。
        var output = new JsDeobfuscator().Deobfuscate("var x=1;obj.x=2;var s=\"x\";console.log(s);");

        Assert.DoesNotContain("var x=1", output);
    }

    [Fact]
    public void JsDeobfuscator_CountsTemplateExpressionAsUsage()
    {
        // 旧文本统计把整个模板字符串当字符串，${x} 里的 x 不算引用，声明会被误删。
        var output = new JsDeobfuscator().Deobfuscate("var x=1;console.log(`${x}`);");

        Assert.Contains("var x=1", output);
        Assert.Contains("${x}", output);
    }

    [Fact]
    public void HandleJSObfuscation_PreservesQuoteEscape()
    {
        var output = DecryptionService.HandleJSObfuscation(
            "var s=\"\\x22\";console.log(s);");

        Assert.Contains(@"\x22", output);
    }

    [Fact]
    public void HandleJSObfuscation_KeepsIndirectEvalCall()
    {
        var output = DecryptionService.HandleJSObfuscation("window.eval(fn);");

        Assert.Contains("window.eval(fn)", output);
    }

    [Fact]
    public void HandleJSObfuscation_DoesNotInlineEvalAsIfConsequent()
    {
        var output = DecryptionService.HandleJSObfuscation("if(x)eval(\"a();b();\");");

        Assert.Contains("eval", output);
    }

    [Fact]
    public void JsDeobfuscator_DoesNotCountObjectKeyAsUsage()
    {
        var output = new JsDeobfuscator().Deobfuscate("var x=1;var o={x:2};console.log(o);");

        Assert.DoesNotContain("var x=1", output);
        Assert.Contains("{x:2}", output);
    }

    [Fact]
    public void JsDeobfuscator_DecodesRealHexEscape()
    {
        var output = new JsDeobfuscator(new DeobfuscationConfig { EnableDeadCodeRemoval = false })
            .Deobfuscate("var s=\"\\x41\";");

        Assert.Contains("\"A\"", output);
    }

    [Fact]
    public void JsDeobfuscator_LeavesEscapedBackslashAlone()
    {
        // "\\x41" 是字面反斜杠 + x41，不是转义序列，不能被还原成 "A"。
        var output = new JsDeobfuscator(new DeobfuscationConfig { EnableDeadCodeRemoval = false })
            .Deobfuscate("var s=\"\\\\x41\";");

        Assert.Contains("\\\\x41", output);
    }

    [Fact]
    public void JsDeobfuscator_DoesNotStripIndirectEvalCall()
    {
        // 旧正则把 window.eval(fn) 改成 fn，调用被整段丢掉。
        var config = new DeobfuscationConfig
        {
            EnableStringDecryption = false,
            EnableEvalReplacement = true,
            EnableControlFlowFlattening = false,
            EnableDeadCodeRemoval = false,
            EnableRegexDecryption = false,
            EnableBasicDeobfuscation = false
        };

        const string code = "window.eval(fn);";

        Assert.Equal(code, new JsDeobfuscator(config).Deobfuscate(code));
    }

    [Fact]
    public void JsDeobfuscator_DoesNotDecodeQuoteOrBackslashEscapes()
    {
        // \x22 / \u0027 / \x5C 直接还原会破坏字符串边界或转义语义，必须保留原样。
        var config = new DeobfuscationConfig
        {
            EnableStringDecryption = true,
            EnableEvalReplacement = false,
            EnableControlFlowFlattening = false,
            EnableDeadCodeRemoval = false,
            EnableRegexDecryption = false,
            EnableBasicDeobfuscation = false
        };

        var output = new JsDeobfuscator(config)
            .Deobfuscate("var a=\"\\x22\";var b='\\u0027';var c=\"\\x5C\";");

        Assert.Contains(@"\x22", output);
        Assert.Contains(@"\u0027", output);
        Assert.Contains(@"\x5C", output);
    }

    [Fact]
    public void JsDeobfuscator_DoesNotTouchEscapeInsideRegexLiteral()
    {
        // 正则里的 \x2F 还原成 / 会直接破坏字面量分隔符。
        var output = new JsDeobfuscator(new DeobfuscationConfig { EnableDeadCodeRemoval = false })
            .Deobfuscate("var r=/\\x2F/;var s=\"\\x41\";console.log(r,s);");

        Assert.Contains(@"/\x2F/", output);
        Assert.Contains("\"A\"", output);
    }
}
