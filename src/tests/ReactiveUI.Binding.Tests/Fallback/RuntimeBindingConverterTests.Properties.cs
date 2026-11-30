// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Fallback;
using ReactiveUI.Binding.Tests.TestModels;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.Fallback;

/// <summary>Checks conversion through registered and explicit converters.</summary>
public partial class RuntimeBindingConverterTests
{
    /// <summary>The object converter can compare boxed values of different runtime types.</summary>
    /// <returns>The sample task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task TryConvert_DeclaredObjectUsesRegisteredEqualityConverter() =>
        Gen.Select(Gen.Int, Gen.Bool).SampleAsync(static async (number, equal) =>
        {
            object hint = equal ? number : number.ToString();
            var success = RuntimeBindingConverter.TryConvert<object, bool>(number, hint, null, out var result);
            await Assert.That((success, result)).IsEqualTo((true, equal));
        });

    /// <summary>A successful null from a boxed converter is a value for reference and nullable targets.</summary>
    /// <returns>The sample task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task TryConvert_ObjectConverterCanProduceNull() =>
        Gen.Int.SampleAsync(static async number =>
        {
            var toString = new StubBindingTypeConverter(typeof(object), typeof(string), static (_, _) => new(true, null));
            var toNullable = new StubBindingTypeConverter(typeof(int), typeof(int?), static (_, _) => new(true, null));
            var toValue = new StubBindingTypeConverter(typeof(int), typeof(int), static (_, _) => new(true, null));
            var reference = RuntimeBindingConverter.TryConvert<object, string?>(number, null, toString, out var text);
            var nullable = RuntimeBindingConverter.TryConvert<int, int?>(number, null, toNullable, out var optional);
            var value = RuntimeBindingConverter.TryConvert<int, int>(number, null, toValue, out _);

            await Assert.That((reference, text)).IsEqualTo((true, (string?)null));
            await Assert.That((nullable, optional)).IsEqualTo((true, (int?)null));
            await Assert.That(value).IsFalse();
        });

    /// <summary>An explicit converter can match a boxed value, but still has to name the requested target.</summary>
    /// <returns>The sample task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task TryConvert_ObjectOverrideCanMatchTheBoxedType() =>
        Gen.Int.SampleAsync(static async number =>
        {
            var converter = new StubBindingTypeConverter(typeof(int), typeof(string), static (_, hint) => new(true, hint));
            var formatted = number.ToString();
            var matched = RuntimeBindingConverter.TryConvert<object, string>(number, formatted, converter, out var text);
            var mismatched = RuntimeBindingConverter.TryConvert<int, bool>(number, formatted, converter, out _);

            await Assert.That((matched, text)).IsEqualTo((true, formatted));
            await Assert.That(mismatched).IsFalse();
        });

    /// <summary>A fallback converter can accept or refuse a pair the typed registry does not cover.</summary>
    /// <returns>The sample task.</returns>
    [Test]
    public async Task TryConvert_UsesRegisteredFallbackForUnmatchedPairs()
    {
        var previous = BindingConverters.Current;
        var service = new ConverterService();
        service.FallbackConverters.Register(new StubFallbackConverter(static (_, _, _, hint) => new(hint is string, hint)));
        BindingConverters.SetService(service);
        try
        {
            await Gen.Int.SampleAsync(static async number =>
            {
                var expected = number.ToString();
                var matched = RuntimeBindingConverter.TryConvert<int, string>(number, expected, null, out var text);
                var refused = RuntimeBindingConverter.TryConvert<int, string?>(number, null, null, out var absent);

                await Assert.That((matched, text)).IsEqualTo((true, expected));
                await Assert.That((refused, absent)).IsEqualTo((false, (string?)null));
            });
        }
        finally
        {
            BindingConverters.SetService(previous);
        }
    }

    /// <summary>An unregistered pair passes through only values that fit the target type.</summary>
    /// <returns>The sample task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task TryConvert_UnregisteredPairPassesThroughCompatibleValues() =>
        Gen.Select(Gen.Int, Gen.Bool).SampleAsync(static async (number, useNull) =>
        {
            object? input = useNull ? null : number;
            var toValue = RuntimeBindingConverter.TryConvert<object?, int>(input, null, null, out var scalar);
            var toNullable = RuntimeBindingConverter.TryConvert<object?, int?>(input, null, null, out var optional);
            var toString = RuntimeBindingConverter.TryConvert<object?, string?>(input, null, null, out var text);

            await Assert.That((toValue, scalar)).IsEqualTo((!useNull, useNull ? 0 : number));
            await Assert.That((toNullable, optional)).IsEqualTo((true, useNull ? null : (int?)number));
            await Assert.That((toString, text)).IsEqualTo((useNull, (string?)null));
        });
}
