/**
 * @file Tree-sitter grammar for the Expressif expression language
 * @author Cédric L. Charlier <seddryck@gmail.com>
 * @license Apache-2.0
 */

/// <reference types="tree-sitter-cli/dsl" />
// @ts-check

const ordinaryExpression = ($) => choice(
  $.control_flow_call,
  $.function_call,
  $.named_invocation,
  $.tuple_binding_shorthand,
  $.map_shorthand,
  $.grouping_map_shorthand,
  $.tuple_projection,
  prec(-1, $.pair_component_access),
  $.named_tuple_reference,
  $.parenthesized_expression,
);

const privateName = /_[A-Za-z0-9_]*(?:-[A-Za-z0-9_]+)*/;
const unquotedPublicName = /[A-Za-z][A-Za-z0-9_]*(?:-[A-Za-z0-9_]+)*/;

export default grammar({
  name: "expressif",

  extras: ($) => [
    /[\s\uFEFF\u2060\u200B]/,
    $.line_comment,
    $.block_comment,
  ],

  externals: ($) => [
    $._binding_prefix_tilde,
    $._binding_postfix_name,
    $._tagged_record_name,
    $._boolean_operator,
    $.date_literal,
    $.date_time_literal,
    $.time_literal,
  ],

  supertypes: ($) => [
    $.value,
    $.quoted_literal,
    $.temporal_literal,
    $.expression,
  ],

  conflicts: ($) => [
    [$.array_element, $.record_spread],
    [$.value, $._compound_value],
    [$.expression, $._pipeline_expression],
    [$.expression, $._shorthand_operand],
    [$._map_shorthand_expression, $.value],
    [$.root_expression, $._parenthesized_pipeline_expression],
  ],

  rules: {
    source_file: ($) => optional(choice(
      $.root_expression,
      seq(repeat1($.named_definition), optional($.root_expression)),
    )),

    named_definition: ($) => seq(
      "%define",
      optional(seq(field("receiver", $.definition_receiver), ":>")),
      field("name", $.definition_name),
      optional(field("parameters", $.definition_parameter_list)),
      optional(seq("->", field("result", $.definition_contract))),
      "=",
      field("body", $.root_expression),
      ";",
    ),

    definition_name: (_) => token(prec(-2, /[A-Za-z][A-Za-z0-9]*(?:-[A-Za-z0-9]+)*/)),

    definition_receiver: ($) => choice(
      field("contract", $.definition_contract),
      seq(
        "(",
        field("component", $.definition_receiver_component),
        repeat1(seq(",", field("component", $.definition_receiver_component))),
        ")",
      ),
    ),

    definition_receiver_component: ($) => seq(
      field("name", $.definition_name),
      "->",
      field("contract", $.definition_contract),
    ),

    definition_parameter_list: ($) => seq(
      "(",
      optional(seq($.definition_parameter, repeat(seq(",", $.definition_parameter)))),
      ")",
    ),

    definition_parameter: ($) => seq(
      field("name", $.definition_name),
      optional(seq("->", field("contract", $.definition_contract))),
      optional(seq("=", field("default", $._argument_value))),
    ),

    definition_contract: ($) => seq(
      field("type", $.type_literal),
      optional(field("strict", "!")),
    ),

    named_invocation: ($) => seq(
      "&",
      field("name", alias(token.immediate(prec(-2, /[A-Za-z][A-Za-z0-9]*(?:-[A-Za-z0-9]+)*/)), $.definition_name)),
      optional(seq(
        field("open", "("),
        optional(choice($.argument_list, alias($._trailing_argument_list, $.argument_list))),
        ")",
      )),
    ),

    line_comment: (_) => token(prec(-1, seq("//", /[^\r\n]*/))),

    block_comment: (_) => token(prec(-1, seq("/*", /[^*]*\*+([^/*][^*]*\*+)*/, "/"))),

    root_expression: ($) => choice(
      $.open_expression,
      $.closed_expression,
    ),

    open_expression: ($) => prec.right(choice(
      seq(
        $.expression,
        repeat(choice(
          seq("|", $._pipeline_stage),
          alias($._pipeline_map_shorthand, $.map_shorthand),
          alias($._pipeline_grouping_map_shorthand, $.grouping_map_shorthand),
        )),
      ),
      alias($._leading_positional_binding_expression, $.input_binding_expression),
    )),

    closed_expression: ($) => prec.right(seq(
      $.value,
      repeat(choice(
        seq("|", $._pipeline_stage),
        alias($._pipeline_map_shorthand, $.map_shorthand),
        alias($._pipeline_grouping_map_shorthand, $.grouping_map_shorthand),
      )),
    )),

    map_shorthand: ($) => seq(
      "|>",
      field("expression", alias($._map_shorthand_expression, $.open_expression)),
    ),

    grouping_map_shorthand: ($) => seq(
      "|#>",
      field("expression", alias($._map_shorthand_expression, $.open_expression)),
    ),

    _map_shorthand_expression: ($) => choice(
      $.expression,
      $.record_access,
    ),

    // In a closed-expression pipeline, the next ordinary `|` belongs to the
    // outer pipeline. Alias the single mapped operation as an open expression
    // so both forms expose the same CST shape.
    _pipeline_map_shorthand: ($) => choice(
      prec(1, seq(
        "|>",
        field("expression", alias($.parenthesized_open_expression, $.open_expression)),
      )),
      seq(
        "|>",
        field("expression", alias($._map_shorthand_expression, $.open_expression)),
      ),
    ),

    _pipeline_grouping_map_shorthand: ($) => choice(
      prec(1, seq(
        "|#>",
        field("expression", alias($.parenthesized_open_expression, $.open_expression)),
      )),
      seq(
        "|#>",
        field("expression", alias($._map_shorthand_expression, $.open_expression)),
      ),
    ),

    expression: ($) => choice(
      $.conditional_expression,
      $.binary_expression,
      $.guarded_expression,
      $.unary_expression,
      ordinaryExpression($),
    ),

    binary_expression: ($) => prec.left(1, seq(
      field("left", choice($.binary_expression, $._shorthand_operand)),
      field("operator", $.binary_operator),
      field("right", $._shorthand_operand),
    )),

    binary_operator: ($) => choice(
      "->",
      $._boolean_operator,
    ),

    conditional_expression: ($) => seq(
      field("left", $._shorthand_operand),
      field("operator", $.conditional_operator),
      field("right", $._shorthand_operand),
    ),

    conditional_operator: (_) => choice("?>", "<?"),

    unary_expression: ($) => prec.right(2, seq(
      field("operator", $.unary_operator),
      field("operand", choice($.unary_expression, ordinaryExpression($), $._unary_value)),
    )),

    unary_operator: (_) => "!",

    // A brace-delimited operand cannot follow unary `!`: `!{` is reserved
    // for dictionary literals, and whitespace must not turn `! {` into one.
    _unary_value: ($) => choice(
      $.incoming_value,
      $.constant_reference,
      $.variable,
      $.type_literal,
      $.record_access,
      $.numeric_literal,
      $.boolean_literal,
      $.ordering_literal,
      $.quoted_typed_literal,
      $.all_literal,
      $.null_literal,
      $.quoted_literal,
      $.temporal_literal,
      $.vector_literal,
      $.tuple_literal,
      $.pair_literal,
      $.grouping_literal,
      $.dictionary_literal,
      $.tagged_record_literal,
      $.interval_literal,
    ),

    guarded_expression: ($) => prec.right(2, seq(
      "*",
      field("expression", choice(
        $.guarded_expression,
        $.unary_expression,
        ordinaryExpression($),
        $.value,
      )),
    )),

    _shorthand_operand: ($) => choice(
      $.guarded_expression,
      $.unary_expression,
      ordinaryExpression($),
      $.value,
    ),

    // Binding stages are only reachable after an authored pipe and a source.
    _pipeline_stage: ($) => choice(
      $._pipeline_expression,
      $.input_binding_expression,
      $.value_reference_stage,
    ),

    value_reference_stage: ($) => field("reference", $.variable),

    _pipeline_expression: ($) => choice(
      $.conditional_expression,
      $.binary_expression,
      $.guarded_expression,
      $.unary_expression,
      $.control_flow_call,
      $.function_call,
      $.named_invocation,
      $.tuple_binding_shorthand,
      prec(1, $.record_access),
      $.tuple_projection,
      $.pair_component_access,
      $.named_tuple_reference,
      alias($._parenthesized_pipeline_expression, $.parenthesized_expression),
    ),

    _parenthesized_pipeline_expression: ($) => seq(
      "(",
      field("expression", choice(
        alias($._pipeline_open_expression, $.open_expression),
        $.closed_expression,
      )),
      ")",
    ),

    _pipeline_open_expression: ($) => prec.right(seq(
      $._pipeline_expression,
      repeat(seq("|", $._pipeline_stage)),
    )),

    parenthesized_expression: ($) => seq(
      "(",
      field("expression", $.root_expression),
      ")",
    ),

    // Preserve the open-expression shape expected by map shorthand while
    // retaining the parenthesized expression as its single operation.
    parenthesized_open_expression: ($) => prec(1, $.parenthesized_expression),

    tuple_projection: ($) => choice(
      seq(
        field("root", alias(/\^+\$/, $.expression_root)),
        field("index", alias(token.immediate(prec(-1, /(?:0|[1-9][0-9]*)/)), $.tuple_index)),
      ),
      seq(
        field("direction", alias("$", $.from_start)),
        field("index", alias(token.immediate(prec(-1, /(?:0|[1-9][0-9]*)/)), $.tuple_index)),
      ),
      seq(
        "$",
        field("direction", alias(token.immediate("^"), $.from_end)),
        field("index", alias(token.immediate(prec(-1, /(?:0|[1-9][0-9]*)/)), $.tuple_index)),
      ),
      seq(
        "$",
        field("direction", alias(token.immediate("-"), $.from_end)),
        field("index", alias(token.immediate(prec(-1, /[1-9][0-9]*/)), $.tuple_index)),
      ),
    ),

    pair_component_access: (_) => token(prec(1, /\$(?:key|value)/)),

    named_tuple_reference: (_) => token(prec(1, /\$[A-Za-z][A-Za-z0-9]*(?:-[A-Za-z0-9]+)*/)),

    // Tilde binds a function name, never a call or an arbitrary expression.
    // Scanner lookahead enforces adjacency even across named comment extras.
    tuple_binding_shorthand: ($) => choice(
      seq(
        field("tilde", alias($._binding_prefix_tilde, "~")),
        field("name", alias(token.immediate(/[A-Za-z]+(?:-[A-Za-z]+)*/), $.function_name)),
      ),
      seq(
        field("name", alias($._binding_postfix_name, $.function_name)),
        field("tilde", token.immediate("~")),
      ),
    ),

    function_call: ($) => seq(
      field("name", alias($._function_name, $.function_name)),
      optional(seq(
        "(",
        optional(choice(
          $.argument_list,
          alias($._trailing_argument_list, $.argument_list),
        )),
        ")",
      )),
    ),

    _identifier: (_) => /[A-Za-z]+/,

    _alphanumeric_identifier: (_) => /[A-Za-z][A-Za-z0-9]*[0-9][A-Za-z0-9]*/,

    _function_name: ($) => choice($._identifier, /[A-Za-z]+(?:-[A-Za-z]+)+/),

    argument_list: ($) => prec.left(seq(
      choice($.positional_argument, $.named_argument, $.spread_argument),
      repeat(seq(",", choice($.positional_argument, $.named_argument, $.spread_argument))),
    )),

    _trailing_argument_list: ($) => prec.right(seq(
      choice($.positional_argument, $.named_argument, $.spread_argument),
      repeat(seq(",", choice($.positional_argument, $.named_argument, $.spread_argument))),
      ",",
    )),

    positional_argument: ($) => $._argument_value,

    spread_argument: ($) => seq(
      "...",
      field("value", optional($._spread_operand)),
    ),

    _spread_operand: ($) => choice(
      alias($._nested_closed_expression, $.closed_expression),
      $.value,
      $.tuple_projection,
      $.pair_component_access,
      $.named_tuple_reference,
      $.parameterized_expression,
      $.parenthesized_expression,
      $.guarded_expression,
      $.unary_expression,
      $.binary_expression,
      $.conditional_expression,
    ),

    named_argument: ($) => seq(
      field("name", $.argument_name),
      ":=",
      field("value", $._argument_value),
    ),

    argument_name: ($) => choice(
      $.public_argument_name,
      $.private_argument_name,
    ),

    private_argument_name: (_) => privateName,

    public_argument_name: ($) => choice(
      alias($._function_name, $.unquoted_argument_name),
      $.unquoted_argument_name,
      $.double_quoted_literal,
      $.backtick_quoted_literal,
    ),

    unquoted_argument_name: ($) => choice(
      $._alphanumeric_identifier,
      token(prec(-1, unquotedPublicName)),
    ),

    _argument_value: ($) => choice(
      $.conditional_expression,
      $.binary_expression,
      $.guarded_expression,
      $.unary_expression,
      alias($._nested_closed_expression, $.closed_expression),
      $.value,
      $.tuple_projection,
      $.pair_component_access,
      $.named_tuple_reference,
      alias($._nested_open_expression, $.open_expression),
      $.parameterized_expression,
      $.parenthesized_expression,
    ),

    // Parentheses delimit the nested expression, so a function call or
    // function pipeline can be passed directly as a higher-order argument.
    _nested_open_expression: ($) => choice(
      alias($._leading_positional_binding_expression, $.input_binding_expression),
      seq(
        choice($.parenthesized_expression, $.unary_expression, $.binary_expression, $.conditional_expression, $.guarded_expression),
        "|",
        $._pipeline_stage,
        repeat(seq("|", $._pipeline_stage)),
      ),
      seq(
        $.map_shorthand,
        repeat(seq("|", $._pipeline_stage)),
      ),
      seq(
        $.grouping_map_shorthand,
        repeat(seq("|", $._pipeline_stage)),
      ),
      seq(
        choice($.control_flow_call, $.function_call, $.named_invocation, $.tuple_binding_shorthand),
        repeat(seq("|", $._pipeline_stage)),
      ),
      seq(
        choice($.tuple_projection, $.named_tuple_reference),
        "|",
        $._pipeline_stage,
        repeat(seq("|", $._pipeline_stage)),
      ),
      seq(
        $.pair_component_access,
        "|",
        $._pipeline_stage,
        repeat(seq("|", $._pipeline_stage)),
      ),
    ),

    // A positional argument is already delimited by its function call's
    // parentheses, so a closed pipeline does not need additional braces.
    // Require at least one pipeline operation here to keep literal arguments
    // unambiguous with the ordinary value alternative above.
    _nested_closed_expression: ($) => seq(
      $.value,
      choice(
        seq("|", $._pipeline_stage),
        alias($._pipeline_map_shorthand, $.map_shorthand),
        alias($._pipeline_grouping_map_shorthand, $.grouping_map_shorthand),
      ),
      repeat(choice(
        seq("|", $._pipeline_stage),
        alias($._pipeline_map_shorthand, $.map_shorthand),
        alias($._pipeline_grouping_map_shorthand, $.grouping_map_shorthand),
      )),
    ),

    // A grouped body stops at its closing parenthesis; otherwise the body owns
    // the remaining pipeline through the enclosing argument/expression boundary.
    input_binding_expression: ($) => prec.right(seq(
      optional(field("binding", choice($.binding_name, $.positional_binding_pattern))),
      ":>",
      field("body", choice(
        // Prefer a complete grouped body over extending its outer wrapper.
        prec(10, alias($.parenthesized_open_expression, $.open_expression)),
        $.root_expression,
      )),
    )),

    _leading_positional_binding_expression: ($) => prec.right(seq(
      field("binding", $.positional_binding_pattern),
      ":>",
      field("body", choice(
        prec(10, alias($.parenthesized_open_expression, $.open_expression)),
        $.root_expression,
      )),
    )),

    positional_binding_pattern: ($) => seq(
      "(",
      field("name", $.binding_name),
      ",",
      field("name", $.binding_name),
      repeat(seq(",", field("name", $.binding_name))),
      ")",
    ),

    binding_name: ($) => choice($._identifier, $._alphanumeric_identifier),

    parameterized_expression: ($) => prec.dynamic(3, seq(
      "{",
      field("source", choice($.value, $.tuple_projection, $.named_tuple_reference)),
      "|",
      field("expression", $.open_expression),
      "}",
    )),

    value: ($) => choice(
      $.incoming_value,
      $.constant_reference,
      $.variable,
      $.type_literal,
      $.record_access,
      $.numeric_literal,
      $.boolean_literal,
      $.ordering_literal,
      $.all_literal,
      $.null_literal,
      $.quoted_typed_literal,
      $.quoted_literal,
      $.temporal_literal,
      $.array_literal,
      $.vector_literal,
      $.tuple_literal,
      $.pair_literal,
      $.grouping_literal,
      $.dictionary_literal,
      $.record_literal,
      $.tagged_record_literal,
      $.interval_literal,
    ),

    interval_literal: ($) => seq(
      "I",
      choice(
        seq(
          field("lower_delimiter", choice("[", "(", "]")),
          field("lower_bound", $.interval_bound),
          ",",
          field("upper_bound", $.interval_bound),
          field("upper_delimiter", choice("]", ")", "[")),
        ),
        $.interval_shorthand,
      ),
    ),

    interval_bound: ($) => choice(
      $.numeric_literal,
      $.boolean_literal,
      $.quoted_typed_literal,
      $.quoted_literal,
      $.temporal_literal,
      $.infinite_bound,
    ),

    infinite_bound: (_) => choice("+INF", "-INF"),

    interval_shorthand: (_) => choice(
      "(0+)", "(+)", "(0-)", "(-)",
      "(positive)", "(negative)",
      "(absolutely-positive)", "(absolutely-negative)",
      /\((?:>=|<=|>|<)-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?\)/,
    ),

    array_literal: ($) => prec.dynamic(1, choice(
      seq("{", "}"),
      prec(1, seq(
        "{",
        $.array_element,
        repeat(seq(",", $.array_element)),
        "}",
      )),
      seq(
        "{",
        $.array_element,
        repeat(seq(",", $.array_element)),
        "}",
      ),
    )),

    array_element: ($) => choice(
      seq(
        field("spread", "..."),
        field("expression", optional($._positional_spread_operand)),
      ),
      field("expression", choice(
        alias($._tuple_binding_open_expression, $.open_expression),
        alias($._array_closed_expression, $.closed_expression),
        $._compound_value,
      )),
    ),

    _array_closed_expression: ($) => prec.right(2, seq(
      $._compound_value,
      choice(
        seq("|", $._pipeline_stage),
        alias($._pipeline_map_shorthand, $.map_shorthand),
        alias($._pipeline_grouping_map_shorthand, $.grouping_map_shorthand),
      ),
      repeat(choice(
        seq("|", $._pipeline_stage),
        alias($._pipeline_map_shorthand, $.map_shorthand),
        alias($._pipeline_grouping_map_shorthand, $.grouping_map_shorthand),
      )),
    )),

    _positional_spread_operand: ($) => choice(
      alias($._array_closed_expression, $.closed_expression),
      $._compound_value,
      $.parenthesized_expression,
      $.guarded_expression,
      $.unary_expression,
      $.binary_expression,
      $.conditional_expression,
    ),

    _compound_value: ($) => choice(
      $.incoming_value,
      $.constant_reference,
      $.variable,
      $.type_literal,
      $.record_access,
      $.numeric_literal,
      $.boolean_literal,
      $.ordering_literal,
      $.all_literal,
      $.null_literal,
      $.quoted_typed_literal,
      $.quoted_literal,
      $.temporal_literal,
      $.array_literal,
      $.vector_literal,
      $.tuple_literal,
      $.pair_literal,
      $.grouping_literal,
      $.dictionary_literal,
      $.record_literal,
      $.tagged_record_literal,
      $.interval_literal,
    ),

    tuple_literal: ($) => seq(
      "T",
      "(",
      choice(
        seq(
          alias($.tuple_leading_spread_element, $.tuple_element),
          repeat(seq(",", $.tuple_element)),
        ),
        seq(
          $.tuple_element,
          ",",
          $.tuple_element,
          repeat(seq(",", $.tuple_element)),
        ),
      ),
      ")",
    ),

    tuple_element: ($) => choice(
      seq(
        field("spread", "..."),
        field("expression", optional($._positional_spread_operand)),
      ),
      field("expression", choice(
        alias($._tuple_binding_open_expression, $.open_expression),
        alias($._array_closed_expression, $.closed_expression),
        $._compound_value,
      )),
    ),

    tuple_leading_spread_element: ($) => prec(1, seq(
      field("spread", "..."),
      field("expression", optional($._positional_spread_operand)),
    )),

    vector_literal: ($) => seq(
      "V",
      "(",
      optional(seq(
        $.vector_element,
        repeat(seq(",", $.vector_element)),
      )),
      ")",
    ),

    vector_element: ($) => choice(
      seq(
        field("spread", "..."),
        field("expression", optional($._positional_spread_operand)),
      ),
      field("expression", choice(
        alias($._tuple_binding_open_expression, $.open_expression),
        alias($._array_closed_expression, $.closed_expression),
        $._compound_value,
      )),
    ),

    control_flow_call: ($) => prec(2, seq(
      field("name", $.control_flow_name),
      "(",
      $.control_flow_branch_list,
      ")",
    )),

    control_flow_name: (_) => token(prec(2, choice(
      /[Ss][Ww][Ii][Tt][Cc][Hh]/,
      /[Tt][Rr][Yy]/,
    ))),

    control_flow_branch_list: ($) => seq(
      choice($.control_flow_branch, $.control_flow_fallback),
      repeat(seq(",", choice($.control_flow_branch, $.control_flow_fallback))),
      optional(","),
    ),

    control_flow_branch: ($) => seq(
      field("condition", $._argument_value),
      "=>",
      field("action", $._argument_value),
    ),

    control_flow_fallback: ($) => seq(
      "_",
      "=>",
      field("action", $._argument_value),
    ),

    _tuple_binding_open_expression: ($) => seq($.tuple_binding_shorthand),

    pair_literal: ($) => seq(
      "(",
      field("key", $.root_expression),
      "=>",
      field("value", $.root_expression),
      ")",
    ),

    _dictionary_pair_shorthand: ($) => seq(
      field("key", $.root_expression),
      "=>",
      field("value", $.root_expression),
    ),

    _dictionary_entry: ($) => choice(
      $.pair_literal,
      alias($._dictionary_pair_shorthand, $.pair_literal),
    ),

    grouping_literal: ($) => seq(
      "#{",
      optional(seq(
        $.pair_literal,
        repeat(seq(",", $.pair_literal)),
      )),
      "}",
    ),

    dictionary_literal: ($) => seq(
      "!{",
      optional(seq(
        $._dictionary_entry,
        repeat(seq(",", $._dictionary_entry)),
      )),
      "}",
    ),

    record_literal: ($) => choice(
      seq("{", ":", "}"),
      prec.dynamic(2, seq(
        "{",
        $._record_entry,
        repeat(seq(",", $._record_entry)),
        "}",
      )),
    ),

    tagged_record_literal: ($) => seq(
      field("tag", alias($._tagged_record_name, $.tagged_record_name)),
      field("record", $.record_literal),
    ),

    _record_entry: ($) => choice(
      $.record_field,
      $.record_spread,
    ),

    record_field: ($) => seq(
      field("name", $.record_field_name),
      ":=",
      choice(
        seq(
          field("spread", "..."),
          field("value", optional(choice($._compound_value, $.expression))),
        ),
        field("value", $._compound_value),
      ),
    ),

    record_spread: (_) => "...",

    incoming_value: (_) => "@_",

    constant_reference: (_) => /@![A-Za-z][A-Za-z0-9_]*(?:-[A-Za-z0-9_]+)*/,

    record_field_name: ($) => choice(
      $.private_record_field_name,
      $.public_record_field_name,
    ),

    private_record_field_name: (_) => privateName,

    public_record_field_name: ($) => choice(
      $.unquoted_record_field_name,
      $.double_quoted_literal,
      $.backtick_quoted_literal,
    ),

    unquoted_record_field_name: (_) => unquotedPublicName,

    numeric_literal: (_) => /-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?/,

    variable: (_) => /@[A-Za-z][A-Za-z0-9]*/,

    record_access: ($) => seq(
      choice(
        field("field", $.record_field_selector),
        seq(
          field("root", $.expression_root),
          field("field", $.original_record_field_selector),
        ),
      ),
      repeat(field("field", $.immediate_record_field_selector)),
    ),

    expression_root: (_) => /\^+\./,

    record_field_selector: ($) => choice(
      $.named_record_field,
      $.positional_record_field,
    ),

    immediate_record_field_selector: ($) => choice(
      alias(token.immediate(/\.[A-Za-z_][A-Za-z0-9_]*(?:-[A-Za-z0-9_]+)*/), $.named_record_field),
      alias(token.immediate(/\.(?:0|[1-9][0-9]*)/), $.positional_record_field),
    ),

    original_record_field_selector: ($) => choice(
      alias(token.immediate(prec(-1, /[A-Za-z_][A-Za-z0-9_]*(?:-[A-Za-z0-9_]+)*/)), $.named_record_field),
      alias(token.immediate(prec(-1, /(?:0|[1-9][0-9]*)/)), $.positional_record_field),
    ),

    named_record_field: (_) => /\.[A-Za-z_][A-Za-z0-9_]*(?:-[A-Za-z0-9_]+)*/,

    positional_record_field: (_) => /\.(?:0|[1-9][0-9]*)/,

    boolean_literal: (_) => choice("#true", "#false"),

    ordering_literal: (_) => choice("#less", "#equal", "#greater"),

    all_literal: (_) => "#all",

    type_literal: (_) => token(seq(":", /[A-Za-z][A-Za-z0-9]*(?:-[A-Za-z0-9]+)*/)),

    null_literal: (_) => "#null",

    quoted_typed_literal: ($) => seq(
      "#",
      field("representation", $.double_quoted_literal),
      field("type", optional($.type_literal)),
    ),

    quoted_literal: ($) => choice(
      $.double_quoted_literal,
      $.backtick_quoted_literal,
    ),

    // Quoted content is immediate and excludes CR/LF. This prevents global
    // whitespace extras from making multiline quoted literals valid.
    double_quoted_literal: ($) => seq(
      '"',
      repeat(choice($.double_quoted_content, $.escape_sequence)),
      '"',
    ),

    double_quoted_content: (_) => token.immediate(/[^"\\\r\n]+/),

    escape_sequence: (_) => token.immediate(/\\["\\]/),

    backtick_quoted_literal: ($) => seq(
      "`",
      optional($.backtick_quoted_content),
      "`",
    ),

    backtick_quoted_content: (_) => token.immediate(/[^`\r\n]+/),

    temporal_literal: ($) => choice(
      $.date_literal,
      $.date_time_literal,
      $.time_literal,
    ),

  },
});
