using Acornima;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 Acornima 的 JavaScript 语法校验。
/// 用于在正则级变换后确认结果仍是合法脚本；失败时调用方回滚原文。
/// </summary>
internal static class JsAstValidator
{
    public static bool IsValid(string code, out string? error)
    {
        // 空脚本是合法程序；删除死代码后可能只剩空白，不能因此判为解析失败。
        if (string.IsNullOrWhiteSpace(code))
        {
            error = null;
            return true;
        }

        var parser = new Parser();

        try
        {
            parser.ParseScript(code);
            error = null;
            return true;
        }
        catch (ParseErrorException ex)
        {
            error = ex.Message;
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
