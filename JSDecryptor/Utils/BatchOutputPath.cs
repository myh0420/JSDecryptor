namespace JSDecryptor.Utils;

/// <summary>
/// 批量输出路径的统一构造规则：保留输入目录结构、阻止路径逃逸、去掉 .gz 后缀、同名自动编号。
/// ApplicationCore 与 EnhancedApplicationCore 必须使用同一套规则，否则同一批文件在两个门面下的产物布局会不同。
/// </summary>
public static class BatchOutputPath
{
    /// <summary>
    /// 计算一个批量结果的输出路径。
    /// </summary>
    /// <param name="outputDirectory">输出根目录</param>
    /// <param name="sourceDirectory">输入根目录，用于还原相对结构</param>
    /// <param name="filePath">输入文件完整路径；为空时使用 output_{index}.js</param>
    /// <param name="index">序号，仅用于缺省文件名</param>
    /// <param name="usedPaths">已占用的输出路径集合，用于同名去重；调用方需保证并发安全</param>
    public static string Build(
        string outputDirectory,
        string? sourceDirectory,
        string? filePath,
        int index,
        HashSet<string> usedPaths)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentNullException.ThrowIfNull(usedPaths);

        var relative = BuildRelativePath(sourceDirectory, filePath, index);

        // GZip 包装的脚本解出来是纯 JS，继续用 .gz 会让人以为输出仍是压缩包。
        if (relative.Length > 3 && relative.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            relative = relative[..^3];
        }

        var safeRelative = string.Join(
            Path.DirectorySeparatorChar,
            relative
                .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
                .Select(segment => segment is "." or ".." ? "_" : FileHelper.GetSafeFileName(segment)));

        var candidate = Path.Combine(outputDirectory, safeRelative);
        if (usedPaths.Add(candidate))
        {
            return candidate;
        }

        // 同一目录下 app.js 与 app.js.gz 会算出同一个名字，必须编号而不是互相覆盖。
        var directory = Path.GetDirectoryName(candidate) ?? outputDirectory;
        var name = Path.GetFileNameWithoutExtension(candidate);
        var extension = Path.GetExtension(candidate);
        var counter = 2;

        string unique;
        do
        {
            unique = Path.Combine(directory, $"{name}_{counter++}{extension}");
        }
        while (!usedPaths.Add(unique));

        return unique;
    }

    private static string BuildRelativePath(string? sourceDirectory, string? filePath, int index)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return $"output_{index}.js";
        }

        var relative = string.IsNullOrWhiteSpace(sourceDirectory)
            ? Path.GetFileName(filePath)
            : Path.GetRelativePath(sourceDirectory, filePath);

        // 输入根目录之外的文件只取文件名，不能让相对路径带出输出目录。
        if (Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal))
        {
            relative = Path.GetFileName(filePath);
        }

        return relative;
    }
}
