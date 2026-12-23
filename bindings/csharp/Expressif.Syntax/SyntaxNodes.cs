using System.Collections.ObjectModel;
using System.Globalization;

namespace Expressif.Syntax;

public enum SyntaxKind
{
    SourceFile,
    LineComment,
    BlockComment,
    OpenExpression,
    ClosedExpression,
    FunctionCall,
    ControlFlowCall,
    ControlFlowBranch,
    ControlFlowFallback,
    PositionalArgument,
    SpreadArgument,
    NamedArgument,
    ArgumentName,
    TypeLiteral,
    NumericLiteral,
    BooleanLiteral,
    OrderingLiteral,
    AllLiteral,
    NullLiteral,
    QuotedLiteral,
    QuotedTypedLiteral,
    DateLiteral,
    DateTimeLiteral,
    TimeLiteral,
    TupleProjection,
    PairComponentAccess,
    ConstantReference,
    Variable,
    ExpressionRoot,
    RecordAccess,
    ArrayLiteral,
    ArrayElement,
    VectorLiteral,
    VectorElement,
    TupleLiteral,
    TupleElement,
    PairLiteral,
    GroupingLiteral,
    DictionaryLiteral,
    RecordLiteral,
    TaggedRecordLiteral,
    RecordField,
    RecordFieldName,
    RecordSpread,
    IncomingValue,
    ParameterizedExpression,
    ParenthesizedExpression,
    IntervalLiteral,
    MapShorthand,
    GroupingMapShorthand,
    UnaryExpression,
    UnaryOperator,
    GuardedExpression,
    BinaryExpression,
    BinaryOperator,
    ConditionalExpression,
    ConditionalOperator,
    InputBindingExpression,
    ValueReferenceStage,
    BindingName,
    PositionalBindingPattern,
    TupleBindingShorthand,
    NamedDefinition,
    NamedInvocation,
    DefinitionReceiver,
    DefinitionReceiverComponent,
    DefinitionParameter,
    DefinitionContract,
    NamedTupleReference,
}

public readonly record struct SourceSpan(int Start, int Length)
{
    public int End => Start + Length;
}

public abstract class SyntaxNode
{
    private readonly ReadOnlyCollection<SyntaxNode> children;

    protected SyntaxNode(SyntaxKind kind, SourceSpan span, string text, IEnumerable<SyntaxNode>? children = null)
    {
        Kind = kind;
        Span = span;
        Text = text;
        this.children = Array.AsReadOnly((children ?? []).ToArray());
    }

    public SyntaxKind Kind { get; }
    public SourceSpan Span { get; }
    public string Text { get; }
    public IReadOnlyList<SyntaxNode> Children => children;
}

public sealed class SourceFileSyntax : SyntaxNode
{
    internal SourceFileSyntax(SourceSpan span, string text, IReadOnlyList<NamedDefinitionSyntax> definitions,
        RootExpressionSyntax? entryExpression, IEnumerable<CommentSyntax> comments)
        : base(SyntaxKind.SourceFile, span, text,
            definitions.Cast<SyntaxNode>()
                .Concat(entryExpression is null ? [] : new SyntaxNode[] { entryExpression })
                .Concat(comments).OrderBy(child => child.Span.Start))
    {
        Definitions = Array.AsReadOnly(definitions.ToArray());
        EntryExpression = entryExpression;
        Comments = Array.AsReadOnly(comments.OrderBy(comment => comment.Span.Start).ToArray());
    }

    public IReadOnlyList<NamedDefinitionSyntax> Definitions { get; }
    public RootExpressionSyntax? EntryExpression { get; }
    public RootExpressionSyntax Expression => EntryExpression
        ?? throw new InvalidOperationException("The document has no entry expression.");
    public IReadOnlyList<CommentSyntax> Comments { get; }
}

public sealed class NamedDefinitionSyntax : SyntaxNode
{
    internal NamedDefinitionSyntax(SourceSpan span, string text, string name, SourceSpan nameSpan,
        DefinitionReceiverSyntax? receiver, IReadOnlyList<DefinitionParameterSyntax> parameters,
        bool hasParameterList, DefinitionContractSyntax? result, RootExpressionSyntax body)
        : base(SyntaxKind.NamedDefinition, span, text,
            (receiver is null ? [] : new SyntaxNode[] { receiver }).Concat(parameters)
                .Concat(result is null ? [] : new SyntaxNode[] { result }).Append(body))
    {
        Name = name;
        NameSpan = nameSpan;
        Receiver = receiver;
        Parameters = Array.AsReadOnly(parameters.ToArray());
        HasParameterList = hasParameterList;
        Result = result;
        Body = body;
    }

    public string Name { get; }
    public SourceSpan NameSpan { get; }
    public DefinitionReceiverSyntax? Receiver { get; }
    public IReadOnlyList<DefinitionParameterSyntax> Parameters { get; }
    public bool HasParameterList { get; }
    public DefinitionContractSyntax? Result { get; }
    public RootExpressionSyntax Body { get; }
}

public sealed class DefinitionContractSyntax : SyntaxNode
{
    internal DefinitionContractSyntax(SourceSpan span, string text, TypeLiteralSyntax type, bool isStrict)
        : base(SyntaxKind.DefinitionContract, span, text, [type])
    {
        Type = type;
        IsStrict = isStrict;
    }

    public TypeLiteralSyntax Type { get; }
    public bool IsStrict { get; }
}

public sealed class DefinitionReceiverSyntax : SyntaxNode
{
    internal DefinitionReceiverSyntax(SourceSpan span, string text, DefinitionContractSyntax? contract,
        IReadOnlyList<DefinitionReceiverComponentSyntax> components)
        : base(SyntaxKind.DefinitionReceiver, span, text, contract is null ? components : [contract])
    {
        Contract = contract;
        Components = Array.AsReadOnly(components.ToArray());
    }

    public DefinitionContractSyntax? Contract { get; }
    public IReadOnlyList<DefinitionReceiverComponentSyntax> Components { get; }
}

public sealed class DefinitionReceiverComponentSyntax : SyntaxNode
{
    internal DefinitionReceiverComponentSyntax(SourceSpan span, string text, string name, SourceSpan nameSpan,
        DefinitionContractSyntax contract)
        : base(SyntaxKind.DefinitionReceiverComponent, span, text, [contract])
    {
        Name = name;
        NameSpan = nameSpan;
        Contract = contract;
    }

    public string Name { get; }
    public SourceSpan NameSpan { get; }
    public DefinitionContractSyntax Contract { get; }
}

public sealed class DefinitionParameterSyntax : SyntaxNode
{
    internal DefinitionParameterSyntax(SourceSpan span, string text, string name, SourceSpan nameSpan,
        DefinitionContractSyntax? contract, ExpressionSyntax? defaultValue)
        : base(SyntaxKind.DefinitionParameter, span, text,
            (contract is null ? [] : new SyntaxNode[] { contract })
                .Concat(defaultValue is null ? [] : new SyntaxNode[] { defaultValue }))
    {
        Name = name;
        NameSpan = nameSpan;
        Contract = contract;
        DefaultValue = defaultValue;
    }

    public string Name { get; }
    public SourceSpan NameSpan { get; }
    public DefinitionContractSyntax? Contract { get; }
    public ExpressionSyntax? DefaultValue { get; }
}

public sealed class NamedTupleReferenceSyntax : ExpressionSyntax
{
    internal NamedTupleReferenceSyntax(SourceSpan span, string text)
        : base(SyntaxKind.NamedTupleReference, span, text, null)
        => Name = text[1..];

    public string Name { get; }
}

public sealed class NamedInvocationSyntax : ExpressionSyntax
{
    internal NamedInvocationSyntax(SourceSpan span, string text, string name, SourceSpan nameSpan,
        bool hasParentheses, IReadOnlyList<ArgumentSyntax> arguments)
        : base(SyntaxKind.NamedInvocation, span, text, arguments)
    {
        Name = name;
        NameSpan = nameSpan;
        HasParentheses = hasParentheses;
        Arguments = Array.AsReadOnly(arguments.ToArray());
    }

    public string Name { get; }
    public SourceSpan NameSpan { get; }
    public bool HasParentheses { get; }
    public IReadOnlyList<ArgumentSyntax> Arguments { get; }
}

public abstract class CommentSyntax : SyntaxNode
{
    protected CommentSyntax(SyntaxKind kind, SourceSpan span, string text)
        : base(kind, span, text) { }
}

public sealed class LineCommentSyntax : CommentSyntax
{
    internal LineCommentSyntax(SourceSpan span, string text)
        : base(SyntaxKind.LineComment, span, text) { }
}

public sealed class BlockCommentSyntax : CommentSyntax
{
    internal BlockCommentSyntax(SourceSpan span, string text)
        : base(SyntaxKind.BlockComment, span, text) { }
}

public abstract class RootExpressionSyntax : ExpressionSyntax
{
    protected RootExpressionSyntax(SyntaxKind kind, SourceSpan span, string text, IEnumerable<SyntaxNode> children)
        : base(kind, span, text, children) { }
}

public sealed class OpenExpressionSyntax : RootExpressionSyntax
{
    internal OpenExpressionSyntax(SourceSpan span, string text, ExpressionSyntax? source, IEnumerable<ExpressionSyntax> pipeline)
        : base(SyntaxKind.OpenExpression, span, text,
            (source is null ? [] : new[] { source }).Concat<SyntaxNode>(pipeline))
    {
        Source = source;
        Pipeline = Array.AsReadOnly(pipeline.ToArray());
    }

    public ExpressionSyntax? Source { get; }
    public IReadOnlyList<ExpressionSyntax> Pipeline { get; }
}

public sealed class ClosedExpressionSyntax : RootExpressionSyntax
{
    internal ClosedExpressionSyntax(SourceSpan span, string text, ValueSyntax value, IEnumerable<ExpressionSyntax> pipeline)
        : base(SyntaxKind.ClosedExpression, span, text, new SyntaxNode[] { value }.Concat(pipeline))
    {
        Value = value;
        Pipeline = Array.AsReadOnly(pipeline.ToArray());
    }

    public ValueSyntax Value { get; }
    public IReadOnlyList<ExpressionSyntax> Pipeline { get; }
}

public abstract class ExpressionSyntax : SyntaxNode
{
    protected ExpressionSyntax(SyntaxKind kind, SourceSpan span, string text, IEnumerable<SyntaxNode>? children)
        : base(kind, span, text, children) { }
}

public enum TupleBindingDirection
{
    Prefix,
    Postfix,
}

/// <summary>An authored tuple-binding shorthand; function eligibility is validated downstream.</summary>
public sealed class TupleBindingShorthandSyntax : ExpressionSyntax
{
    internal TupleBindingShorthandSyntax(SourceSpan span, string text, string name,
        TupleBindingDirection direction, SourceSpan nameSpan, SourceSpan tildeSpan)
        : base(SyntaxKind.TupleBindingShorthand, span, text, [])
    {
        Name = name;
        Direction = direction;
        NameSpan = nameSpan;
        TildeSpan = tildeSpan;
    }

    public string Name { get; }
    public TupleBindingDirection Direction { get; }
    public SourceSpan NameSpan { get; }
    public SourceSpan TildeSpan { get; }
}

public sealed class FunctionCallSyntax : ExpressionSyntax
{
    internal FunctionCallSyntax(SourceSpan span, string text, string name, bool hasParentheses, IEnumerable<ArgumentSyntax> arguments)
        : base(SyntaxKind.FunctionCall, span, text, arguments)
    {
        Name = name;
        HasParentheses = hasParentheses;
        Arguments = Array.AsReadOnly(arguments.ToArray());
    }

    public string Name { get; }
    public bool HasParentheses { get; }
    public IReadOnlyList<ArgumentSyntax> Arguments { get; }
}

public abstract class ControlFlowBranchSyntax : SyntaxNode
{
    protected ControlFlowBranchSyntax(
        SyntaxKind kind,
        SourceSpan span,
        string text,
        IEnumerable<SyntaxNode> children)
        : base(kind, span, text, children) { }

    public abstract ExpressionSyntax Action { get; }
}

public sealed class ConditionalControlFlowBranchSyntax : ControlFlowBranchSyntax
{
    internal ConditionalControlFlowBranchSyntax(
        SourceSpan span,
        string text,
        ExpressionSyntax condition,
        ExpressionSyntax action)
        : base(SyntaxKind.ControlFlowBranch, span, text, [condition, action])
    {
        Condition = condition;
        Action = action;
    }

    public ExpressionSyntax Condition { get; }
    public override ExpressionSyntax Action { get; }
}

public sealed class ControlFlowFallbackSyntax : ControlFlowBranchSyntax
{
    internal ControlFlowFallbackSyntax(SourceSpan span, string text, ExpressionSyntax action)
        : base(SyntaxKind.ControlFlowFallback, span, text, [action])
        => Action = action;

    public override ExpressionSyntax Action { get; }
}

public sealed class ControlFlowCallSyntax : ExpressionSyntax
{
    internal ControlFlowCallSyntax(
        SourceSpan span,
        string text,
        string name,
        IEnumerable<ControlFlowBranchSyntax> branches)
        : base(SyntaxKind.ControlFlowCall, span, text, branches)
    {
        Name = name;
        Branches = Array.AsReadOnly(branches.ToArray());
    }

    public string Name { get; }
    public IReadOnlyList<ControlFlowBranchSyntax> Branches { get; }
}

/// <summary>A pipeline stage that binds its preceding value and preserves its complete authored body.</summary>
public sealed class InputBindingExpressionSyntax : ExpressionSyntax
{
    internal InputBindingExpressionSyntax(SourceSpan span, string text, BindingPatternSyntax? binding, RootExpressionSyntax body)
        : base(SyntaxKind.InputBindingExpression, span, text,
            binding is null ? new SyntaxNode[] { body } : [binding, body])
    {
        Binding = binding;
        Body = body;
    }

    public BindingPatternSyntax? Binding { get; }
    public RootExpressionSyntax Body { get; }
}

/// <summary>The authored binding declaration, independent of runtime name resolution.</summary>
public abstract class BindingPatternSyntax : SyntaxNode
{
    protected BindingPatternSyntax(SyntaxKind kind, SourceSpan span, string text, IEnumerable<SyntaxNode>? children = null)
        : base(kind, span, text, children) { }
}

/// <summary>An ordered positional declaration, distinct from a tuple value.</summary>
public sealed class PositionalBindingPatternSyntax : BindingPatternSyntax
{
    internal PositionalBindingPatternSyntax(SourceSpan span, string text, IEnumerable<BindingNameSyntax> names)
        : base(SyntaxKind.PositionalBindingPattern, span, text, names)
        => Names = Array.AsReadOnly(names.ToArray());

    public IReadOnlyList<BindingNameSyntax> Names { get; }
}

public sealed class BindingNameSyntax : BindingPatternSyntax
{
    internal BindingNameSyntax(SourceSpan span, string text)
        : base(SyntaxKind.BindingName, span, text) { }

    public string Name => Text;
}

public sealed class ParameterizedExpressionSyntax : ExpressionSyntax
{
    internal ParameterizedExpressionSyntax(SourceSpan span, string text, ExpressionSyntax source, OpenExpressionSyntax expression)
        : base(SyntaxKind.ParameterizedExpression, span, text, [source, expression])
    {
        Source = source;
        Expression = expression;
    }

    public ExpressionSyntax Source { get; }
    public OpenExpressionSyntax Expression { get; }
}

public sealed class ParenthesizedExpressionSyntax : ExpressionSyntax
{
    internal ParenthesizedExpressionSyntax(SourceSpan span, string text, RootExpressionSyntax expression)
        : base(SyntaxKind.ParenthesizedExpression, span, text, [expression])
        => Expression = expression;

    public RootExpressionSyntax Expression { get; }
}

public sealed class MapShorthandSyntax : ExpressionSyntax
{
    internal MapShorthandSyntax(SourceSpan span, string text, OpenExpressionSyntax expression)
        : base(SyntaxKind.MapShorthand, span, text, [expression])
        => Expression = expression;

    public OpenExpressionSyntax Expression { get; }
}

/// <summary>An authored value reference used as a pipeline application stage.</summary>
public sealed class ValueReferenceStageSyntax : ExpressionSyntax
{
    internal ValueReferenceStageSyntax(SourceSpan span, string text, VariableSyntax reference)
        : base(SyntaxKind.ValueReferenceStage, span, text, [reference])
        => Reference = reference;

    public VariableSyntax Reference { get; }
}

public sealed class GroupingMapShorthandSyntax : ExpressionSyntax
{
    internal GroupingMapShorthandSyntax(SourceSpan span, string text, OpenExpressionSyntax expression)
        : base(SyntaxKind.GroupingMapShorthand, span, text, [expression])
        => Expression = expression;

    public OpenExpressionSyntax Expression { get; }
}

public sealed class UnaryOperatorSyntax : SyntaxNode
{
    internal UnaryOperatorSyntax(SourceSpan span, string text)
        : base(SyntaxKind.UnaryOperator, span, text) { }
}

public sealed class UnaryExpressionSyntax : ExpressionSyntax
{
    internal UnaryExpressionSyntax(
        SourceSpan span,
        string text,
        UnaryOperatorSyntax @operator,
        ExpressionSyntax operand)
        : base(SyntaxKind.UnaryExpression, span, text, [@operator, operand])
    {
        Operator = @operator;
        Operand = operand;
    }

    public UnaryOperatorSyntax Operator { get; }
    public ExpressionSyntax Operand { get; }
}

public sealed class GuardedExpressionSyntax : ExpressionSyntax
{
    internal GuardedExpressionSyntax(SourceSpan span, string text, ExpressionSyntax expression)
        : base(SyntaxKind.GuardedExpression, span, text, [expression])
        => Expression = expression;

    public ExpressionSyntax Expression { get; }
}

public sealed class BinaryOperatorSyntax : SyntaxNode
{
    internal BinaryOperatorSyntax(SourceSpan span, string text)
        : base(SyntaxKind.BinaryOperator, span, text) { }
}

public sealed class BinaryExpressionSyntax : ExpressionSyntax
{
    internal BinaryExpressionSyntax(
        SourceSpan span,
        string text,
        ExpressionSyntax left,
        BinaryOperatorSyntax @operator,
        ExpressionSyntax right)
        : base(SyntaxKind.BinaryExpression, span, text, [left, @operator, right])
    {
        Left = left;
        Operator = @operator;
        Right = right;
    }

    public ExpressionSyntax Left { get; }
    public BinaryOperatorSyntax Operator { get; }
    public ExpressionSyntax Right { get; }
}

public enum ConditionalDirection
{
    Forward,
    Backward,
}

public sealed class ConditionalOperatorSyntax : SyntaxNode
{
    internal ConditionalOperatorSyntax(SourceSpan span, string text, ConditionalDirection direction)
        : base(SyntaxKind.ConditionalOperator, span, text)
        => Direction = direction;

    public ConditionalDirection Direction { get; }
}

public sealed class ConditionalExpressionSyntax : ExpressionSyntax
{
    internal ConditionalExpressionSyntax(
        SourceSpan span,
        string text,
        ExpressionSyntax left,
        ConditionalOperatorSyntax @operator,
        ExpressionSyntax right)
        : base(SyntaxKind.ConditionalExpression, span, text, [left, @operator, right])
    {
        Left = left;
        Operator = @operator;
        Right = right;
    }

    public ExpressionSyntax Left { get; }
    public ConditionalOperatorSyntax Operator { get; }
    public ExpressionSyntax Right { get; }
}

public abstract class ArgumentSyntax : SyntaxNode
{
    protected ArgumentSyntax(SyntaxKind kind, SourceSpan span, string text, IEnumerable<SyntaxNode> children)
        : base(kind, span, text, children) { }

    public abstract ExpressionSyntax? Value { get; }
}

public sealed class PositionalArgumentSyntax : ArgumentSyntax
{
    internal PositionalArgumentSyntax(SourceSpan span, string text, ExpressionSyntax value)
        : base(SyntaxKind.PositionalArgument, span, text, [value]) => Value = value;

    public override ExpressionSyntax Value { get; }
}

public sealed class SpreadArgumentSyntax : ArgumentSyntax
{
    internal SpreadArgumentSyntax(SourceSpan span, string text, ExpressionSyntax? value)
        : base(SyntaxKind.SpreadArgument, span, text, value is null ? [] : [value]) => Value = value;

    public override ExpressionSyntax? Value { get; }
    public bool IsImplicitSpread => Value is null;
}

public sealed class NamedArgumentSyntax : ArgumentSyntax
{
    internal NamedArgumentSyntax(SourceSpan span, string text, ArgumentNameSyntax name, ExpressionSyntax value)
        : base(SyntaxKind.NamedArgument, span, text, [name, value])
    {
        Name = name;
        Value = value;
    }

    public ArgumentNameSyntax Name { get; }
    public override ExpressionSyntax Value { get; }
}

public sealed class ArgumentNameSyntax : SyntaxNode
{
    internal ArgumentNameSyntax(
        SourceSpan span,
        string text,
        string value,
        bool isPrivate,
        QuotingStyle? quotingStyle)
        : base(SyntaxKind.ArgumentName, span, text)
    {
        Value = value;
        IsPrivate = isPrivate;
        QuotingStyle = quotingStyle;
    }

    public string Value { get; }
    public bool IsPrivate { get; }
    public QuotingStyle? QuotingStyle { get; }
}

public abstract class ValueSyntax : ExpressionSyntax
{
    protected ValueSyntax(SyntaxKind kind, SourceSpan span, string text, IEnumerable<SyntaxNode>? children = null)
        : base(kind, span, text, children) { }
}

public sealed class ConstantReferenceSyntax : ValueSyntax
{
    internal ConstantReferenceSyntax(SourceSpan span, string text) : base(SyntaxKind.ConstantReference, span, text)
        => Name = text[2..];

    public string Name { get; }
}

public sealed class VariableSyntax : ValueSyntax
{
    internal VariableSyntax(SourceSpan span, string text) : base(SyntaxKind.Variable, span, text)
        => Name = text[1..];

    public string Name { get; }
}

public sealed class IncomingValueSyntax : ValueSyntax
{
    internal IncomingValueSyntax(SourceSpan span, string text) : base(SyntaxKind.IncomingValue, span, text) { }
}

public sealed class TypeLiteralSyntax : ValueSyntax
{
    internal TypeLiteralSyntax(SourceSpan span, string text) : base(SyntaxKind.TypeLiteral, span, text)
        => Name = text[1..];

    public string Name { get; }
}

public readonly record struct RecordFieldSelector(string? Name, int? Index)
{
    public bool IsNamed => Name is not null;
    public bool IsPositional => Index is not null;
}

public sealed class ExpressionRootSyntax : SyntaxNode
{
    internal ExpressionRootSyntax(SourceSpan span, string text)
        : base(SyntaxKind.ExpressionRoot, span, text)
        // Both record (^^.) and tuple (^^$) roots include their delimiter.
        => Depth = text.Length - 1;

    public int Depth { get; }
}

public sealed class RecordAccessSyntax : ValueSyntax
{
    internal RecordAccessSyntax(SourceSpan span, string text, ExpressionRootSyntax? root, IEnumerable<RecordFieldSelector> fields)
        : base(SyntaxKind.RecordAccess, span, text, root is null ? [] : [root])
    {
        Root = root;
        Fields = Array.AsReadOnly(fields.ToArray());
    }

    public ExpressionRootSyntax? Root { get; }
    public int RootDepth => Root?.Depth ?? 0;
    public bool IsOriginalInput => Root is not null;
    public IReadOnlyList<RecordFieldSelector> Fields { get; }
}

public abstract class SequenceLiteralSyntax : ValueSyntax
{
    protected SequenceLiteralSyntax(SyntaxKind kind, SourceSpan span, string text, IEnumerable<ValueSyntax> values)
        : base(kind, span, text, values)
        => Values = Array.AsReadOnly(values.ToArray());

    public IReadOnlyList<ValueSyntax> Values { get; }
}

public sealed class ArrayLiteralSyntax : ValueSyntax
{
    internal ArrayLiteralSyntax(SourceSpan span, string text, IEnumerable<ArrayElementSyntax> elements)
        : this(span, text, elements.ToArray()) { }

    private ArrayLiteralSyntax(SourceSpan span, string text, ArrayElementSyntax[] elements)
        : base(SyntaxKind.ArrayLiteral, span, text, elements)
    {
        Elements = Array.AsReadOnly(elements);
        Values = Array.AsReadOnly(elements.Select(element => element.Expression).ToArray());
    }

    public IReadOnlyList<ArrayElementSyntax> Elements { get; }
    public IReadOnlyList<ExpressionSyntax?> Values { get; }
}

public abstract class PositionalElementSyntax : SyntaxNode
{
    protected PositionalElementSyntax(SyntaxKind kind, SourceSpan span, string text, ExpressionSyntax? expression, bool isSpread)
        : base(kind, span, text, expression is null ? [] : [expression])
    {
        Expression = expression;
        IsSpread = isSpread;
    }

    public ExpressionSyntax? Expression { get; }
    public bool IsSpread { get; }
    public bool IsImplicitSpread => IsSpread && Expression is null;
}

public sealed class ArrayElementSyntax : PositionalElementSyntax
{
    internal ArrayElementSyntax(SourceSpan span, string text, ExpressionSyntax? expression, bool isSpread)
        : base(SyntaxKind.ArrayElement, span, text, expression, isSpread) { }
}

public sealed class TupleLiteralSyntax : ValueSyntax
{
    internal TupleLiteralSyntax(SourceSpan span, string text, IEnumerable<TupleElementSyntax> elements)
        : this(span, text, elements.ToArray()) { }

    private TupleLiteralSyntax(SourceSpan span, string text, TupleElementSyntax[] elements)
        : base(SyntaxKind.TupleLiteral, span, text, elements)
        => Elements = Array.AsReadOnly(elements);

    public IReadOnlyList<TupleElementSyntax> Elements { get; }
}

public sealed class VectorLiteralSyntax : ValueSyntax
{
    internal VectorLiteralSyntax(SourceSpan span, string text, IEnumerable<VectorElementSyntax> elements)
        : this(span, text, elements.ToArray()) { }

    private VectorLiteralSyntax(SourceSpan span, string text, VectorElementSyntax[] elements)
        : base(SyntaxKind.VectorLiteral, span, text, elements)
        => Elements = Array.AsReadOnly(elements);

    public IReadOnlyList<VectorElementSyntax> Elements { get; }
}

public sealed class VectorElementSyntax : PositionalElementSyntax
{
    internal VectorElementSyntax(SourceSpan span, string text, ExpressionSyntax? expression, bool isSpread)
        : base(SyntaxKind.VectorElement, span, text, expression, isSpread) { }
}

public sealed class TupleElementSyntax : PositionalElementSyntax
{
    internal TupleElementSyntax(SourceSpan span, string text, ExpressionSyntax? expression, bool isSpread)
        : base(SyntaxKind.TupleElement, span, text, expression, isSpread) { }
}

public sealed class RecordLiteralSyntax : ValueSyntax
{
    internal RecordLiteralSyntax(SourceSpan span, string text, IEnumerable<RecordEntrySyntax> entries)
        : this(span, text, entries.ToArray()) { }

    private RecordLiteralSyntax(SourceSpan span, string text, RecordEntrySyntax[] entries)
        : base(SyntaxKind.RecordLiteral, span, text, entries)
    {
        Entries = Array.AsReadOnly(entries);
        Fields = Array.AsReadOnly(Entries.OfType<RecordFieldSyntax>().ToArray());
    }

    public IReadOnlyList<RecordEntrySyntax> Entries { get; }
    public IReadOnlyList<RecordFieldSyntax> Fields { get; }
}

/// <summary>A record literal carrying an authored semantic tag that is resolved downstream.</summary>
public sealed class TaggedRecordLiteralSyntax : ValueSyntax
{
    internal TaggedRecordLiteralSyntax(
        SourceSpan span,
        string text,
        string tag,
        SourceSpan tagSpan,
        RecordLiteralSyntax record)
        : base(SyntaxKind.TaggedRecordLiteral, span, text, [record])
    {
        Tag = tag;
        TagSpan = tagSpan;
        Record = record;
    }

    public string Tag { get; }
    public SourceSpan TagSpan { get; }
    public RecordLiteralSyntax Record { get; }
}

public abstract class RecordEntrySyntax : SyntaxNode
{
    protected RecordEntrySyntax(SyntaxKind kind, SourceSpan span, string text, IEnumerable<SyntaxNode>? children = null)
        : base(kind, span, text, children) { }
}

public sealed class RecordFieldSyntax : RecordEntrySyntax
{
    internal RecordFieldSyntax(SourceSpan span, string text, RecordFieldNameSyntax name, ExpressionSyntax? value, bool isSpread = false)
        : base(SyntaxKind.RecordField, span, text, value is null ? [name] : [name, value])
    {
        Name = name;
        Value = value;
        IsSpread = isSpread;
    }

    public RecordFieldNameSyntax Name { get; }
    public ExpressionSyntax? Value { get; }
    public bool IsSpread { get; }
    public bool IsImplicitSpread => IsSpread && Value is null;
}

public sealed class RecordFieldNameSyntax : SyntaxNode
{
    internal RecordFieldNameSyntax(
        SourceSpan span,
        string text,
        string value,
        bool isPrivate,
        QuotingStyle? quotingStyle)
        : base(SyntaxKind.RecordFieldName, span, text)
    {
        Value = value;
        IsPrivate = isPrivate;
        QuotingStyle = quotingStyle;
    }

    public string Value { get; }
    public bool IsPrivate { get; }
    public QuotingStyle? QuotingStyle { get; }
}

public sealed class RecordSpreadSyntax : RecordEntrySyntax
{
    internal RecordSpreadSyntax(SourceSpan span, string text) : base(SyntaxKind.RecordSpread, span, text) { }
}

public enum TupleProjectionDirection { FromStart, FromEnd }

public sealed class TupleProjectionSyntax : ExpressionSyntax
{
    internal TupleProjectionSyntax(SourceSpan span, string text, TupleProjectionDirection direction, int index, ExpressionRootSyntax? root = null)
        : base(SyntaxKind.TupleProjection, span, text, root is null ? [] : [root])
    {
        Direction = direction;
        Index = index;
        Root = root;
    }

    public ExpressionRootSyntax? Root { get; }
    public int RootDepth => Root?.Depth ?? 0;
    /// <summary>
    /// The integer written in the reference, without normalization. Dollar-minus
    /// references use one-based positions from the end; legacy dollar-caret
    /// references use zero-based offsets. Consult Text to distinguish them:
    /// $-1 and $^0 select the same element but have indices 1 and 0 respectively.
    /// </summary>
    public int Index { get; }
    public TupleProjectionDirection Direction { get; }
}

public enum PairComponent { Key, Value }

public sealed class PairComponentAccessSyntax : ExpressionSyntax
{
    internal PairComponentAccessSyntax(SourceSpan span, string text, PairComponent component)
        : base(SyntaxKind.PairComponentAccess, span, text, null)
        => Component = component;

    public PairComponent Component { get; }
}

public sealed class PairLiteralSyntax : ValueSyntax
{
    internal PairLiteralSyntax(SourceSpan span, string text, ExpressionSyntax key, ExpressionSyntax value)
        : base(SyntaxKind.PairLiteral, span, text, [key, value])
    {
        Key = key;
        Value = value;
    }

    public ExpressionSyntax Key { get; }
    public ExpressionSyntax Value { get; }
}

public sealed class GroupingLiteralSyntax : ValueSyntax
{
    internal GroupingLiteralSyntax(SourceSpan span, string text, IEnumerable<PairLiteralSyntax> entries)
        : this(span, text, entries.ToArray()) { }

    private GroupingLiteralSyntax(SourceSpan span, string text, PairLiteralSyntax[] entries)
        : base(SyntaxKind.GroupingLiteral, span, text, entries)
        => Entries = Array.AsReadOnly(entries);

    public IReadOnlyList<PairLiteralSyntax> Entries { get; }
}

public sealed class DictionaryLiteralSyntax : ValueSyntax
{
    internal DictionaryLiteralSyntax(SourceSpan span, string text, IEnumerable<PairLiteralSyntax> entries)
        : this(span, text, entries.ToArray()) { }

    private DictionaryLiteralSyntax(SourceSpan span, string text, PairLiteralSyntax[] entries)
        : base(SyntaxKind.DictionaryLiteral, span, text, entries)
        => Entries = Array.AsReadOnly(entries);

    public IReadOnlyList<PairLiteralSyntax> Entries { get; }
}

public sealed class NumericLiteralSyntax : ValueSyntax
{
    internal NumericLiteralSyntax(SourceSpan span, string text)
        : base(SyntaxKind.NumericLiteral, span, text)
        => Value = decimal.Parse(
            text,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture);

    public decimal Value { get; }
}

public sealed class BooleanLiteralSyntax : ValueSyntax
{
    internal BooleanLiteralSyntax(SourceSpan span, string text)
        : base(SyntaxKind.BooleanLiteral, span, text) => Value = text == "#true";

    public bool Value { get; }
}

public sealed class OrderingLiteralSyntax : ValueSyntax
{
    internal OrderingLiteralSyntax(SourceSpan span, string text)
        : base(SyntaxKind.OrderingLiteral, span, text) { }
}

public sealed class AllLiteralSyntax : ValueSyntax
{
    internal AllLiteralSyntax(SourceSpan span, string text)
        : base(SyntaxKind.AllLiteral, span, text) { }
}

public sealed class NullLiteralSyntax : ValueSyntax
{
    internal NullLiteralSyntax(SourceSpan span, string text)
        : base(SyntaxKind.NullLiteral, span, text) { }

    public object? Value => null;
}

public enum QuotingStyle { DoubleQuote, Backtick }

public sealed class QuotedLiteralSyntax : ValueSyntax
{
    internal QuotedLiteralSyntax(SourceSpan span, string text, QuotingStyle quotingStyle)
        : base(SyntaxKind.QuotedLiteral, span, text)
    {
        QuotingStyle = quotingStyle;
        var content = text[1..^1];
        Value = quotingStyle is QuotingStyle.DoubleQuote
            ? content.Replace("\\\"", "\"").Replace("\\\\", "\\")
            : content;
    }

    public QuotingStyle QuotingStyle { get; }
    public string Value { get; }
}

public sealed class QuotedTypedLiteralSyntax : ValueSyntax
{
    internal QuotedTypedLiteralSyntax(
        SourceSpan span,
        string text,
        QuotedLiteralSyntax representation,
        TypeLiteralSyntax? type)
        : base(
            SyntaxKind.QuotedTypedLiteral,
            span,
            text,
            type is null ? [representation] : [representation, type])
    {
        Representation = representation;
        Type = type;
    }

    public QuotedLiteralSyntax Representation { get; }
    public TypeLiteralSyntax? Type { get; }
}

public abstract class TemporalLiteralSyntax : ValueSyntax
{
    protected TemporalLiteralSyntax(SyntaxKind kind, SourceSpan span, string text) : base(kind, span, text) { }
}

public sealed class DateLiteralSyntax : TemporalLiteralSyntax
{
    internal DateLiteralSyntax(SourceSpan span, string text) : base(SyntaxKind.DateLiteral, span, text)
        => Value = DateOnly.ParseExact(text[2..^1], "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public DateOnly Value { get; }
}

public sealed class DateTimeLiteralSyntax : TemporalLiteralSyntax
{
    internal DateTimeLiteralSyntax(SourceSpan span, string text) : base(SyntaxKind.DateTimeLiteral, span, text)
        => Value = DateTime.ParseExact(
            text[2..^1],
            ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd HH:mm:ss"],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None);

    public DateTime Value { get; }
}

public sealed class TimeLiteralSyntax : TemporalLiteralSyntax
{
    internal TimeLiteralSyntax(SourceSpan span, string text) : base(SyntaxKind.TimeLiteral, span, text)
        => Value = TimeOnly.ParseExact(text[2..^1], "HH:mm:ss", CultureInfo.InvariantCulture);

    public TimeOnly Value { get; }
}

public enum IntervalBoundKind { Finite, NegativeInfinity, PositiveInfinity }

public readonly record struct IntervalBound(IntervalBoundKind Kind, ValueSyntax? Value)
{
    public bool IsInfinite => Kind is not IntervalBoundKind.Finite;
}

public sealed class IntervalLiteralSyntax : ValueSyntax
{
    internal IntervalLiteralSyntax(
        SourceSpan span,
        string text,
        IntervalBound lowerBound,
        IntervalBound upperBound,
        bool isLowerInclusive,
        bool isUpperInclusive)
        : base(SyntaxKind.IntervalLiteral, span, text,
            new[] { lowerBound.Value, upperBound.Value }.OfType<ValueSyntax>())
    {
        LowerBound = lowerBound;
        UpperBound = upperBound;
        IsLowerInclusive = isLowerInclusive;
        IsUpperInclusive = isUpperInclusive;
    }

    public IntervalBound LowerBound { get; }
    public IntervalBound UpperBound { get; }
    public bool IsLowerInclusive { get; }
    public bool IsUpperInclusive { get; }
}
