using JSDecryptor.Core;
using JSDecryptor.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JSDecryptor.TestExample;

// 安全使用示例
class SecureUsageExample
{
    public static async Task Run()
    {
        // 创建安全核心
        using var secureCore = new SecureApplicationCore();

        try
        {
            // 1. 安全地处理URL
            Console.WriteLine("🔒 安全URL处理示例");
            var urlResult = await secureCore.ProcessUrlSecurelyAsync("https://example.com");

            if (urlResult.Success)
            {
                Console.WriteLine($"✅ URL处理成功");
                Console.WriteLine($"   输出目录: {urlResult.OutputDirectory}");
                Console.WriteLine($"   处理时间: {urlResult.ProcessingTime.TotalSeconds:F2}秒");
            }
            else
            {
                Console.WriteLine($"❌ URL处理失败: {urlResult.ErrorMessage}");
                if (!string.IsNullOrEmpty(urlResult.ErrorId))
                {
                    Console.WriteLine($"   错误ID: {urlResult.ErrorId}");
                }
            }

            // 2. 安全地添加密钥
            Console.WriteLine("\n🔑 密钥管理示例");
            var randomKey = SecureApplicationCore.GenerateRandomKey();
            secureCore.AddKeyForUrl("https://secure-example.com", randomKey);
            Console.WriteLine($"✅ 已为URL添加随机密钥");

            // 3. 安全地处理文件
            Console.WriteLine("\n📁 安全文件处理示例");
            var fileResult = await secureCore.ProcessFileSecurelyAsync("encrypted.js");

            if (fileResult.Success)
            {
                Console.WriteLine($"✅ 文件处理成功");
                Console.WriteLine($"   输出目录: {fileResult.OutputDirectory}");
            }

            // 4. 获取安全审计信息
            Console.WriteLine("\n📊 安全审计信息");
            var auditInfo = secureCore.GetSecurityAuditInfo();
            Console.WriteLine(auditInfo.ToString());

        }
        catch (SecurityException ex)
        {
            Console.WriteLine($"🔐 安全异常: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"💥 未预期错误: {InputValidator.GetSafeErrorMessage(ex)}");
        }
    }
}
