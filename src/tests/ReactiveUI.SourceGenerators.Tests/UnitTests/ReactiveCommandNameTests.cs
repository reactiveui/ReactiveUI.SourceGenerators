// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using CultureInfo = System.Globalization.CultureInfo;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Property-based tests for the names <c>[ReactiveCommand]</c> gives the members it generates.</summary>
public sealed class ReactiveCommandNameTests
{
    /// <summary>The longest generated name body.</summary>
    private const int MaxBodyLength = 5;

    /// <summary>The suffix an asynchronous method name may carry, and a command property always does not.</summary>
    private const string AsyncSuffix = "Async";

    /// <summary>The member-style prefix the naming rule strips.</summary>
    private const string MemberPrefix = "m_";

    /// <summary>The suffix every generated command property carries.</summary>
    private const string CommandSuffix = "Command";

    /// <summary>The prefixes a method can carry in front of the part that names its command.</summary>
    private static readonly string[] Prefixes = [string.Empty, "_", "__", "m_", "m_m_"];

    /// <summary>The ends a method name can have.</summary>
    private static readonly string[] Endings = [string.Empty, AsyncSuffix, "async", "xAsync", "AsyncAsync"];

    /// <summary>The characters a generated name body is made of.</summary>
    private static readonly char[] BodyCharacters = ['a', 'Z', 'x', '1', '9', '_', 'é', 'ǆ'];

    /// <summary>Generates a method name that is a valid identifier but not a keyword, however little is left once the prefix and suffix are removed.</summary>
    private static readonly Gen<string> MethodNames =
        Gen.Select(Gen.OneOf(Prefixes), Gen.OneOf(BodyCharacters).Array[0, MaxBodyLength], Gen.OneOf(Endings))
            .Select(static (prefix, body, ending) => $"{prefix}{new string(body)}{ending}")
            .Where(static name => SyntaxFacts.IsValidIdentifier(name) && SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None);

    /// <summary>
    /// Whatever the method is called, sync or async, the generator does not crash, the output has no errors, and the command
    /// property and its backing field are named from the method name by the stripping rule.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Generator_NamesTheCommandMembersFromTheMethodName() =>
        Gen.Select(MethodNames, Gen.Bool).SampleAsync(static async (name, isAsync) =>
        {
            var method = isAsync ? $"private async Task {name}() => await Task.CompletedTask;" : $"private int {name}() => 1;";
            var source = $$"""
                using System.Threading.Tasks;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;

                namespace TestNs;

                public partial class TestVM : ReactiveObject
                {
                    [ReactiveCommand]
                    {{method}}
                }
                """;
            var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
            var compilation = CSharpCompilation.Create(
                "TestProject",
                [CSharpSyntaxTree.ParseText("global using ReactiveUI.SourceGenerators;", parseOptions, path: "GlobalUsings.g.cs"), CSharpSyntaxTree.ParseText(source, parseOptions)],
                TestCompilationReferences.CreateDefault(),
                new(OutputKind.DynamicallyLinkedLibrary));

            var result = CSharpGeneratorDriver.Create(new ReactiveCommandGenerator()).WithUpdatedParseOptions(parseOptions)
                .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _)
                .GetRunResult();
            var errors = output.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Select(static d => d.ToString()).ToArray();
            var generated = string.Concat(result.GeneratedTrees.Select(static tree => tree.ToString()));
            var property = ModelCommandName(name, isAsync);
            var field = $"_{char.ToLower(property[0], CultureInfo.InvariantCulture)}{property[1..]}";

            await Assert.That(result.Results[0].Exception).IsNull();
            await Assert.That(errors).IsEmpty();
            await Assert.That(generated).Contains($" {property} {{ get => {field} ??= ");
        });

    /// <summary>Names a command property as the rule is written: strip <c>m_</c> or leading underscores, an <c>Async</c> suffix on async methods, capitalize, add <c>Command</c>.</summary>
    /// <param name="methodName">The method's name.</param>
    /// <param name="isAsync">Whether the method is asynchronous.</param>
    /// <returns>The property name; the whole method name is the stem when nothing usable is left.</returns>
    private static string ModelCommandName(string methodName, bool isAsync)
    {
        var stem = methodName.StartsWith(MemberPrefix, StringComparison.Ordinal) ? methodName[MemberPrefix.Length..] : methodName.TrimStart('_');
        if (isAsync && stem.EndsWith(AsyncSuffix, StringComparison.Ordinal))
        {
            stem = stem[..^AsyncSuffix.Length];
        }

        if (stem.Length == 0 || !SyntaxFacts.IsIdentifierStartCharacter(stem[0]))
        {
            stem = methodName;
        }

        return $"{char.ToUpper(stem[0], CultureInfo.InvariantCulture)}{stem[1..]}{CommandSuffix}";
    }
}
