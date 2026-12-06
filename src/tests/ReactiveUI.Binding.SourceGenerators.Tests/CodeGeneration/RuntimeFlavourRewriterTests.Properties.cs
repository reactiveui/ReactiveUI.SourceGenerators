// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Checks selective namespace changes against a model of the types in each flavour.</summary>
public partial class RuntimeFlavourRewriterTests
{
    /// <summary>The most references in the generated fragment.</summary>
    private const int MaxReferences = 30;

    /// <summary>Parts of the generated source that may or may not name a type in a shifted assembly.</summary>
    private static readonly Gen<(string Prefix, string TypePath, string Suffix, string MetadataName)> References =
        Gen.OneOf(
            ("global::ReactiveUI.Binding.", "Observers.Property", string.Empty, "Observers"),
            ("global::ReactiveUI.Binding.", "ObserversExtra.Property", string.Empty, "ObserversExtra"),
            ("global::ReactiveUI.Primitives.", "Advanced.Signal", "<List<(int, int)>>", "Advanced.Signal`1"),
            ("global::ReactiveUI.Primitives.", "Advanced.Signal", "<int[,], int>", "Advanced.Signal`2"),
            ("global::ReactiveUI.Primitives.", "Advanced.Map", ".Create()", "Advanced.Map"),
            ("global::ReactiveUI.Primitives.", "Advanced.Shared", "<int>", "Advanced.Shared`1"),
            ("global::User.", "Advanced.Signal", "<int, int>", string.Empty),
            ("ReactiveUI.Binding.", "Observers.Property", string.Empty, string.Empty));

    /// <summary>Checks that only references known to a shifted assembly change.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Retarget_RandomReferences_ChangesOnlyMatchingNamesAndArities() =>
        Gen.Select(References, Gen.Bool).Array[1, MaxReferences].SampleAsync(static async samples =>
        {
            var binding = samples.Where(static sample => sample.Item2 && sample.Item1.Prefix == "global::ReactiveUI.Binding.")
                .Select(static sample => sample.Item1.MetadataName).ToArray();
            var primitives = samples.Where(static sample => sample.Item2 && sample.Item1.Prefix == "global::ReactiveUI.Primitives.")
                .Select(static sample => sample.Item1.MetadataName).ToArray();
            var source = string.Join(";\n", samples.Select(static sample => sample.Item1.Prefix + sample.Item1.TypePath + sample.Item1.Suffix));
            var expected = string.Join(";\n", samples.Select(sample =>
            {
                var (prefix, path, suffix, metadataName) = sample.Item1;
                var shifts = prefix switch
                {
                    "global::ReactiveUI.Binding." => binding.Contains(metadataName),
                    "global::ReactiveUI.Primitives." => primitives.Contains(metadataName),
                    _ => false,
                };

                return prefix + (shifts ? "Reactive." : string.Empty) + path + suffix;
            }));
            var options = ModelFactory.CreateLanguageFeatures(new LanguageFeaturesOptions
            {
                UsesReactiveRuntime = true,
                RuntimeNamespaceMembers = new(binding),
                PrimitivesNamespaceMembers = new(primitives),
            });

            await Assert.That(RuntimeFlavourRewriter.Retarget(source, options)).IsEqualTo(expected);
            await Assert.That(ReferenceEquals(RuntimeFlavourRewriter.Retarget(source, options with { UsesReactiveRuntime = false }), source)).IsTrue();
        });
}
