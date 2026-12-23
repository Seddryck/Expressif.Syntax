using System.Text.Json;

namespace Expressif.Syntax.Tests;

public class ExpressifCompatibilityTests
{
    [Test]
    public void ParseExpressifV3Expressions()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(TestContext.CurrentContext.TestDirectory, "expressif-v3-expressions.json")));
        var revision = fixture.RootElement.GetProperty("revision").GetString();
        var cases = fixture.RootElement.GetProperty("cases");
        var failures = new List<string>();

        foreach (var item in cases.EnumerateArray())
        {
            var id = item.GetProperty("id").GetString();
            var source = item.GetProperty("source").GetString()!;
            try
            {
                var document = ExpressifSyntax.ParseDocument(source);
                if (document.Text != source || document.EntryExpression is null)
                    failures.Add($"{id}: source or entry expression was lost");
            }
            catch (Exception exception)
            {
                failures.Add($"{id}: {source}\n{exception.Message}");
            }
        }

        Assert.That(cases.GetArrayLength(), Is.GreaterThan(0));
        Assert.That(failures, Is.Empty, $"Expressif revision {revision} ({cases.GetArrayLength()} expressions)");
        TestContext.Out.WriteLine($"Parsed {cases.GetArrayLength()} expressions from Expressif revision {revision}.");
    }
}
