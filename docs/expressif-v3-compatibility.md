# Expressif 3.0 grammar compatibility

The managed syntax suite includes expressions extracted from Expressif revision
[`b34affbf4bfb9e8313a424804fd0a58f6a2492c0`](https://github.com/Seddryck/Expressif/tree/b34affbf4bfb9e8313a424804fd0a58f6a2492c0).

The fixture contains 907 expressions, including explicit expression arguments from the runtime conformance
suite, inputs from `ExpressionParserTest.cs`, and offset-bearing temporal test cases. Conformance tests pass both
runtime data and source code in the YAML `parameters` list, so the exporter
selects cases whose corresponding C# method has a first case parameter named
`string expression`. The 15 invalid/error-labeled cases in this selection
exercise semantic failures (such as field collisions, unsupported selections
and invalid comparison inputs), and must still parse successfully. Malformed
syntax is tested separately in the Tree-sitter recovery corpus and the managed
syntax suite.

Regenerate the fixture from a local Expressif clone with Python and PyYAML:

```sh
python scripts/export-expressif-compatibility.py ../Expressif b34affbf4bfb9e8313a424804fd0a58f6a2492c0
dotnet test bindings/csharp/Expressif.Syntax.Tests/Expressif.Syntax.Tests.csproj -f net10.0 --filter FullyQualifiedName~ExpressifCompatibilityTests
```

The test runs with both the project reference and the packaged NuGet test
configuration. It checks full-source parsing and construction of the managed
syntax tree without evaluating the expressions. Expression-valued parameters
under other method signatures and runtime-generated expressions require
additional consumer integration validation.

## Promoting Syntax 1.0

Publish and validate the beta from `feat/v1.0` using the existing release
workflow before promoting the release line to `main` with a merge commit.
The first merge that introduces the tagged 1.0 beta lineage to `main` selects
stable version `1.0.0`; subsequent releases continue using GitVersion. This
avoids a second major increment from the beta history. Pull request validation
packages use a unique unpublished prerelease version and retain the same
native-package consumption checks.

The 1.0 beta validation and publication matrix temporarily includes Windows and Linux x64 and ARM64. The stable release on main retains the full macOS build and test matrix.
