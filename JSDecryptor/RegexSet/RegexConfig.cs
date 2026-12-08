using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace JSDecryptor.RegexSet;

public partial class RegexConfig
{

    // 负向后视避免把 "\\x41"（字面反斜杠 + x41）当成转义序列还原。
    [GeneratedRegex(@"(?<!\\)\\u([0-9A-Fa-f]{4})")]
    public static partial Regex UnicodeEscapeRegex();
    [GeneratedRegex(@"(?<!\\)\\x([0-9A-Fa-f]{2})")]
    public static partial Regex HexadecimalEscapeRegex();

    [GeneratedRegex(@"\\x[0-9A-Fa-f]{2}")]
    public static partial Regex EscapeSequenceRegex1();
    [GeneratedRegex(@"\\u[0-9A-Fa-f]{4}")]
    public static partial Regex EscapeSequenceRegex2();
    [GeneratedRegex(@"JSON\.parse|fetch|XMLHttpRequest")]
    public static partial Regex PotentialErrorPointsRegex();
    [GeneratedRegex(@"(?<!\\)\\([0-7]{3})")]
    public static partial Regex OctalEscapeRegex();
    [GeneratedRegex(@"function\s+\w+\s*\(")]
    public static partial Regex FunctionRegex();
    [GeneratedRegex(@"function\s+(\w+)\s*\([^)]*\)\s*\{([^}]+)\}", RegexOptions.Singleline, 2000)]
    public static partial Regex FunctionPatternRegex();
    [GeneratedRegex(@"(\w+)\s*\?\s*([^:]+)\s*:\s*([^;]+);", RegexOptions.None, 2000)]
    public static partial Regex TernaryOperationRegex();
    [GeneratedRegex(@";\s*;")]
    public static partial Regex EmptyStatementRegex();
    [GeneratedRegex(@"\{\s*\}")]
    public static partial Regex EmptyCodeBlockRegex();
    [GeneratedRegex(@"\beval\s*\(", RegexOptions.IgnoreCase)]
    public static partial Regex EvalUsageRegex();
    [GeneratedRegex(@"new\s+RegExp\s*\(\s*([^,]+)\s*(,\s*[^)]+)?\s*\)", RegexOptions.None, 2000)]
    public static partial Regex RegExpConstructorRegex();
    [GeneratedRegex(@"\b_0x[0-9a-fA-F]+\b")]
    public static partial Regex LongVariableNameRegex();
    [GeneratedRegex(@"\.split\s*\(\s*['""]\s*['""]\s*\)")]
    public static partial Regex StringSplittingRegex();
    [GeneratedRegex(@"\b(escape|unescape|encodeURI|decodeURI)\b")]
    public static partial Regex EncodingFunctionRegex();
    [GeneratedRegex(@"const\s+\w+\s*=\s*\([^)]*\)\s*=>", RegexOptions.None, 2000)]
    public static partial Regex ConstRegex();
    [GeneratedRegex(@"\/\/[^\n]*|\/\*[\s\S]*?\*\/", RegexOptions.None, 2000)]
    public static partial Regex CommentLineRegex();
    [GeneratedRegex(@"\bif\s*\(")]
    public static partial Regex IfRegex();
    [GeneratedRegex(@"\bfor\s*\(")]
    public static partial Regex ForRegex();
    [GeneratedRegex(@"\bwhile\s*\(")]
    public static partial Regex WhileRegex();
    [GeneratedRegex(@"\bcase\b")]
    public static partial Regex CaseRegex();
    [GeneratedRegex(@"\bcatch\b")]
    public static partial Regex CatchRegex();

    [GeneratedRegex(@"\b&&|\b\|\|")]
    public static partial Regex ANDORRegex();
    [GeneratedRegex(@"\b(?!0\.5|1|2|100|1000\b)\d+(\.\d+)?\b")]
    public static partial Regex MagicNumberRegex();
    [GeneratedRegex(@"(\b\w+\s*=\s*[^;]+;)[\s\S]{1,100}\1", RegexOptions.None, 2000)]
    public static partial Regex DuplicatePatternRegex();
    [GeneratedRegex(@"\b(var|let|const)\s+([a-z]|[0-9]|_)\b")]
    public static partial Regex PoorNamingPatternRegex();
    [GeneratedRegex(@"\bvar\s+(\w+)\s*=[^;]+;(?![^{]*\})", RegexOptions.None, 2000)]
    public static partial Regex GlobalVarPatternRegex();
    [GeneratedRegex(@"[^=]=[^=]")]
    public static partial Regex LooseEqualityPatternRegex();
    [GeneratedRegex(@"try\s*\{[^}]+\}\s*catch\s*\([^)]+\)", RegexOptions.None, 2000)]
    public static partial Regex ErrorHandlingPatternRegex();
}