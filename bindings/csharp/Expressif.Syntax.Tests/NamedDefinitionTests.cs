namespace Expressif.Syntax.Tests;

public class NamedDefinitionTests
{
    [Test]
    public void DocumentPreservesDefinitionsInvocationAndSourceOrder()
    {
        const string source = "// start\n%define normalize-name = trim | upper;\n%define short-name = &normalize-name | first-chars(3);\n\"alphabet\" | &short-name";
        var document = ExpressifSyntax.ParseDocument(source);
        var definition = document.Definitions[1];
        var invocation = (NamedInvocationSyntax)((OpenExpressionSyntax)definition.Body).Pipeline[0];
        var entry = (ClosedExpressionSyntax)document.EntryExpression!;

        Assert.Multiple(() =>
        {
            Assert.That(document.Text, Is.EqualTo(source));
            Assert.That(document.Definitions.Select(x => x.Name), Is.EqualTo(new[] { "normalize-name", "short-name" }));
            Assert.That(document.Children, Is.EqualTo(new SyntaxNode[] { document.Comments[0], document.Definitions[0], definition, entry }));
            Assert.That(definition.Span, Is.EqualTo(new SourceSpan(source.IndexOf("%define short-name"), definition.Text.Length)));
            Assert.That(source.Substring(definition.NameSpan.Start, definition.NameSpan.Length), Is.EqualTo("short-name"));
            Assert.That(definition.Children, Is.EqualTo(new SyntaxNode[] { definition.Body }));
            Assert.That(invocation.Name, Is.EqualTo("normalize-name"));
            Assert.That(invocation.Text, Is.EqualTo("&normalize-name"));
            Assert.That(invocation.HasParentheses, Is.False);
            Assert.That(entry.Pipeline[0], Is.TypeOf<NamedInvocationSyntax>());
        });
    }

    [Test]
    public void DefinitionOnlyDocumentHasNoEntry()
    {
        var document = ExpressifSyntax.ParseDocument("%define hello = \";\";");
        Assert.Multiple(() =>
        {
            Assert.That(document.Definitions, Has.Count.EqualTo(1));
            Assert.That(document.EntryExpression, Is.Null);
            Assert.That(document.Definitions[0].Body.Text, Is.EqualTo("\";\""));
        });
    }

    [Test]
    public void InvocationWithArgumentsIsAnExpression()
    {
        var expression = (OpenExpressionSyntax)ExpressifSyntax.Parse("map(&short-name(5))");
        var function = (FunctionCallSyntax)expression.Pipeline[0];
        var argument = (PositionalArgumentSyntax)function.Arguments[0];
        var nested = (OpenExpressionSyntax)argument.Value;
        var invocation = (NamedInvocationSyntax)nested.Pipeline[0];

        Assert.Multiple(() =>
        {
            Assert.That(invocation.Kind, Is.EqualTo(SyntaxKind.NamedInvocation));
            Assert.That(invocation.Name, Is.EqualTo("short-name"));
            Assert.That(invocation.HasParentheses, Is.True);
            Assert.That(invocation.Arguments, Has.Count.EqualTo(1));
            Assert.That(invocation.Arguments[0].Text, Is.EqualTo("5"));
            Assert.That(invocation.Children, Is.EqualTo(invocation.Arguments));
        });
    }

    [Test]
    public void DefinitionContractsAndTupleReferencesHaveDistinctNodes()
    {
        const string source = "%define (in -> :text, length -> :integer) :> short-name(length -> :integer! = 3) -> :text! = $in | &normalize-name | first-chars($length) | last-chars(@length);";
        var definition = ExpressifSyntax.ParseDocument(source).Definitions.Single();
        var parameter = definition.Parameters.Single();
        var body = (OpenExpressionSyntax)definition.Body;
        var tupleReference = (NamedTupleReferenceSyntax)body.Source!;

        Assert.Multiple(() =>
        {
            Assert.That(definition.Receiver!.Components.Select(x => x.Name), Is.EqualTo(new[] { "in", "length" }));
            Assert.That(definition.Receiver.Components[0].Contract.Type.Name, Is.EqualTo("text"));
            Assert.That(definition.Receiver.Contract, Is.Null);
            Assert.That(definition.HasParameterList, Is.True);
            Assert.That(parameter.Name, Is.EqualTo("length"));
            Assert.That(parameter.Contract!.Type.Name, Is.EqualTo("integer"));
            Assert.That(parameter.Contract.IsStrict, Is.True);
            Assert.That(parameter.DefaultValue!.Text, Is.EqualTo("3"));
            Assert.That(definition.Result!.IsStrict, Is.True);
            Assert.That(definition.Result.Type.Name, Is.EqualTo("text"));
            Assert.That(tupleReference.Name, Is.EqualTo("in"));
            Assert.That(tupleReference.Text, Is.EqualTo("$in"));
            Assert.That(definition.Children, Is.EqualTo(new SyntaxNode[] { definition.Receiver, parameter, definition.Result, body }));
        });
    }

    [TestCase("%define short-name(length) = first-chars(@length);")]
    [TestCase("%define short-name(length = 3) = first-chars(@length);")]
    [TestCase("%define short-name(length -> :integer = 3) = first-chars(@length);")]
    [TestCase("%define :text! :> short-name(length -> :integer! = 3) -> :text! = first-chars(@length);")]
    public void DefinitionHeadersParse(string source)
    {
        var definition = ExpressifSyntax.ParseDocument(source).Definitions.Single();
        Assert.That(definition.Text, Is.EqualTo(source));
    }

    [TestCase("%define missing = trim")]
    [TestCase("%define = trim;")]
    [TestCase("%define missing = ;")]
    [TestCase("map(%define nested = trim;)")]
    [TestCase("%define short-name(length -> ) = upper;")]
    [TestCase("%define short-name(length = ) = upper;")]
    [TestCase("%define short-name = upper; &short-name(")]
    public void MalformedDefinitionsReportSyntaxErrors(string source)
    {
        var exception = Assert.Throws<ExpressifSyntaxException>(() => ExpressifSyntax.ParseDocument(source));
        Assert.That(exception!.Errors, Is.Not.Empty);
    }

    [TestCase("")]
    [TestCase(" \n ")]
    [TestCase("// comment only")]
    public void EmptyDocumentHasNoEntry(string source)
    {
        var document = ExpressifSyntax.ParseDocument(source);
        Assert.Multiple(() =>
        {
            Assert.That(document.Text, Is.EqualTo(source));
            Assert.That(document.Definitions, Is.Empty);
            Assert.That(document.EntryExpression, Is.Null);
            Assert.Throws<ExpressifSyntaxException>(() => ExpressifSyntax.Parse(source));
        });
    }

    [Test]
    public void InvocationParenthesesCanFollowComments()
    {
        var expression = (OpenExpressionSyntax)ExpressifSyntax.Parse("&short-name /* keep */ (5)");
        var invocation = (NamedInvocationSyntax)expression.Pipeline.Single();

        Assert.That(invocation.HasParentheses, Is.True);
        Assert.That(invocation.Arguments, Has.Count.EqualTo(1));
    }

    [Test]
    public void SingleExpressionEntryPointRejectsDefinitions()
    {
        var exception = Assert.Throws<ExpressifSyntaxException>(() => ExpressifSyntax.Parse("%define trim-name = trim; &trim-name"));
        Assert.That(exception!.Errors.Single().NodeType, Is.EqualTo("named_definition"));
    }
}
