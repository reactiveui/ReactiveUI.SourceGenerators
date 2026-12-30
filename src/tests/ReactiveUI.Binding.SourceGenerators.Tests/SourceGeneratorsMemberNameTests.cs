// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using ReactiveUI.SourceGenerators.CodeGeneration;
using CultureInfo = System.Globalization.CultureInfo;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Property-based tests for the member and file names the binding generators write.</summary>
public class SourceGeneratorsMemberNameTests
{
    /// <summary>The longest generated name body.</summary>
    private const int MaxBodyLength = 5;

    /// <summary>The most properties one generated type declares.</summary>
    private const int MaxProperties = 3;

    /// <summary>The member-style prefix the naming rule strips.</summary>
    private const string MemberPrefix = "m_";

    /// <summary>The suffix an asynchronous method name loses.</summary>
    private const string AsyncSuffix = "Async";

    /// <summary>The suffix every command property carries.</summary>
    private const string CommandSuffix = "Command";

    /// <summary>The suffix of the file written for a type's observable-as-property members.</summary>
    private const string HintSuffix = ".ObservableAsProperties.g.cs";

    /// <summary>The prefixes a member name can carry.</summary>
    private static readonly string[] Prefixes = [string.Empty, "_", "__", MemberPrefix, "m_m_", "_m_"];

    /// <summary>The ends a method name can have.</summary>
    private static readonly string[] Endings = [string.Empty, AsyncSuffix, "async", "xAsync", "AsyncAsync"];

    /// <summary>The characters a generated name body is made of: letters of several scripts, digits and underscores, including titlecase letters.</summary>
    private static readonly char[] BodyCharacters = ['a', 'Z', 'x', '1', '9', '_', 'é', 'ǆ', 'ǅ', 'ß'];

    /// <summary>One self-contained declaration per way a type can be placed, none of which can clash in one compilation.</summary>
    private static readonly string[] Placements =
    [
        $"namespace A.B {{ {Declare("C", "P0")} }}",
        $"namespace A.D {{ {Declare("C<T>", "P1")} }}",
        $"namespace A.D {{ {Declare("C<T, U>", "P2")} }}",
        $"namespace A.D {{ {Declare("C", "P3")} }}",
        $"namespace A.D {{ public partial class Outer {{ {Declare("C", "P4")} }} }}",
        $"namespace A.D {{ public partial class Outer<T> {{ {Declare("C", "P5")} }} }}",
        $"namespace A.D {{ public partial class Outer {{ {Declare("C<T>", "P6")} }} }}",
        $"namespace A.D {{ public partial class Outer {{ public partial class Mid {{ {Declare("C", "P7")} }} }} }}",
        $"namespace A {{ {Declare("E", "P8")} }}",
    ];

    /// <summary>Generates a name that is a valid identifier but not a keyword, however little is left once the prefix is removed.</summary>
    private static readonly Gen<string> Names =
        Gen.Select(Gen.OneOf(Prefixes), Gen.OneOf(BodyCharacters).Array[0, MaxBodyLength], Gen.OneOf(Endings))
            .Select(static (prefix, body, ending) => $"{prefix}{new string(body)}{ending}")
            .Where(static name => SyntaxFacts.IsValidIdentifier(name) && SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None);

    /// <summary>The property name for a field never throws, is the stripping model's name, and is a valid identifier.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_PropertyName_MatchesTheModelAndIsAnIdentifier() =>
        Names.SampleAsync(static async name =>
        {
            var actual = string.Empty;

            await Assert.That(() => actual = GeneratedMemberNames.Property(name)).ThrowsNothing();
            await Assert.That(actual).IsEqualTo(ModelPropertyName(name));
            await Assert.That(SyntaxFacts.IsValidIdentifier(actual)).IsTrue();
            await Assert.That(GeneratedMemberNames.MatchesProperty(name, actual)).IsTrue();
            await Assert.That(GeneratedMemberNames.MatchesProperty(name, actual.AsSpan(1))).IsFalse();
            await Assert.That(GeneratedMemberNames.MatchesProperty(name, name)).IsEqualTo(actual == name);
            var upper = name.ToUpperInvariant();
            await Assert.That(GeneratedMemberNames.MatchesProperty(name, upper)).IsEqualTo(actual == upper);
        });

    /// <summary>The command name for a method never throws, is the stripping model's name, and is a valid identifier.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_CommandName_MatchesTheModelAndIsAnIdentifier() =>
        Gen.Select(Names, Gen.Bool).SampleAsync(static async (name, isAsync) =>
        {
            var actual = string.Empty;

            await Assert.That(() => actual = GeneratedMemberNames.Command(name, isAsync)).ThrowsNothing();
            await Assert.That(actual).IsEqualTo(ModelCommandName(name, isAsync));
            await Assert.That(SyntaxFacts.IsValidIdentifier(actual)).IsTrue();
        });

    /// <summary>Whatever the properties are called, the helper fields are written from them and the output compiles.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_ObservableAsProperty_HelperFieldsAreNamedFromTheProperty() =>
        Names.Array[1, MaxProperties].SampleAsync(static async names =>
        {
            var distinct = names.Select(static name => $"{char.ToLowerInvariant(name[0])}{name[1..]}").Distinct(StringComparer.Ordinal).Count();
            var properties = names.Select(static name => $"[ObservableAsProperty] public partial int {name} {{ get; }}");
            var source = $$"""
                using System.ComponentModel;
                using ReactiveUI.Binding;

                namespace Probe
                {
                    public partial class Host : INotifyPropertyChanged
                    {
                        public event PropertyChangedEventHandler? PropertyChanged;

                        {{string.Join("\n        ", properties)}}
                    }
                }
                """;

            var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
            var generated = string.Concat(result.GeneratedSources.Where(static pair => pair.Key.EndsWith(HintSuffix, StringComparison.Ordinal)).Select(static pair => pair.Value));

            await Assert.That(result.Driver.GetRunResult().Results[0].Exception).IsNull();
            if (distinct == names.Length)
            {
                await Assert.That(result.CompilationErrors.Select(static d => d.ToString()).ToArray()).IsEmpty();
                foreach (var name in names)
                {
                    await Assert.That(generated).Contains($"_{char.ToLowerInvariant(name[0])}{name[1..]}Helper;");
                }
            }
        });

    /// <summary>Types placed in different namespaces, nested, or generic with different arities each get a file of their own.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_ObservableAsProperty_EveryTypeGetsAFileOfItsOwn() =>
        Gen.Bool.Array[Placements.Length].SampleAsync(static async chosen =>
        {
            var included = Placements.Where((_, index) => chosen[index]).ToArray();
            var source = $"using System.ComponentModel;\nusing ReactiveUI.Binding;\n{string.Join("\n", included)}";

            var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
            var files = result.Driver.GetRunResult().Results[0].GeneratedSources.Select(static s => s.HintName).Where(static name => name.EndsWith(HintSuffix, StringComparison.Ordinal)).ToArray();

            await Assert.That(result.Driver.GetRunResult().Results[0].Exception).IsNull();
            await Assert.That(files.Length).IsEqualTo(included.Length);
            await Assert.That(files.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(files.Length);
            await Assert.That(result.CompilationErrors.Select(static d => d.ToString()).ToArray()).IsEmpty();
        });

    /// <summary>Declares a partial type with one observable-as-property member.</summary>
    /// <param name="type">The type's name, with its type parameters.</param>
    /// <param name="property">The property's name.</param>
    /// <returns>The declaration.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Declare(string type, string property) =>
        $"public partial class {type} : INotifyPropertyChanged {{ public event PropertyChangedEventHandler? PropertyChanged; [ObservableAsProperty] public partial int {property} {{ get; }} }}";

    /// <summary>Names the property a field produces, as the naming rule is written.</summary>
    /// <param name="fieldName">The field's name.</param>
    /// <returns>The property name, or the field's name when nothing that can start an identifier is left.</returns>
    private static string ModelPropertyName(string fieldName)
    {
        var rest = fieldName.StartsWith(MemberPrefix, StringComparison.Ordinal) ? fieldName[MemberPrefix.Length..] : fieldName.TrimStart('_');
        return rest.Length == 0 || !SyntaxFacts.IsIdentifierStartCharacter(rest[0])
            ? fieldName
            : $"{char.ToUpper(rest[0], CultureInfo.InvariantCulture)}{rest[1..]}";
    }

    /// <summary>Names a command property as the naming rule is written.</summary>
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
