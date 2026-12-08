// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Checks that observable nullability does not change when a call site uses generated <c>BindTo</c> dispatch.</summary>
public partial class BindToGeneratorTests
{
    /// <summary>The number of in-memory compilations to sample.</summary>
    private const int NullableSourceSamples = 20;

    /// <summary>Checks that one overload accepts both nullable and non-nullable occurrences of a source type.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task BindTo_MixedSourceNullability_CompilesWithoutWarnings() =>
        Gen.Select(Gen.OneOf("string", "object", "System.Uri", "string[]"), Gen.Bool).SampleAsync(
            static async (type, nullableFirst) =>
            {
                var source = $$"""
                               #nullable enable
                               using System;
                               using System.ComponentModel;
                               using ReactiveUI.Binding;

                               public sealed class Target : INotifyPropertyChanged
                               {
                                   public event PropertyChangedEventHandler? PropertyChanged;
                                   public object? Value { get; set; }
                                   public void Raise() => PropertyChanged?.Invoke(this, new(nameof(Value)));
                               }

                               public static class Example
                               {
                                   public static void Run(IObservable<{{type}}> required, IObservable<{{type}}?> optional, Target target)
                                   {
                                       _ = {{(nullableFirst ? "optional" : "required")}}.BindTo(target, static x => x.Value);
                                       _ = {{(nullableFirst ? "required" : "optional")}}.BindTo(target, static x => x.Value);
                                   }
                               }
                               """;

                var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp10);

                await result.CompilationSucceeds();
                await result.HasGeneratedSource(BindToDispatchgcsName);
                await Assert.That(result.CompilationWarnings.Select(static warning => warning.ToString()).ToArray()).IsEmpty();
            },
            iter: NullableSourceSamples);
}
