// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.SourceGenerators.CodeGeneration;
using ReactiveUI.SourceGenerators.Models;
using CultureInfo = System.Globalization.CultureInfo;
using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks the generated code against varied member types and containing declarations.</summary>
public partial class ReactiveGeneratorTests
{
    /// <summary>How many sources one property runs; each one builds a whole compilation.</summary>
    private const int FuzzIterations = 150;

    /// <summary>The deepest nesting of containing types.</summary>
    private const int MaxContainers = 4;

    /// <summary>The most members one generated class declares.</summary>
    private const int MaxMembers = 4;

    /// <summary>The longest generated name body.</summary>
    private const int MaxBodyLength = 4;

    /// <summary>The containing declarations a target can be nested in.</summary>
    private static readonly string[] Containers =
        ["public partial class {0}", "public partial struct {0}", "public partial record {0}", "public partial record struct {0}", "public partial class {0}<T>", "internal partial struct {0}<T, U>"];

    /// <summary>The prefixes a field name carries.</summary>
    private static readonly string[] Prefixes = ["_", "__", "m_", "a"];

    /// <summary>The characters a field name body is made of.</summary>
    private static readonly char[] BodyCharacters = ['a', 'z', 'Q', 'é', 'ǆ'];

    /// <summary>The types a field or partial property can have.</summary>
    private static readonly string[] MemberTypes =
    [
        "int", "int?", "string", "string?", "object", "System.DateTime?", "System.Collections.Generic.List<int>", "int[]",
        "System.Collections.Generic.Dictionary<string, int[]>", "(int Id, string Name)",
    ];

    /// <summary>The attribute arguments that compile for a field in any class.</summary>
    private static readonly string[] FieldArguments =
    [
        string.Empty, "(SetModifier = AccessModifier.Protected)", "(SetModifier = AccessModifier.Internal)", "(SetModifier = AccessModifier.Private)",
        "(SetModifier = AccessModifier.InternalProtected)", "(SetModifier = AccessModifier.PrivateProtected)", "(Inheritance = InheritanceModifier.Virtual)",
        "(Inheritance = InheritanceModifier.New)", "(SetModifier = AccessModifier.Init)", "(SetModifier = AccessModifier.Init, UseRequired = true)",
        "(UseRequired = true)", "(Inheritance = InheritanceModifier.Virtual, SetModifier = AccessModifier.Protected)",
    ];

    /// <summary>The ways one target class can be declared.</summary>
    private static readonly string[] TargetHeaders = ["public partial class Target : ReactiveObject", "[IReactiveObject] public partial class Target"];

    /// <summary>Generates a field's name body, type and attribute arguments.</summary>
    private static readonly Gen<(string Prefix, char[] Body, string Type, string Arguments)> Fields =
        Gen.Select(Gen.OneOf(Prefixes), Gen.OneOf(BodyCharacters).Array[1, MaxBodyLength], Gen.OneOf(MemberTypes), Gen.OneOf(FieldArguments));

    /// <summary>One self-contained target class per way a type can be placed, none of which can clash in one compilation.</summary>
    private static readonly string[] Placements =
    [
        "namespace A.B { public partial class C : ReactiveObject { [Reactive] private int _p0; } }",
        "namespace A.D { public partial class C<T> : ReactiveObject { [Reactive] private int _p1; } }",
        "namespace A.D { public partial class C<T, U> : ReactiveObject { [Reactive] private int _p2; } }",
        "namespace A.D { public partial class C : ReactiveObject { [Reactive] private int _p3; } }",
        "namespace A.D { public partial class Outer { public partial class C : ReactiveObject { [Reactive] private int _p4; } } }",
        "namespace A.D { public partial class Outer<T> { public partial class C : ReactiveObject { [Reactive] private int _p5; } } }",
        "namespace A.D { public partial class Outer { public partial class C<T> : ReactiveObject { [Reactive] private int _p6; } } }",
        "namespace A.D { public partial struct Mid { public partial class C : ReactiveObject { [Reactive] private int _p7; } } }",
        "namespace A { public partial class E : ReactiveObject { [Reactive] private int _p8; } }",
    ];

    /// <summary>Generates a nesting of containing types and a target class holding members.</summary>
    private static readonly Gen<(string[] Containers, int Header, (string Prefix, char[] Body, string Type, string Arguments)[] Fields, bool Collection, bool DerivedList, bool Namespace)> Classes =
        Gen.Select(
            Gen.OneOf(Containers).Array[0, MaxContainers],
            Gen.Int[0, TargetHeaders.Length - 1],
            Fields.Array[1, MaxMembers],
            Gen.Bool,
            Gen.Bool,
            Gen.Bool);

    /// <summary>Whatever the nesting and the members, the generators do not throw, their files are named uniquely, and the output compiles.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_RandomClasses_GenerateCompilingOutput() =>
        Classes.SampleAsync(
            static async model =>
            {
                var source = Source(model.Containers, model.Header, model.Fields, model.Collection, model.DerivedList, model.Namespace);
                var run = Run(source);

                foreach (var result in run.Results)
                {
                    var hints = result.GeneratedSources.Select(static s => s.HintName).ToArray();
                    await Assert.That(result.Exception).IsNull();
                    await Assert.That(hints.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(hints.Length);
                }

                await Assert.That(run.Errors).IsEmpty().Because(source);
                const int ReactiveFiles = 2;
                await Assert.That(run.Results.Sum(static result => result.GeneratedSources.Length))
                    .IsEqualTo(ReactiveFiles + model.Header + (model.Collection ? 1 : 0) + (model.DerivedList ? 1 : 0))
                    .Because(source);
            },
            iter: FuzzIterations);

    /// <summary>Target classes placed in different namespaces, nested, or generic each get a file of their own.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_EveryTargetType_GetsAFileOfItsOwn() =>
        Gen.Select(Gen.Int[0, Placements.Length - 1], Gen.Bool.Array[Placements.Length]).SampleAsync(
            static async (required, chosen) =>
            {
                var included = Placements.Where((_, index) => index == required || chosen[index]).ToArray();
                var run = Run($"#nullable enable\nusing ReactiveUI;\nusing ReactiveUI.SourceGenerators;\n{string.Join("\n", included)}");
                var hints = run.Results.SelectMany(static r => r.GeneratedSources).Select(static s => s.HintName).ToArray();

                await Assert.That(run.Results.Select(static r => r.Exception).Where(static e => e is not null).ToArray()).IsEmpty();
                await Assert.That(hints.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(hints.Length);
                await Assert.That(hints.Length).IsEqualTo(included.Length);
                await Assert.That(run.Errors).IsEmpty();
            },
            iter: FuzzIterations);

    /// <summary>The containing declarations and the namespace open a count of blocks, and closing that many leaves balanced braces at level zero.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_OpenAndCloseBlocks_LeaveBalancedBraces() =>
        Gen.Select(Gen.Int[0, MaxContainers], Gen.Bool, Gen.OneOf("class", "struct", "record")).SampleAsync(static async (depth, hasNamespace, kind) =>
        {
            TargetInfo? parent = null;
            for (var level = 0; level < depth; level++)
            {
                parent = new($"hint{level}", $"T{level}", "N", $"N.T{level}", "public", kind, parent);
            }

            var writer = new SourceWriter();
            var count = writer.OpenNamespace(hasNamespace ? "N" : string.Empty);
            count += writer.OpenContainingTypes(parent);
            _ = writer.Line("int Member;");
            _ = writer.CloseBlocks(count);
            var text = writer.ToString();

            await Assert.That(count).IsEqualTo(depth + (hasNamespace ? 1 : 0));
            await Assert.That(writer.Level).IsEqualTo(0);
            await Assert.That(text.Count(static c => c == '{')).IsEqualTo(count);
            await Assert.That(text.Count(static c => c == '}')).IsEqualTo(count);
            await Assert.That(CSharpSyntaxTree.ParseText(text).GetDiagnostics().Any(static d => d.Severity == DiagnosticSeverity.Error)).IsFalse();
        });

    /// <summary>Runs every generator over source, in one driver.</summary>
    /// <param name="source">The consumer's source.</param>
    /// <returns>The per-generator results and the errors the output compilation has.</returns>
    private static (IReadOnlyList<GeneratorRunResult> Results, string[] Errors) Run(string source)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var compilation = CSharpCompilation.Create(
            "TestProject",
            [CSharpSyntaxTree.ParseText(source, parseOptions)],
            TestCompilationReferences.CreateDefault(),
            new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var driver = CSharpGeneratorDriver.Create(new ReactiveGenerator(), new ReactiveCollectionGenerator(), new BindableDerivedListGenerator(), new ReactiveObjectGenerator())
            .WithUpdatedParseOptions(parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        var errors = output.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Select(static d => d.ToString()).ToArray();
        return (driver.GetRunResult().Results, errors);
    }

    /// <summary>Writes a target class holding the generated members, inside the generated containing types.</summary>
    /// <param name="containers">The containing declarations, outermost first.</param>
    /// <param name="header">The index of the target's declaration.</param>
    /// <param name="fields">The fields to declare.</param>
    /// <param name="collection">Whether to add a reactive collection field.</param>
    /// <param name="derivedList">Whether to add a bindable derived list field.</param>
    /// <param name="useNamespace">Whether to wrap the whole in a namespace.</param>
    /// <returns>The source.</returns>
    private static string Source(
        string[] containers,
        int header,
        (string Prefix, char[] Body, string Type, string Arguments)[] fields,
        bool collection,
        bool derivedList,
        bool useNamespace)
    {
        var source = new StringBuilder("#nullable enable\nusing System.Collections.ObjectModel;\nusing DynamicData;\nusing ReactiveUI;\nusing ReactiveUI.SourceGenerators;\n");
        _ = source.Append(useNamespace ? "namespace Fuzz.Inner\n{\n" : string.Empty);
        for (var level = 0; level < containers.Length; level++)
        {
            _ = source.Append(CultureInfo.InvariantCulture, $"{string.Format(CultureInfo.InvariantCulture, containers[level], $"Outer{level}")}\n{{\n");
        }

        _ = source.Append($"{TargetHeaders[header]}\n{{\n");
        _ = source.Append("public IReactiveObject AsReactiveObject() => this;\n");
        for (var index = 0; index < fields.Length; index++)
        {
            var (prefix, body, type, arguments) = fields[index];
            var arguments2 = header == 1 && arguments.Contains("Inheritance", StringComparison.Ordinal) ? string.Empty : arguments;
            _ = source.Append(CultureInfo.InvariantCulture, $"[Reactive{arguments2}] private {type} {prefix}{new string(body)}{index};\n");
        }

        _ = source.Append($"[Reactive] public partial {fields[0].Type} PartialValue {{ get; set; }}\n");

        if (collection)
        {
            _ = source.Append("[ReactiveCollection] private ObservableCollection<int>? _items;\n");
        }

        if (derivedList)
        {
            _ = source.Append("[BindableDerivedList] private ReadOnlyObservableCollection<int>? _derived;\n");
        }

        _ = source.Append("}\n");
        for (var level = 0; level < containers.Length; level++)
        {
            _ = source.Append("}\n");
        }

        return source.Append(useNamespace ? "}\n" : string.Empty).ToString();
    }
}
