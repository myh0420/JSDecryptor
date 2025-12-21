using System.Text.RegularExpressions;

namespace JSDecryptor.Deobfuscation
{
    public partial class TestRegex
    {
        // 正确的GeneratedRegex属性写法示例
        [GeneratedRegex(@"^(\d+|""[^""]*""|'[^']*'|true|false|null)$")]
        private static partial Regex SimpleConstantRegex();
        
        [GeneratedRegex(@"""(?:\\.|[^""\\])*""")]
        private static partial Regex DoubleQuoteStringRegex();
    }
}