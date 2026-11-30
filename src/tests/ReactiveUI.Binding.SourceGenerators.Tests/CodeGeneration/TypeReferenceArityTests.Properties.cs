// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Checks generic arity detection against lists of nested type arguments.</summary>
public partial class TypeReferenceArityTests
{
    /// <summary>The most arguments in the outer list.</summary>
    private const int MaxArgumentCount = 12;

    /// <summary>The most wrappers per type argument.</summary>
    private const int MaxWrapperCount = 4;

    /// <summary>The largest metadata arity sampled.</summary>
    private const int MaxMetadataArity = 99;

    /// <summary>A type argument with generic, tuple, array, nullable, or pointer syntax.</summary>
    private static readonly Gen<string> TypeArguments =
        Gen.Select(Gen.OneOf("int", "bool?", "int*"), Gen.OneOf("List<", "Tuple<", "(", "[").Array[0, MaxWrapperCount])
            .Select(static sample => sample.Item2.Aggregate(sample.Item1, static (type, wrapper) => wrapper switch
            {
                "List<" => $"List<{type}>",
                "Tuple<" => $"Tuple<{type}, int>",
                "(" => $"({type}, int)",
                _ => $"{type}[,]",
            }));

    /// <summary>Checks that commas inside arguments do not contribute to the outer arity.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Read_NestedArguments_CountsOnlyOuterArguments() =>
        TypeArguments.Array[1, MaxArgumentCount].SampleAsync(static async arguments =>
        {
            const string TypeName = "Container";
            var prefix = $"{TypeName}<{string.Join(", ", arguments)}";

            await Assert.That(TypeReferenceArity.Read($"{prefix}>", TypeName.Length)).IsEqualTo(arguments.Length);
            await Assert.That(TypeReferenceArity.Read(prefix, TypeName.Length)).IsEqualTo(0);
            await Assert.That(TypeReferenceArity.Read(TypeName, TypeName.Length)).IsEqualTo(0);
        });

    /// <summary>Checks that reading the backtick suffix recovers the arity written into a metadata name.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task FromMetadata_AritySuffix_RoundTrips() =>
        Gen.Int[1, MaxMetadataArity].SampleAsync(static async arity =>
        {
            const string TypeName = "Container";
            await Assert.That(TypeReferenceArity.FromMetadata($"{TypeName}`{arity}", TypeName.Length)).IsEqualTo(arity);
            await Assert.That(TypeReferenceArity.FromMetadata(TypeName, -1)).IsEqualTo(0);
        });
}
