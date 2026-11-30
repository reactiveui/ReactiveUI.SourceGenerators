// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Tests.TestModels;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.Bindings;

/// <summary>Checks exact boxed dispatch across nullable, value and reference types.</summary>
public partial class BindingTypeConverterDispatchTests
{
    /// <summary>The dispatcher's source type, allowed non-null input type and null policy.</summary>
    private static readonly (Type From, Type Boxed, bool AllowsNull)[] DispatchSources =
    [
        (typeof(string), typeof(string), true),
        (typeof(int), typeof(int), false),
        (typeof(int?), typeof(int), true),
        (typeof(object), typeof(object), true),
    ];

    /// <summary>Only the exact target and compatible boxed source reach the converter's object entry point.</summary>
    /// <returns>The sample task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task TryConvert_MatchesExactBoxedDispatchModel() =>
        Gen.Select(Gen.OneOf(DispatchSources), Gen.Int, Gen.Bool).SampleAsync(static async (source, number, rightTarget) =>
        {
            var converter = new StubBindingTypeConverter(source.From, typeof(int), static (_, hint) => new(true, hint));
            var target = rightTarget ? typeof(int) : typeof(int?);
            foreach (var input in new object?[] { null, number, number.ToString(), new() })
            {
                var expected = rightTarget && (input is null ? source.AllowsNull : input.GetType() == source.Boxed);
                var success = BindingTypeConverterDispatch.TryConvert(converter, input, target, number, out var result);
                await Assert.That((success, result)).IsEqualTo((expected, expected ? (object)number : null));
            }
        });
}
