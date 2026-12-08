using JSDecryptor.Security;

namespace JSDecryptor.Core;

/// <summary>
/// 安全门面的输出目录准备：显式目录先校验，未提供时切换到非系统盘的安全工作空间。
/// URL、文件、内存内容三条入口原先各写了一遍，规则容易走偏。
/// </summary>
internal static class ProcessingDirectoryGuard
{
    public static bool TryPrepare(
        string? outputDirectory,
        FileSystemSecurityManager fileSecurity,
        string workspacePrefix,
        out string resolvedDirectory,
        out string errorMessage)
    {
        ArgumentNullException.ThrowIfNull(fileSecurity);

        if (string.IsNullOrEmpty(outputDirectory))
        {
            resolvedDirectory = fileSecurity.CreateSecureWorkspace(
                $"{workspacePrefix}_{DateTime.Now:yyyyMMdd_HHmmss}");
            errorMessage = string.Empty;
            return true;
        }

        var validation = InputValidator.ValidateDirectoryPath(outputDirectory, true);
        if (!validation.IsValid)
        {
            resolvedDirectory = string.Empty;
            errorMessage = $"输出目录验证失败: {string.Join("; ", validation.Errors)}";
            return false;
        }

        resolvedDirectory = validation.NormalizedValue;
        errorMessage = string.Empty;
        return true;
    }
}
