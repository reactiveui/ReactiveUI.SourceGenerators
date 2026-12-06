// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;
using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Generators;

/// <summary>Generates random view-model graphs and call sites, and checks what the binding generator writes for them compiles.</summary>
public partial class BindingGeneratorTests
{
    /// <summary>How many sources one property runs; each one builds a whole compilation.</summary>
    private const int FuzzIterations = 100;

    /// <summary>The longest property chain generated.</summary>
    private const int MaxDepth = 6;

    /// <summary>The number of call kinds a source can hold.</summary>
    private const int CallKinds = 10;

    /// <summary>The source spellings of property names: keywords, unicode names, and the names of the locals the generated code declares.</summary>
    private static readonly string[] PropertyNames =
    [
        "@class", "@event", "@string", "@int", "@this", "Ünï", "__value", "selector", "objectToMonitor", "callerFilePath", "callerLineNumber",
        "value", "x", "Item", "P", "_", "__parent", "Count", "ViewModel",
    ];

    /// <summary>The types a chain can end in, none of which needs a nullable annotation.</summary>
    private static readonly string[] LeafTypes =
    [
        "int", "int?", "string", "System.Collections.Generic.List<int>", "System.Collections.Generic.Dictionary<string, int[]>", "System.DateTime", "G<int>", "G<G<string>>",
    ];

    /// <summary>The language versions the same source is compiled at.</summary>
    private static readonly LanguageVersion[] LanguageVersions =
    [
        LanguageVersion.CSharp7_3, LanguageVersion.CSharp8, LanguageVersion.CSharp9, LanguageVersion.CSharp10, LanguageVersion.CSharp11,
        LanguageVersion.CSharp12, LanguageVersion.CSharp13, LanguageVersion.Latest, LanguageVersion.Preview,
    ];

    /// <summary>Generates a property chain: a name for each level, and the type the last one has.</summary>
    private static readonly Gen<(string[] Names, string Leaf)> Chains =
        Gen.Select(Gen.OneOf(PropertyNames).Array[1, MaxDepth], Gen.OneOf(LeafTypes));

    /// <summary>Any combination of call kinds.</summary>
    private static readonly Gen<bool[]> Calls = Gen.Select(Gen.Int[0, CallKinds - 1], Gen.Bool.Array[CallKinds])
        .Select(static sample => sample.Item2.Select((selected, index) => selected || index == sample.Item1).ToArray());

    /// <summary>Whatever the chain and the calls over it, the generator does not throw, its files are named uniquely, and the output compiles.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_RandomGraphs_GenerateCompilingOutput() =>
        Gen.Select(Chains, Calls).SampleAsync(
            static async (chain, calls) =>
            {
                var parseOptions = TestHelper.InterceptingParseOptionsFor(LanguageVersion.CSharp12);
                var run = Run(Source(chain.Names, chain.Leaf, calls), parseOptions);
                var results = run.Driver.GetRunResult().Results[0];
                var hints = results.GeneratedSources.Select(static s => s.HintName).ToArray();

                await Assert.That(results.Exception).IsNull();
                await Assert.That(hints).IsNotEmpty();
                await Assert.That(hints.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(hints.Length);
                await Assert.That(run.CompilationErrors.Select(static d => d.ToString()).ToArray()).IsEmpty();
            },
            iter: FuzzIterations);

    /// <summary>The same source compiles at every language version, with and without interception.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AnyLanguageVersion_GeneratesCompilingOutput() =>
        Gen.Select(Chains, Calls, Gen.OneOf(LanguageVersions), Gen.Bool).SampleAsync(
            static async (chain, calls, version, intercept) =>
            {
                var parseOptions = intercept ? TestHelper.InterceptingParseOptionsFor(version) : TestHelper.ParseOptionsFor(version);
                var run = Run(Source(chain.Names, chain.Leaf, calls), parseOptions);

                await Assert.That(run.Driver.GetRunResult().Results[0].Exception).IsNull();
                await Assert.That(run.CompilationErrors.Select(static d => d.ToString()).ToArray()).IsEmpty();
            },
            iter: FuzzIterations);

    /// <summary>Running the generator twice over the same input writes identical files.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_SameInput_GeneratesIdenticalOutput() =>
        Gen.Select(Chains, Calls).SampleAsync(
            static async (chain, calls) =>
            {
                var parseOptions = TestHelper.InterceptingParseOptionsFor(LanguageVersion.CSharp12);
                var source = Source(chain.Names, chain.Leaf, calls);
                var first = Run(source, parseOptions).GeneratedSources;
                var second = Run(source, parseOptions).GeneratedSources;

                await Assert.That(second.Keys.Order(StringComparer.Ordinal).ToArray()).IsEquivalentTo(first.Keys.Order(StringComparer.Ordinal).ToArray());
                foreach (var entry in first)
                {
                    await Assert.That(second[entry.Key]).IsEqualTo(entry.Value);
                }
            },
            iter: FuzzIterations);

    /// <summary>Runs the generator over source.</summary>
    /// <param name="source">The consumer's source.</param>
    /// <param name="parseOptions">The options the source is parsed and generated with.</param>
    /// <returns>The result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static GeneratorTestResult Run(string source, CSharpParseOptions parseOptions) =>
        TestHelper.RunGenerator(TestHelper.CreateCompilation(source, parseOptions, false, "TestAssembly", []), parseOptions, null, false);

    /// <summary>Writes a chain of view models and the calls made over it.</summary>
    /// <param name="names">The property of each level, as it is spelled in source.</param>
    /// <param name="leaf">The type the last property has.</param>
    /// <param name="calls">Which of the call kinds to write.</param>
    /// <returns>The source.</returns>
    private static string Source(string[] names, string leaf, bool[] calls)
    {
        var source = new StringBuilder("using System;\nusing System.ComponentModel;\nusing System.Threading.Tasks;\nusing ReactiveUI.Binding;\nnamespace Fuzz\n{\n");
        _ = source.Append("public class G<T> { }\n");
        _ = source.Append("public class Btn { public event EventHandler Click; }\n");
        for (var level = 0; level < names.Length; level++)
        {
            var type = level == names.Length - 1 ? leaf : $"V{level + 1}";

            // The deepest view model also holds a command and an interaction, read through the same random chain.
            var extra = level == names.Length - 1
                ? " public System.Windows.Input.ICommand Cmd { get; set; } public Interaction<string, bool> Ask { get; } = new Interaction<string, bool>();"
                : string.Empty;
            _ = source.Append($"public class V{level} : INotifyPropertyChanged {{ public event PropertyChangedEventHandler PropertyChanged; public {type} {names[level]} {{ get; set; }}{extra} }}\n");
        }

        _ = source.Append("public class View : IViewFor, INotifyPropertyChanged\n{\npublic event PropertyChangedEventHandler PropertyChanged;\n")
            .Append($"public object ViewModel {{ get; set; }}\npublic {leaf} Target {{ get; set; }}\npublic Btn Button {{ get; }} = new Btn();\n}}\n");
        var chain = $"x => x.{string.Join(".", names)}";
        var owner = names.Length == 1 ? "x => x" : $"x => x.{string.Join(".", names, 0, names.Length - 1)}";
        _ = source.Append($"public static class Calls\n{{\npublic static void Run(V0 vm, View view, IObservable<{leaf}> values, IObservable<object> signals)\n{{\n");
        if (calls[0])
        {
            _ = source.Append($"_ = vm.WhenAnyValue({chain});\n");
        }

        if (calls[1])
        {
            _ = source.Append($"_ = vm.WhenChanged({chain});\n");
        }

        if (calls[2])
        {
            _ = source.Append($"_ = vm.BindOneWay(view, {chain}, x => x.Target);\n");
        }

        if (calls[3])
        {
            _ = source.Append($"_ = vm.BindTwoWay(view, {chain}, x => x.Target);\n");
        }

        AppendViewFirstCalls(source, chain, owner, calls);
        return source.Append("}\n}\n}\n").ToString();
    }

    /// <summary>Writes the view-first calls and the calls over the deepest view model's command and interaction.</summary>
    /// <param name="source">The source being written.</param>
    /// <param name="chain">The selector over the whole chain.</param>
    /// <param name="owner">The selector prefix that reaches the deepest view model, such as <c>x =&gt; x.A</c>.</param>
    /// <param name="calls">Which of the call kinds to write.</param>
    private static void AppendViewFirstCalls(StringBuilder source, string chain, string owner, bool[] calls)
    {
        if (calls[4])
        {
            _ = source.Append($"_ = view.OneWayBind(vm, {chain}, v => v.Target);\n");
        }

        if (calls[5])
        {
            _ = source.Append($"_ = view.Bind(vm, {chain}, v => v.Target);\n");
        }

        if (calls[6])
        {
            _ = source.Append($"_ = values.BindTo(vm, {chain});\n");
        }

        if (calls[7])
        {
            _ = source.Append($"_ = view.BindCommand(vm, {owner}.Cmd, v => v.Button);\n");
        }

        if (calls[8])
        {
            _ = source.Append($"_ = signals.InvokeCommand(vm, {owner}.Cmd);\n");
        }

        if (calls[9])
        {
            _ = source.Append($"_ = view.BindInteraction(vm, {owner}.Ask, context => Task.CompletedTask);\n");
        }
    }
}
