using System.Text;
using System.Text.RegularExpressions;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 的保守变量重命名。
///
/// 只重命名函数内部的短名 `var`（不碰全局变量、let/const、参数），并且必须同时满足：
/// 1. 该名字在所属函数作用域里只声明一次，任何嵌套作用域都没有同名声明（无遮蔽）；
/// 2. 函数体内每一次该名字的词法出现都能对应到一个普通标识符节点，
///    即没有把它当作属性名（obj.a）、对象键（{a:1} / {a}）、标签（a:）使用；
/// 3. 新名字在整段脚本里没有出现过，且不是保留字；
/// 4. 能从初始化表达式推断出语义（element / xhr / text / items 等），否则不改。
/// 任一条不满足就跳过。修改后重新解析，解析失败整体回滚。
/// </summary>
internal static class AstVariableRenamer
{
    private static readonly Regex DynamicScopePattern = new(
        @"(?:\beval\s*\(|\bwith\s*\(|\bnew\s+Function\s*\()",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly HashSet<string> ReservedWords = new(StringComparer.Ordinal)
    {
        "var", "let", "const", "function", "return", "if", "else", "for", "while", "do",
        "switch", "case", "break", "continue", "try", "catch", "finally", "throw", "new",
        "delete", "typeof", "instanceof", "in", "of", "void", "this", "null", "true",
        "false", "class", "extends", "super", "static", "yield", "await", "async",
        "import", "export", "default", "with", "debugger", "enum"
    };

    public static string Rename(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return code;

        if (DynamicScopePattern.IsMatch(code))
            return code;

        var tokens = new List<Token>();
        Script script;

        try
        {
            var options = new ParserOptions
            {
                OnToken = (in Token token) => tokens.Add(token)
            };
            script = new Parser(options).ParseScript(code);
        }
        catch
        {
            return code;
        }

        var collector = new Collector();
        collector.Visit(script);

        // 模块、类、with 都会引入额外的名字绑定/私有语义，直接不动。
        if (collector.HasModuleSyntax || collector.HasClass || collector.HasWith ||
            collector.HasMetaProperty || collector.HasEvalIdentifier)
            return code;

        var edits = new List<TextEdit>();
        var usedNames = tokens
            .Where(t => t.Kind == TokenKind.Identifier)
            .Select(t => Slice(code, t))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var scope in collector.Scopes)
        {
            foreach (var declarator in scope.VarDeclarators)
            {
                if (declarator.Id is not Identifier id)
                    continue;

                var name = id.Name;
                if (name.Length > 2 || ReservedWords.Contains(name))
                    continue;

                if (scope.DeclaredNames.Count(n => n == name) != 1)
                    continue;

                // 嵌套函数/块声明了同名变量会遮蔽外层绑定，改外层就会改错。
                if (collector.Scopes.Any(s =>
                        !ReferenceEquals(s, scope) &&
                        s.BodyStart >= scope.BodyStart && s.BodyEnd <= scope.BodyEnd &&
                        s.DeclaredNames.Contains(name)))
                    continue;

                var inferred = InferName(declarator.Init, code);
                if (inferred == null)
                    continue;

                var newName = MakeUnique(inferred, usedNames);

                var candidates = collector.Identifiers
                    .Where(i => i.Name == name &&
                                i.Start >= scope.BodyStart && i.End <= scope.BodyEnd &&
                                !collector.ExcludedStarts.Contains(i.Start))
                    .GroupBy(i => i.Start)
                    .Select(g => g.First())
                    .ToList();

                var tokenMatches = tokens
                    .Where(t => t.Kind == TokenKind.Identifier &&
                                t.Start >= scope.BodyStart && t.End <= scope.BodyEnd &&
                                Slice(code, t) == name)
                    .ToList();

                if (tokenMatches.Count == 0 || candidates.Count != tokenMatches.Count)
                    continue;

                // 每一个词法出现都必须被识别为普通标识符，否则可能是键/标签/简写属性。
                if (tokenMatches.Any(t => !candidates.Any(c => c.Start == t.Start && c.End == t.End)))
                    continue;

                foreach (var identifier in candidates)
                {
                    edits.Add(new TextEdit(identifier.Start, identifier.End, newName));
                }

                usedNames.Add(newName);
            }
        }

        if (edits.Count == 0)
            return code;

        var renamed = ApplyEdits(code, edits);
        return JsAstValidator.IsValid(renamed, out _) ? renamed : code;
    }

    private static string? InferName(Expression? init, string code)
    {
        switch (init)
        {
            case Literal { Value: string }:
                return "text";
            case Literal { Value: bool }:
                return "flag";
            case Literal { Value: int or double or long }:
                return "number";
            case ArrayExpression:
                return "items";
            case ObjectExpression:
                return "options";
            case CallExpression call:
                return InferFromCalleeText(Slice(code, call));
            case NewExpression @new:
                return InferFromCalleeText(Slice(code, @new));
            default:
                return null;
        }
    }

    private static string? InferFromCalleeText(string expressionText)
    {
        var text = expressionText.ToLowerInvariant();

        if (text.Contains("getelementbyid") || text.Contains("queryselector") || text.Contains("createelement"))
            return "element";
        if (text.Contains("xmlhttprequest"))
            return "xhr";
        if (text.Contains("json.parse"))
            return "data";
        if (text.Contains("localstorage") || text.Contains("sessionstorage"))
            return "storage";
        if (text.StartsWith("fetch(", StringComparison.Ordinal))
            return "response";

        return null;
    }

    private static string MakeUnique(string baseName, HashSet<string> usedNames)
    {
        if (!usedNames.Contains(baseName) && !ReservedWords.Contains(baseName))
            return baseName;

        for (var i = 2; i < 100; i++)
        {
            var candidate = $"{baseName}_{i}";
            if (!usedNames.Contains(candidate))
                return candidate;
        }

        return $"{baseName}_{Guid.NewGuid():N}";
    }

    private static string Slice(string code, Node node)
        => code.Substring(node.Start, node.End - node.Start);

    private static string Slice(string code, Token token)
        => code.Substring(token.Start, token.End - token.Start);

    private static string ApplyEdits(string code, IEnumerable<TextEdit> edits)
    {
        var builder = new StringBuilder(code);
        foreach (var edit in edits.OrderByDescending(e => e.Start))
        {
            if (edit.Start < 0 || edit.End > builder.Length || edit.End < edit.Start)
                return code;

            builder.Remove(edit.Start, edit.End - edit.Start);
            builder.Insert(edit.Start, edit.Replacement);
        }

        return builder.ToString();
    }

    private readonly record struct TextEdit(int Start, int End, string Replacement);

    private sealed class ScopeInfo
    {
        public required int BodyStart { get; init; }
        public required int BodyEnd { get; init; }
        public List<string> DeclaredNames { get; } = [];
        public List<VariableDeclarator> VarDeclarators { get; } = [];
    }

    private sealed class Collector : AstVisitor
    {
        private readonly Stack<ScopeInfo> _scopes = new();

        public List<ScopeInfo> Scopes { get; } = [];
        public List<Identifier> Identifiers { get; } = [];
        public HashSet<int> ExcludedStarts { get; } = [];
        public bool HasModuleSyntax { get; private set; }
        public bool HasClass { get; private set; }
        public bool HasWith { get; private set; }
        public bool HasMetaProperty { get; private set; }
        public bool HasEvalIdentifier { get; private set; }

        private ScopeInfo? Current => _scopes.Count == 0 ? null : _scopes.Peek();

        protected override object? VisitFunctionDeclaration(FunctionDeclaration node)
        {
            if (node.Id != null)
                Current?.DeclaredNames.Add(node.Id.Name);

            var scope = CreateScope(node.Params, node.Body);
            Scopes.Add(scope);
            _scopes.Push(scope);
            try
            {
                return base.VisitFunctionDeclaration(node);
            }
            finally
            {
                _scopes.Pop();
            }
        }

        protected override object? VisitFunctionExpression(FunctionExpression node)
        {
            var scope = CreateScope(node.Params, node.Body);
            Scopes.Add(scope);
            _scopes.Push(scope);
            try
            {
                return base.VisitFunctionExpression(node);
            }
            finally
            {
                _scopes.Pop();
            }
        }

        protected override object? VisitArrowFunctionExpression(ArrowFunctionExpression node)
        {
            var scope = CreateScope(node.Params, node.Body);
            Scopes.Add(scope);
            _scopes.Push(scope);
            try
            {
                return base.VisitArrowFunctionExpression(node);
            }
            finally
            {
                _scopes.Pop();
            }
        }

        private static ScopeInfo CreateScope(IEnumerable<Node> parameters, Node body)
        {
            var scope = new ScopeInfo
            {
                BodyStart = body.Start,
                BodyEnd = body.End
            };

            foreach (var param in parameters)
            {
                CollectPatternNames(param, scope.DeclaredNames);
            }

            return scope;
        }

        protected override object? VisitVariableDeclaration(VariableDeclaration node)
        {
            var scope = Current;
            if (scope != null)
            {
                foreach (var declarator in node.Declarations)
                {
                    CollectPatternNames(declarator.Id, scope.DeclaredNames);

                    if (node.Kind == VariableDeclarationKind.Var &&
                        declarator.Id is Identifier &&
                        declarator.Init != null)
                    {
                        scope.VarDeclarators.Add(declarator);
                    }
                }
            }

            return base.VisitVariableDeclaration(node);
        }

        protected override object? VisitCatchClause(CatchClause node)
        {
            Current?.DeclaredNames.AddRange(PatternNames(node.Param));
            return base.VisitCatchClause(node);
        }

        protected override object? VisitIdentifier(Identifier node)
        {
            Identifiers.Add(node);
            if (node.Name == "eval")
                HasEvalIdentifier = true;
            return base.VisitIdentifier(node);
        }

        protected override object? VisitMemberExpression(MemberExpression node)
        {
            if (!node.Computed && node.Property is Identifier property)
                ExcludedStarts.Add(property.Start);
            return base.VisitMemberExpression(node);
        }

        protected override object? VisitObjectProperty(ObjectProperty node)
        {
            if (!node.Computed && node.Key is Identifier key)
                ExcludedStarts.Add(key.Start);
            return base.VisitObjectProperty(node);
        }

        protected override object? VisitAssignmentProperty(AssignmentProperty node)
        {
            if (!node.Computed && node.Key is Identifier key)
                ExcludedStarts.Add(key.Start);
            return base.VisitAssignmentProperty(node);
        }

        protected override object? VisitLabeledStatement(LabeledStatement node)
        {
            ExcludedStarts.Add(node.Label.Start);
            return base.VisitLabeledStatement(node);
        }

        protected override object? VisitBreakStatement(BreakStatement node)
        {
            if (node.Label != null)
                ExcludedStarts.Add(node.Label.Start);
            return base.VisitBreakStatement(node);
        }

        protected override object? VisitContinueStatement(ContinueStatement node)
        {
            if (node.Label != null)
                ExcludedStarts.Add(node.Label.Start);
            return base.VisitContinueStatement(node);
        }

        protected override object? VisitWithStatement(WithStatement node)
        {
            HasWith = true;
            return base.VisitWithStatement(node);
        }

        protected override object? VisitClassDeclaration(ClassDeclaration node)
        {
            HasClass = true;
            return base.VisitClassDeclaration(node);
        }

        protected override object? VisitClassExpression(ClassExpression node)
        {
            HasClass = true;
            return base.VisitClassExpression(node);
        }

        protected override object? VisitMetaProperty(MetaProperty node)
        {
            HasMetaProperty = true;
            return base.VisitMetaProperty(node);
        }

        protected override object? VisitImportDeclaration(ImportDeclaration node)
        {
            HasModuleSyntax = true;
            return base.VisitImportDeclaration(node);
        }

        protected override object? VisitExportNamedDeclaration(ExportNamedDeclaration node)
        {
            HasModuleSyntax = true;
            return base.VisitExportNamedDeclaration(node);
        }

        protected override object? VisitExportDefaultDeclaration(ExportDefaultDeclaration node)
        {
            HasModuleSyntax = true;
            return base.VisitExportDefaultDeclaration(node);
        }

        protected override object? VisitExportAllDeclaration(ExportAllDeclaration node)
        {
            HasModuleSyntax = true;
            return base.VisitExportAllDeclaration(node);
        }

        private static IEnumerable<string> PatternNames(Node? node)
        {
            var names = new List<string>();
            CollectPatternNames(node, names);
            return names;
        }

        private static void CollectPatternNames(Node? node, List<string> names)
        {
            switch (node)
            {
                case Identifier id:
                    names.Add(id.Name);
                    break;
                case ObjectPattern op:
                    foreach (var property in op.Properties)
                    {
                        if (property is Property p)
                            CollectPatternNames(p.Value, names);
                        else
                            CollectPatternNames(property, names);
                    }
                    break;
                case ArrayPattern ap:
                    foreach (var element in ap.Elements)
                        CollectPatternNames(element, names);
                    break;
                case AssignmentPattern ap:
                    CollectPatternNames(ap.Left, names);
                    break;
                case RestElement rest:
                    CollectPatternNames(rest.Argument, names);
                    break;
            }
        }
    }
}
