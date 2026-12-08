using System.Text;
using System.Text.RegularExpressions;
using Acornima;
using Acornima.Ast;

namespace JSDecryptor.Deobfuscation;

/// <summary>
/// 基于 AST 的未使用变量删除。只处理能证明无副作用的最小形态：
/// 1. 声明位于函数内部（默认不碰顶层 var 的全局属性语义）；
/// 2. 单声明符、标识符名字、初始化器是字面量；
/// 3. 该名字在全文中只声明一次，且除声明处外没有任何标识符引用；
/// 4. 不含 eval / with / new Function 这类动态作用域。
/// 任一条不满足就保留。修改后重新解析失败则整体回滚。
/// 显式传入 includeGlobalScope 时也处理顶层 var（基础反混淆使用）；
/// 属性名、对象键、标签名不算引用，模板字符串 ${...} 里的标识符算引用。
/// </summary>
internal static class AstUnusedVariableRemover
{
    private static readonly Regex DynamicScopePattern = new(
        @"(?:\beval\s*\(|\bwith\s*\(|\bnew\s+Function\s*\()",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Remove(string code, bool includeGlobalScope = false)
    {
        if (string.IsNullOrWhiteSpace(code))
            return code;

        if (DynamicScopePattern.IsMatch(code))
            return code;

        Script script;
        try
        {
            script = new Parser().ParseScript(code);
        }
        catch
        {
            return code;
        }

        var collector = new Collector();
        if (includeGlobalScope)
            collector.AddTopLevelBody(script.Body);
        collector.Visit(script);

        if (collector.HasClass || collector.HasWith || collector.HasEvalIdentifier)
            return code;

        var edits = new List<TextEdit>();

        foreach (var body in collector.Bodies)
        {
            if (!body.InsideFunction && !includeGlobalScope)
                continue;

            foreach (var statement in body.Statements)
            {
                if (statement is not VariableDeclaration { Declarations.Count: 1 } declaration)
                    continue;

                // 顶层只处理 var：let/const 的全局词法绑定语义更复杂，继续保留。
                if (!body.InsideFunction && declaration.Kind != VariableDeclarationKind.Var)
                    continue;

                var declarator = declaration.Declarations[0];
                if (declarator.Id is not Identifier id || !IsSideEffectFreeLiteral(declarator.Init))
                    continue;

                var name = id.Name;

                // 同名声明不止一处时，无法用“全文引用数”证明它是死代码。
                if (collector.DeclarationCounts.GetValueOrDefault(name) != 1)
                    continue;

                // 只允许“声明处这一个标识符节点”，任何其他引用都保留。
                if (!collector.IdentifierStarts.TryGetValue(name, out var starts) ||
                    starts.Count != 1 ||
                    starts[0] != id.Start)
                    continue;

                edits.Add(new TextEdit(statement.Start, statement.End, string.Empty));
            }
        }

        if (edits.Count == 0)
            return code;

        var removed = ApplyEdits(code, edits);
        return JsAstValidator.IsValid(removed, out _) ? removed : code;
    }

    private static bool IsSideEffectFreeLiteral(Expression? init)
    {
        return init switch
        {
            Literal => true,
            UnaryExpression { Operator: Operator.LogicalNot or Operator.UnaryPlus or Operator.UnaryNegation or Operator.BitwiseNot }
                => init is UnaryExpression { Argument: Literal },
            _ => false
        };
    }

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

    private sealed class BodyInfo
    {
        public List<Statement> Statements { get; } = [];
        public bool InsideFunction { get; set; }
    }

    private sealed class Collector : AstVisitor
    {
        private int _functionDepth;

        public List<BodyInfo> Bodies { get; } = [];
        public Dictionary<string, List<int>> IdentifierStarts { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, int> DeclarationCounts { get; } = new(StringComparer.Ordinal);
        public bool HasClass { get; private set; }
        public bool HasWith { get; private set; }
        public bool HasEvalIdentifier { get; private set; }

        public void AddTopLevelBody(NodeList<Statement> statements)
        {
            var body = new BodyInfo { InsideFunction = false };
            body.Statements.AddRange(statements);
            Bodies.Add(body);
        }

        protected override object? VisitIdentifier(Identifier node)
        {
            if (!IdentifierStarts.TryGetValue(node.Name, out var starts))
            {
                starts = [];
                IdentifierStarts[node.Name] = starts;
            }

            starts.Add(node.Start);

            if (node.Name == "eval")
                HasEvalIdentifier = true;
            return base.VisitIdentifier(node);
        }

        protected override object? VisitMemberExpression(MemberExpression node)
        {
            Visit(node.Object);
            if (node.Computed)
                Visit(node.Property);
            return null;
        }

        protected override object? VisitObjectProperty(ObjectProperty node)
        {
            if (node.Computed)
                Visit(node.Key);
            Visit(node.Value);
            return null;
        }

        protected override object? VisitAssignmentProperty(AssignmentProperty node)
        {
            if (node.Computed)
                Visit(node.Key);
            Visit(node.Value);
            return null;
        }

        protected override object? VisitLabeledStatement(LabeledStatement node)
        {
            Visit(node.Body);
            return null;
        }

        protected override object? VisitBreakStatement(BreakStatement node) => null;

        protected override object? VisitContinueStatement(ContinueStatement node) => null;

        protected override object? VisitClassDeclaration(ClassDeclaration node)
        {
            HasClass = true;
            return base.VisitClassDeclaration(node);
        }

        protected override object? VisitWithStatement(WithStatement node)
        {
            HasWith = true;
            return base.VisitWithStatement(node);
        }

        protected override object? VisitVariableDeclaration(VariableDeclaration node)
        {
            foreach (var declarator in node.Declarations)
            {
                CollectPatternNames(declarator.Id);
            }

            return base.VisitVariableDeclaration(node);
        }

        protected override object? VisitFunctionDeclaration(FunctionDeclaration node)
        {
            if (node.Id != null)
                AddDeclaration(node.Id.Name);

            return VisitFunction(node.Body, node.Params, () => base.VisitFunctionDeclaration(node));
        }

        protected override object? VisitFunctionExpression(FunctionExpression node)
        {
            return VisitFunction(node.Body, node.Params, () => base.VisitFunctionExpression(node));
        }

        protected override object? VisitArrowFunctionExpression(ArrowFunctionExpression node)
        {
            return VisitFunction(node.Body, node.Params, () => base.VisitArrowFunctionExpression(node));
        }

        private object? VisitFunction(Node body, IEnumerable<Node> parameters, Func<object?> visit)
        {
            foreach (var parameter in parameters)
            {
                CollectPatternNames(parameter);
            }

            _functionDepth++;
            try
            {
                return visit();
            }
            finally
            {
                _functionDepth--;
            }
        }

        protected override object? VisitBlockStatement(BlockStatement node)
        {
            var body = new BodyInfo { InsideFunction = _functionDepth > 0 };
            body.Statements.AddRange(node.Body);
            Bodies.Add(body);
            return base.VisitBlockStatement(node);
        }

        protected override object? VisitFunctionBody(FunctionBody node)
        {
            var body = new BodyInfo { InsideFunction = true };
            body.Statements.AddRange(node.Body);
            Bodies.Add(body);
            return base.VisitFunctionBody(node);
        }

        private void CollectPatternNames(Node pattern)
        {
            switch (pattern)
            {
                case Identifier identifier:
                    AddDeclaration(identifier.Name);
                    break;
                case RestElement rest:
                    CollectPatternNames(rest.Argument);
                    break;
                case AssignmentPattern assignment:
                    CollectPatternNames(assignment.Left);
                    break;
                case ArrayPattern array:
                    foreach (var element in array.Elements)
                    {
                        if (element != null)
                            CollectPatternNames(element);
                    }
                    break;
                case ObjectPattern obj:
                    foreach (var property in obj.Properties)
                    {
                        if (property is Property p)
                            CollectPatternNames(p.Value);
                        else if (property is RestElement r)
                            CollectPatternNames(r.Argument);
                    }
                    break;
            }
        }

        private void AddDeclaration(string name)
        {
            DeclarationCounts[name] = DeclarationCounts.GetValueOrDefault(name) + 1;
        }
    }
}
