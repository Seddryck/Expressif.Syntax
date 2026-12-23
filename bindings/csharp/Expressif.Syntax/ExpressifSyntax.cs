using TreeSitter;
using TsNode = TreeSitter.Node;

namespace Expressif.Syntax;

public static class ExpressifSyntax
{
    internal static IReadOnlySet<string> SupportedValueNodeTypes { get; } = new HashSet<string>
    {
        "all_literal", "array_literal", "boolean_literal", "constant_reference", "incoming_value", "null_literal", "numeric_literal", "ordering_literal", "type_literal",
        "dictionary_literal", "grouping_literal", "interval_literal", "pair_literal", "quoted_literal", "quoted_typed_literal", "record_access", "record_literal", "tagged_record_literal", "temporal_literal", "tuple_literal", "variable", "vector_literal",
    };

    public static RootExpressionSyntax Parse(string source)
    {
        var document = ParseDocument(source);
        if (document.Definitions.Count != 0)
        {
            var definition = document.Definitions[0];
            throw new ExpressifSyntaxException("A single expression cannot contain definitions.",
                [new SyntaxError("named_definition", definition.Span, definition.Text, false)]);
        }

        return document.EntryExpression ?? throw new ExpressifSyntaxException("The source contains no expression.",
            [new SyntaxError("root_expression", new SourceSpan(source.Length, 0), string.Empty, true)]);
    }

    public static SourceFileSyntax ParseDocument(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        using var language = new Language(GetGrammarLibraryName(), "tree_sitter_expressif");
        using var parser = new Parser(language);
        using var tree = parser.Parse(source) ?? throw new ExpressifSyntaxException("Tree-sitter did not produce a syntax tree.", []);
        var root = tree.RootNode;

        if (root.HasError)
        {
            var errors = CollectErrors(root).ToArray();
            if (errors.Length == 0)
                errors = [new SyntaxError(root.Type, Span(root), root.Text, false)];
            throw new ExpressifSyntaxException("The source contains syntax errors.", errors);
        }

        var definitions = StructuralChildren(root)
            .Where(child => child.Type == "named_definition")
            .Select(BindNamedDefinition).ToArray();
        var expression = root.NamedChildren.FirstOrDefault(child => child.Type == "root_expression");
        var boundExpression = expression is null ? null : BindRootExpression(expression);

        var comments = Descendants(root)
            .Where(node => node.Type is "line_comment" or "block_comment")
            .Select(BindComment)
            .ToArray();

        return new(new SourceSpan(0, source.Length), source, definitions, boundExpression, comments);
    }

    private static NamedDefinitionSyntax BindNamedDefinition(TsNode node)
    {
        var name = node.GetChildForField("name") ?? throw Unknown(node);
        var body = node.GetChildForField("body") ?? throw Unknown(node);
        var receiver = node.GetChildForField("receiver");
        var parameters = node.GetChildForField("parameters");
        var result = node.GetChildForField("result");
        return new(Span(node), node.Text, name.Text, Span(name),
            receiver is null ? null : BindDefinitionReceiver(receiver),
            parameters is null ? [] : StructuralChildren(parameters).Select(BindDefinitionParameter).ToArray(),
            parameters is not null,
            result is null ? null : BindDefinitionContract(result),
            BindRootExpression(body));
    }

    private static DefinitionReceiverSyntax BindDefinitionReceiver(TsNode node)
    {
        var contract = node.GetChildForField("contract");
        return new(Span(node), node.Text, contract is null ? null : BindDefinitionContract(contract),
            StructuralChildren(node).Where(child => child.Type == "definition_receiver_component")
                .Select(BindDefinitionReceiverComponent).ToArray());
    }

    private static DefinitionReceiverComponentSyntax BindDefinitionReceiverComponent(TsNode node)
    {
        var name = node.GetChildForField("name") ?? throw Unknown(node);
        var contract = node.GetChildForField("contract") ?? throw Unknown(node);
        return new(Span(node), node.Text, name.Text, Span(name), BindDefinitionContract(contract));
    }

    private static DefinitionParameterSyntax BindDefinitionParameter(TsNode node)
    {
        var name = node.GetChildForField("name") ?? throw Unknown(node);
        var contract = node.GetChildForField("contract");
        var defaultValue = node.GetChildForField("default");
        return new(Span(node), node.Text, name.Text, Span(name),
            contract is null ? null : BindDefinitionContract(contract),
            defaultValue is null ? null : BindExpression(defaultValue));
    }

    private static DefinitionContractSyntax BindDefinitionContract(TsNode node)
    {
        var type = node.GetChildForField("type") ?? throw Unknown(node);
        return new(Span(node), node.Text, (TypeLiteralSyntax)BindValue(type),
            node.GetChildForField("strict") is not null);
    }

    private static NamedInvocationSyntax BindNamedInvocation(TsNode node)
    {
        var name = node.GetChildForField("name") ?? throw Unknown(node);
        var argumentList = StructuralChildren(node).FirstOrDefault(child => child.Type == "argument_list");
        var arguments = argumentList is null
            ? []
            : StructuralChildren(argumentList).Select(BindArgument).ToArray();
        return new(Span(node), node.Text, name.Text, Span(name),
            node.GetChildForField("open") is not null, arguments);
    }

    private static CommentSyntax BindComment(TsNode node) => node.Type switch
    {
        "line_comment" => new LineCommentSyntax(Span(node), node.Text),
        "block_comment" => new BlockCommentSyntax(Span(node), node.Text),
        _ => throw Unknown(node),
    };

    private static IEnumerable<TsNode> Descendants(TsNode node)
    {
        foreach (var child in node.NamedChildren)
        {
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }

    private static OpenExpressionSyntax BindOpen(TsNode node)
    {
        var expressions = StructuralChildren(node).Select(BindExpression).ToArray();
        var source = expressions.FirstOrDefault() is TupleProjectionSyntax or NamedTupleReferenceSyntax or PairComponentAccessSyntax
            ? expressions[0]
            : null;
        var pipeline = expressions.Skip(source is null ? 0 : 1).ToArray();
        return new(Span(node), node.Text, source, pipeline);
    }

    private static ClosedExpressionSyntax BindClosed(TsNode node)
    {
        var children = StructuralChildren(node).ToArray();
        if (children.Length == 0)
            throw Unknown(node);

        var value = BindValue(children[0]);
        var pipeline = children.Skip(1).Select(BindExpression).ToArray();
        return new(Span(node), node.Text, value, pipeline);
    }

    private static TupleBindingShorthandSyntax BindTupleBindingShorthand(TsNode node)
    {
        var name = node.GetChildForField("name") ?? throw Unknown(node);
        var tilde = node.GetChildForField("tilde") ?? throw Unknown(node);
        var nameSpan = Span(name);
        var tildeSpan = Span(tilde);
        return new(Span(node), node.Text, name.Text,
            tildeSpan.Start < nameSpan.Start ? TupleBindingDirection.Prefix : TupleBindingDirection.Postfix,
            nameSpan, tildeSpan);
    }

    private static FunctionCallSyntax BindFunctionCall(TsNode node)
    {
        if (node.Type != "function_call")
            throw Unknown(node);

        var name = node.GetChildForField("name") ?? StructuralChildren(node).FirstOrDefault(n => n.Type == "function_name")
            ?? throw Unknown(node);
        var argumentList = StructuralChildren(node).FirstOrDefault(n => n.Type == "argument_list");
        var arguments = argumentList is null
            ? []
            : StructuralChildren(argumentList).Select(BindArgument).ToArray();
        var suffix = node.Text.AsSpan(name.Text.Length).TrimStart();
        return new(Span(node), node.Text, name.Text, suffix.StartsWith("("), arguments);
    }

    private static ControlFlowCallSyntax BindControlFlowCall(TsNode node)
    {
        var name = node.GetChildForField("name") ?? throw Unknown(node);
        var branchList = StructuralChildren(node).FirstOrDefault(child => child.Type == "control_flow_branch_list")
            ?? throw Unknown(node);
        return new(
            Span(node),
            node.Text,
            name.Text,
            StructuralChildren(branchList).Select(BindControlFlowBranch).ToArray());
    }

    private static ControlFlowBranchSyntax BindControlFlowBranch(TsNode node)
    {
        var action = node.GetChildForField("action") ?? throw Unknown(node);
        if (node.Type == "control_flow_fallback")
            return new ControlFlowFallbackSyntax(Span(node), node.Text, BindExpression(action));

        var condition = node.GetChildForField("condition") ?? throw Unknown(node);
        return node.Type == "control_flow_branch"
            ? new ConditionalControlFlowBranchSyntax(
                Span(node), node.Text, BindExpression(condition), BindExpression(action))
            : throw Unknown(node);
    }

    private static ArgumentSyntax BindArgument(TsNode node) => node.Type switch
    {
        "positional_argument" => BindPositionalArgument(node),
        "spread_argument" => BindSpreadArgument(node),
        "named_argument" => BindNamedArgument(node),
        _ => throw Unknown(node),
    };

    private static PositionalArgumentSyntax BindPositionalArgument(TsNode node)
    {
        var valueNode = SingleNamedChild(node, "positional_argument");
        var value = BindExpression(valueNode);
        return new(Span(node), node.Text, value);
    }

    private static SpreadArgumentSyntax BindSpreadArgument(TsNode node)
    {
        var valueNode = node.GetChildForField("value");
        return new(Span(node), node.Text, valueNode is null ? null : BindExpression(valueNode));
    }

    private static NamedArgumentSyntax BindNamedArgument(TsNode node)
    {
        var nameContainer = node.GetChildForField("name") ?? throw Unknown(node);
        var visibility = SingleNamedChild(nameContainer, nameContainer.Type);
        var name = visibility.Type == "public_argument_name"
            ? SingleNamedChild(visibility, visibility.Type)
            : visibility;
        var value = node.GetChildForField("value") ?? throw Unknown(node);
        QuotingStyle? quotingStyle = name.Type switch
        {
            "double_quoted_literal" => QuotingStyle.DoubleQuote,
            "backtick_quoted_literal" => QuotingStyle.Backtick,
            "unquoted_argument_name" or "private_argument_name" => null,
            _ => throw Unknown(name),
        };
        var nameValue = quotingStyle is null ? name.Text : name.Text[1..^1];
        var nameSyntax = new ArgumentNameSyntax(
            Span(visibility), visibility.Text, nameValue,
            visibility.Type == "private_argument_name", quotingStyle);
        return new(Span(node), node.Text, nameSyntax, BindExpression(value));
    }

    private static InputBindingExpressionSyntax BindInputBindingExpression(TsNode node)
    {
        var binding = node.GetChildForField("binding");
        var body = node.GetChildForField("body") ?? throw Unknown(node);
        return new(Span(node), node.Text,
            binding is null ? null : BindBindingPattern(binding),
            BindRootExpression(body));
    }

    private static BindingPatternSyntax BindBindingPattern(TsNode node) => node.Type switch
    {
        "binding_name" => new BindingNameSyntax(Span(node), node.Text),
        "positional_binding_pattern" => new PositionalBindingPatternSyntax(Span(node), node.Text,
            StructuralChildren(node).Select(child => (BindingNameSyntax)BindBindingPattern(child)).ToArray()),
        _ => throw Unknown(node),
    };

    private static ParameterizedExpressionSyntax BindParameterizedExpression(TsNode node)
    {
        var source = node.GetChildForField("source") ?? throw Unknown(node);
        var expression = node.GetChildForField("expression") ?? throw Unknown(node);
        return new(Span(node), node.Text, BindExpression(source), BindOpen(expression));
    }

    private static ParenthesizedExpressionSyntax BindParenthesizedExpression(TsNode node)
    {
        var expression = node.GetChildForField("expression") ?? throw Unknown(node);
        return new(Span(node), node.Text, BindRootExpression(expression));
    }

    private static MapShorthandSyntax BindMapShorthand(TsNode node)
    {
        var expression = node.GetChildForField("expression") ?? throw Unknown(node);
        return new(Span(node), node.Text, BindOpen(expression));
    }

    private static ValueReferenceStageSyntax BindValueReferenceStage(TsNode node)
    {
        var reference = node.GetChildForField("reference") ?? throw Unknown(node);
        return new(Span(node), node.Text, (VariableSyntax)BindValue(reference));
    }

    private static GroupingMapShorthandSyntax BindGroupingMapShorthand(TsNode node)
    {
        var expression = node.GetChildForField("expression") ?? throw Unknown(node);
        return new(Span(node), node.Text, BindOpen(expression));
    }

    private static UnaryExpressionSyntax BindUnaryExpression(TsNode node)
    {
        var @operator = node.GetChildForField("operator") ?? throw Unknown(node);
        var operand = node.GetChildForField("operand") ?? throw Unknown(node);
        return new(
            Span(node),
            node.Text,
            new UnaryOperatorSyntax(Span(@operator), @operator.Text),
            BindExpression(operand));
    }

    private static GuardedExpressionSyntax BindGuardedExpression(TsNode node)
    {
        var expression = node.GetChildForField("expression") ?? throw Unknown(node);
        return new(Span(node), node.Text, BindExpression(expression));
    }

    private static BinaryExpressionSyntax BindBinaryExpression(TsNode node)
    {
        var left = node.GetChildForField("left") ?? throw Unknown(node);
        var @operator = node.GetChildForField("operator") ?? throw Unknown(node);
        var right = node.GetChildForField("right") ?? throw Unknown(node);
        return new(
            Span(node),
            node.Text,
            BindExpression(left),
            new BinaryOperatorSyntax(Span(@operator), @operator.Text),
            BindExpression(right));
    }

    private static ConditionalExpressionSyntax BindConditionalExpression(TsNode node)
    {
        var left = node.GetChildForField("left") ?? throw Unknown(node);
        var @operator = node.GetChildForField("operator") ?? throw Unknown(node);
        var right = node.GetChildForField("right") ?? throw Unknown(node);
        var direction = @operator.Text switch
        {
            "?>" => ConditionalDirection.Forward,
            "<?" => ConditionalDirection.Backward,
            _ => throw Unknown(@operator),
        };
        return new(
            Span(node),
            node.Text,
            BindExpression(left),
            new ConditionalOperatorSyntax(Span(@operator), @operator.Text, direction),
            BindExpression(right));
    }

    private static RootExpressionSyntax BindRootExpression(TsNode node)
    {
        if (node.Type == "root_expression")
            node = SingleNamedChild(node, "root_expression");

        return node.Type switch
        {
            "open_expression" => BindOpen(node),
            "closed_expression" => BindClosed(node),
            _ => throw Unknown(node),
        };
    }

    private static ExpressionSyntax BindExpression(TsNode node) => node.Type switch
    {
        "closed_expression" => BindClosed(node),
        "control_flow_call" => BindControlFlowCall(node),
        "binary_expression" => BindBinaryExpression(node),
        "conditional_expression" => BindConditionalExpression(node),
        "function_call" => BindFunctionCall(node),
        "named_invocation" => BindNamedInvocation(node),
        "named_tuple_reference" => new NamedTupleReferenceSyntax(Span(node), node.Text),
        "tuple_binding_shorthand" => BindTupleBindingShorthand(node),
        "guarded_expression" => BindGuardedExpression(node),
        "grouping_map_shorthand" => BindGroupingMapShorthand(node),
        "input_binding_expression" => BindInputBindingExpression(node),
        "map_shorthand" => BindMapShorthand(node),
        "open_expression" => BindOpen(node),
        "pair_component_access" => BindPairComponentAccess(node),
        "parameterized_expression" => BindParameterizedExpression(node),
        "parenthesized_expression" => BindParenthesizedExpression(node),
        "tuple_projection" => BindTupleProjection(node),
        "unary_expression" => BindUnaryExpression(node),
        "value_reference_stage" => BindValueReferenceStage(node),
        _ => BindValue(node),
    };

    private static TupleProjectionSyntax BindTupleProjection(TsNode node)
    {
        var rootNode = node.GetChildForField("root");
        var root = rootNode is null ? null : new ExpressionRootSyntax(Span(rootNode), rootNode.Text);
        var direction = node.GetChildForField("direction");
        var index = node.GetChildForField("index") ?? throw Unknown(node);
        var parsedDirection = direction?.Type switch
        {
            null when root is not null => TupleProjectionDirection.FromStart,
            "from_start" => TupleProjectionDirection.FromStart,
            "from_end" => TupleProjectionDirection.FromEnd,
            _ => throw Unknown(direction ?? node),
        };
        return new(
            Span(node),
            node.Text,
            parsedDirection,
            BindSemanticValue(index, () => int.Parse(index.Text, System.Globalization.CultureInfo.InvariantCulture)),
            root);
    }

    private static PairComponentAccessSyntax BindPairComponentAccess(TsNode node) => new(
        Span(node),
        node.Text,
        node.Text switch
        {
            "$key" => PairComponent.Key,
            "$value" => PairComponent.Value,
            _ => throw Unknown(node),
        });

    private static ValueSyntax BindValue(TsNode node) => BindSemanticValue(node, () => node.Type switch
        {
            "constant_reference" => new ConstantReferenceSyntax(Span(node), node.Text),
            "variable" => new VariableSyntax(Span(node), node.Text),
            "incoming_value" => new IncomingValueSyntax(Span(node), node.Text),
            "type_literal" => new TypeLiteralSyntax(Span(node), node.Text),
            "record_access" => BindRecordAccess(node),
            "numeric_literal" => new NumericLiteralSyntax(Span(node), node.Text),
            "boolean_literal" => new BooleanLiteralSyntax(Span(node), node.Text),
            "ordering_literal" => new OrderingLiteralSyntax(Span(node), node.Text),
            "all_literal" => new AllLiteralSyntax(Span(node), node.Text),
            "null_literal" => new NullLiteralSyntax(Span(node), node.Text),
            "quoted_typed_literal" => BindQuotedTypedLiteral(node),
            "double_quoted_literal" => new QuotedLiteralSyntax(Span(node), node.Text, QuotingStyle.DoubleQuote),
            "backtick_quoted_literal" => new QuotedLiteralSyntax(Span(node), node.Text, QuotingStyle.Backtick),
            "date_literal" => new DateLiteralSyntax(Span(node), node.Text),
            "date_time_literal" => new DateTimeLiteralSyntax(Span(node), node.Text),
            "time_literal" => new TimeLiteralSyntax(Span(node), node.Text),
            "array_literal" => new ArrayLiteralSyntax(Span(node), node.Text, StructuralChildren(node).Select(BindArrayElement).ToArray()),
            "tuple_literal" => new TupleLiteralSyntax(Span(node), node.Text, StructuralChildren(node).Select(BindTupleElement).ToArray()),
            "vector_literal" => new VectorLiteralSyntax(Span(node), node.Text, StructuralChildren(node).Select(BindVectorElement).ToArray()),
            "pair_literal" => BindPairLiteral(node),
            "grouping_literal" => new GroupingLiteralSyntax(Span(node), node.Text, StructuralChildren(node).Select(BindPairLiteral).ToArray()),
            "dictionary_literal" => new DictionaryLiteralSyntax(Span(node), node.Text, StructuralChildren(node).Select(BindPairLiteral).ToArray()),
            "record_literal" => new RecordLiteralSyntax(Span(node), node.Text, StructuralChildren(node).Select(BindRecordEntry).ToArray()),
            "tagged_record_literal" => BindTaggedRecordLiteral(node),
            "interval_literal" => BindInterval(node),
            "value" or "quoted_literal" or "temporal_literal" => BindValue(SingleNamedChild(node, node.Type)),
            _ => throw Unknown(node),
        });

    private static QuotedTypedLiteralSyntax BindQuotedTypedLiteral(TsNode node)
    {
        var representation = node.GetChildForField("representation") ?? throw Unknown(node);
        var type = node.GetChildForField("type");
        return new(
            Span(node),
            node.Text,
            new QuotedLiteralSyntax(Span(representation), representation.Text, QuotingStyle.DoubleQuote),
            type is null ? null : new TypeLiteralSyntax(Span(type), type.Text));
    }

    private static PairLiteralSyntax BindPairLiteral(TsNode node)
    {
        var key = node.GetChildForField("key") ?? throw Unknown(node);
        var value = node.GetChildForField("value") ?? throw Unknown(node);
        return new(Span(node), node.Text, BindPairOperand(key), BindPairOperand(value));
    }

    private static VectorElementSyntax BindVectorElement(TsNode node)
    {
        if (node.Type != "vector_element")
            throw Unknown(node);

        var expression = node.GetChildForField("expression");
        return new(Span(node), node.Text, expression is null ? null : BindExpression(expression), node.GetChildForField("spread") is not null);
    }

    private static ExpressionSyntax BindPairOperand(TsNode node)
    {
        if (node.Type != "root_expression")
            throw Unknown(node);

        var expression = SingleNamedChild(node, "root_expression");
        if (expression.Type == "closed_expression")
        {
            var children = StructuralChildren(expression).ToArray();
            if (children.Length == 1)
                return BindValue(children[0]);
        }

        return BindRootExpression(expression);
    }

    private static ArrayElementSyntax BindArrayElement(TsNode node)
    {
        if (node.Type != "array_element")
            throw Unknown(node);

        var expression = node.GetChildForField("expression");
        return new(Span(node), node.Text, expression is null ? null : BindExpression(expression), node.GetChildForField("spread") is not null);
    }

    private static TupleElementSyntax BindTupleElement(TsNode node)
    {
        if (node.Type != "tuple_element")
            throw Unknown(node);

        var expression = node.GetChildForField("expression");
        return new(Span(node), node.Text, expression is null ? null : BindExpression(expression), node.GetChildForField("spread") is not null);
    }

    private static T BindSemanticValue<T>(TsNode node, Func<T> bind)
    {
        try
        {
            return bind();
        }
        catch (Exception exception) when (exception is FormatException or OverflowException)
        {
            throw new ExpressifSyntaxException(
                "The source contains a value that cannot be represented.",
                [new SyntaxError(node.Type, Span(node), node.Text, false)],
                exception);
        }
    }

    private static IntervalLiteralSyntax BindInterval(TsNode node)
    {
        var shorthand = StructuralChildren(node).FirstOrDefault(child => child.Type == "interval_shorthand");
        if (shorthand is not null)
        {
            var zeroIndex = node.Text.IndexOf('0');
            var zero = zeroIndex < 0
                ? null
                : new NumericLiteralSyntax(new SourceSpan(node.StartIndex + zeroIndex, 1), "0");
            return shorthand.Text switch
            {
                "(0+)" => new(Span(node), node.Text,
                    new(IntervalBoundKind.Finite, zero), new(IntervalBoundKind.PositiveInfinity, null), true, true),
                "(+)" => new(Span(node), node.Text,
                    new(IntervalBoundKind.Finite, new NumericLiteralSyntax(new SourceSpan(node.StartIndex + 2, 0), "0")),
                    new(IntervalBoundKind.PositiveInfinity, null), false, true),
                "(0-)" => new(Span(node), node.Text,
                    new(IntervalBoundKind.NegativeInfinity, null), new(IntervalBoundKind.Finite, zero), true, true),
                "(-)" => new(Span(node), node.Text,
                    new(IntervalBoundKind.NegativeInfinity, null),
                    new(IntervalBoundKind.Finite, new NumericLiteralSyntax(new SourceSpan(node.StartIndex + 2, 0), "0")), true, false),
                "(positive)" => BindZeroInterval(node, true, true),
                "(negative)" => BindZeroInterval(node, false, true),
                "(absolutely-positive)" => BindZeroInterval(node, true, false),
                "(absolutely-negative)" => BindZeroInterval(node, false, false),
                _ when shorthand.Text[1] is '>' or '<' => BindComparisonInterval(node, shorthand.Text),
                _ => throw Unknown(shorthand),
            };
        }

        var lower = node.GetChildForField("lower_bound") ?? throw Unknown(node);
        var upper = node.GetChildForField("upper_bound") ?? throw Unknown(node);
        var lowerDelimiter = node.GetChildForField("lower_delimiter") ?? throw Unknown(node);
        var upperDelimiter = node.GetChildForField("upper_delimiter") ?? throw Unknown(node);
        return new(Span(node), node.Text, BindIntervalBound(lower), BindIntervalBound(upper),
            lowerDelimiter.Text == "[",
            upperDelimiter.Text == "]");
    }

    private static IntervalLiteralSyntax BindZeroInterval(TsNode node, bool positive, bool inclusive)
    {
        var zero = new NumericLiteralSyntax(new SourceSpan(node.StartIndex + 2, 0), "0");
        return positive
            ? new(Span(node), node.Text,
                new(IntervalBoundKind.Finite, zero), new(IntervalBoundKind.PositiveInfinity, null), inclusive, true)
            : new(Span(node), node.Text,
                new(IntervalBoundKind.NegativeInfinity, null), new(IntervalBoundKind.Finite, zero), true, inclusive);
    }

    private static IntervalLiteralSyntax BindComparisonInterval(TsNode node, string shorthand)
    {
        var operatorLength = shorthand[2] == '=' ? 2 : 1;
        var valueOffset = 1 + operatorLength;
        var valueText = shorthand[valueOffset..^1];
        var valueStart = node.Text.IndexOf(valueText, StringComparison.Ordinal);
        var value = new NumericLiteralSyntax(new SourceSpan(node.StartIndex + valueStart, valueText.Length), valueText);
        var inclusive = operatorLength == 2;
        return shorthand[1] == '>'
            ? new(Span(node), node.Text,
                new(IntervalBoundKind.Finite, value), new(IntervalBoundKind.PositiveInfinity, null), inclusive, true)
            : new(Span(node), node.Text,
                new(IntervalBoundKind.NegativeInfinity, null), new(IntervalBoundKind.Finite, value), true, inclusive);
    }

    private static IntervalBound BindIntervalBound(TsNode node)
    {
        var bound = SingleNamedChild(node, "interval_bound");
        return bound.Type == "infinite_bound"
            ? new(bound.Text == "+INF" ? IntervalBoundKind.PositiveInfinity : IntervalBoundKind.NegativeInfinity, null)
            : new(IntervalBoundKind.Finite, BindValue(bound));
    }

    private static RecordEntrySyntax BindRecordEntry(TsNode node) => node.Type switch
    {
        "record_field" => BindRecordField(node),
        "record_spread" => new RecordSpreadSyntax(Span(node), node.Text),
        _ => throw Unknown(node),
    };

    private static TaggedRecordLiteralSyntax BindTaggedRecordLiteral(TsNode node)
    {
        var tag = node.GetChildForField("tag") ?? throw Unknown(node);
        var record = node.GetChildForField("record") ?? throw Unknown(node);
        return new(
            Span(node),
            node.Text,
            tag.Text,
            Span(tag),
            (RecordLiteralSyntax)BindValue(record));
    }

    private static RecordAccessSyntax BindRecordAccess(TsNode node)
    {
        var rootNode = node.GetChildForField("root");
        var root = rootNode is null ? null : new ExpressionRootSyntax(Span(rootNode), rootNode.Text);
        var fields = node.NamedChildren
            .Where(child => child.Type != "expression_root")
            .Select(selector => SingleNamedChild(selector, selector.Type))
            .Select(field => field.Type switch
            {
                "named_record_field" => new RecordFieldSelector(field.Text.TrimStart('.'), null),
                "positional_record_field" => new RecordFieldSelector(null,
                    BindSemanticValue(field, () => int.Parse(
                        field.Text.AsSpan(field.Text[0] == '.' ? 1 : 0),
                        System.Globalization.CultureInfo.InvariantCulture))),
                _ => throw Unknown(field),
            });
        return new(Span(node), node.Text, root, fields);
    }

    private static RecordFieldSyntax BindRecordField(TsNode node)
    {
        var nameContainer = node.GetChildForField("name") ?? throw Unknown(node);
        var visibility = SingleNamedChild(nameContainer, nameContainer.Type);
        var name = visibility.Type == "public_record_field_name"
            ? SingleNamedChild(visibility, visibility.Type)
            : visibility;
        var value = node.GetChildForField("value");
        QuotingStyle? quotingStyle = name.Type switch
        {
            "double_quoted_literal" => QuotingStyle.DoubleQuote,
            "backtick_quoted_literal" => QuotingStyle.Backtick,
            "unquoted_record_field_name" or "private_record_field_name" => null,
            _ => throw Unknown(name),
        };
        var nameText = quotingStyle is null ? name.Text : name.Text[1..^1];
        var nameSyntax = new RecordFieldNameSyntax(
            Span(visibility), visibility.Text, nameText,
            visibility.Type == "private_record_field_name", quotingStyle);
        return new(Span(node), node.Text, nameSyntax, value is null ? null : BindExpression(value), node.GetChildForField("spread") is not null);
    }

    private static TsNode SingleNamedChild(TsNode node, string container)
    {
        var children = StructuralChildren(node).ToArray();
        return children.Length == 1
            ? children[0]
            : throw new ExpressifBindingException($"Expected one named child below '{container}', but found {children.Length}.");
    }

    private static IEnumerable<TsNode> StructuralChildren(TsNode node) =>
        node.NamedChildren.Where(child => child.Type is not "line_comment" and not "block_comment");

    private static IEnumerable<SyntaxError> CollectErrors(TsNode node)
    {
        if (node.IsError || node.IsMissing)
            yield return new SyntaxError(node.Type, Span(node), node.Text, node.IsMissing);

        foreach (var child in node.NamedChildren)
        foreach (var error in CollectErrors(child))
            yield return error;
    }

    private static SourceSpan Span(TsNode node) => new(node.StartIndex, node.EndIndex - node.StartIndex);
    private static ExpressifBindingException Unknown(TsNode node) =>
        new($"Cannot bind named Tree-sitter node type '{node.Type}' at {node.StartIndex}.");

    private static string GetGrammarLibraryName() => OperatingSystem.IsWindows()
        ? "tree-sitter-expressif.dll"
        : OperatingSystem.IsMacOS() ? "libtree-sitter-expressif.dylib" : "libtree-sitter-expressif.so";
}

public sealed record SyntaxError(string NodeType, SourceSpan Span, string Text, bool IsMissing);

public sealed class ExpressifSyntaxException : Exception
{
    internal ExpressifSyntaxException(
        string message,
        IReadOnlyList<SyntaxError> errors,
        Exception? innerException = null)
        : base(message, innerException) => Errors = errors;

    public IReadOnlyList<SyntaxError> Errors { get; }
}

public sealed class ExpressifBindingException : Exception
{
    internal ExpressifBindingException(string message) : base(message) { }
}
