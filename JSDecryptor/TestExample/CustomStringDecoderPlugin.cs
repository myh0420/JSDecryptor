using JSDecryptor.Core;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.TestExample;
// 自定义插件示例
public class CustomStringDecoderPlugin : IJsDecryptorPlugin
{
    public string Name => "自定义字符串解码器";
    public string Version => "1.0.0";
    public string Description => "处理特定格式的字符串编码";

    public bool CanHandle(string content)
    {
        // 检测自定义编码模式
        return content.Contains("myCustomEncoding:") || 
               content.Contains("decodeSpecialString");
    }

    public PluginResult Process(string content, PluginContext context)
    {
        var result = new PluginResult();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            // 自定义解码逻辑
            var decodedContent = DecodeCustomStrings(content);
            
            result.ProcessedContent = decodedContent;
            result.Success = true;
            result.Metadata["DecodedStrings"] = CountDecodedStrings(content, decodedContent);
            result.Metadata["CustomProcessing"] = "应用了自定义解码算法";
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = $"自定义解码失败: {ex.Message}";
        }

        stopwatch.Stop();
        result.ProcessingTime = stopwatch.Elapsed;

        return result;
    }

    private static string DecodeCustomStrings(string content)
    {
        // 实现自定义解码逻辑
        var result = content;
        
        // 示例：解码 base64 编码的字符串
        var base64Pattern = @"myCustomEncoding:([A-Za-z0-9+/=]+)";
        result = Regex.Replace(result, base64Pattern, match =>
        {
            try
            {
                var base64Data = match.Groups[1].Value;
                var decodedBytes = Convert.FromBase64String(base64Data);
                return Encoding.UTF8.GetString(decodedBytes);
            }
            catch
            {
                return match.Value; // 解码失败返回原值
            }
        });

        return result;
    }

    private static int CountDecodedStrings(string original, string processed)
    {
        var originalMatches = Regex.Matches(original, @"myCustomEncoding:");
        var processedMatches = Regex.Matches(processed, @"myCustomEncoding:");
        return originalMatches.Count - processedMatches.Count;
    }
}

// 使用自定义插件
class CustomPluginDemo
{
    public static void Run()
    {
        var core = new EnhancedApplicationCore();
        
        // 注册自定义插件
        core.RegisterPlugin(new CustomStringDecoderPlugin());
        
        // 处理包含自定义编码的内容
        var customContent = @"
            var secret = myCustomEncoding:VGhpcyBpcyBhIHNlY3JldCBtZXNzYWdl;
            function decodeSpecialString(str) { return atob(str); }
        ";
        
        var context = new PluginContext();
        var result = core.ProcessContent(customContent, context);
        
        Console.WriteLine($"应用插件: {string.Join(", ", result.SuccessfulPlugins)}");
    }
}