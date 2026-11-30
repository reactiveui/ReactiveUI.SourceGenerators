// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using CultureInfo = System.Globalization.CultureInfo;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.Bindings.TypeConverters;

/// <summary>Checks the built-in converters against the platform conversion contracts.</summary>
public partial class BindingTypeConverterBaseTests
{
    /// <summary>The longest generated run of digits, well outside the range of the integer types.</summary>
    private const int LongTextLength = 2048;

    /// <summary>The longest generated arbitrary UTF-16 string.</summary>
    private const int TextLength = 48;

    /// <summary>The upper bound for random precision, keeping formatted output small.</summary>
    private const int MaxPrecision = 24;

    /// <summary>The number of samples per scalar type.</summary>
    private const int SamplesPerScalar = 96;

    /// <summary>The largest supported calendar offset, in minutes.</summary>
    private const int MaxOffsetMinutes = 14 * 60;

    /// <summary>The ticks range keeps temporal values inside all of the sampled calendars.</summary>
    private static readonly Gen<long> CalendarTicks = Gen.Long[
        new DateOnly(2001, 1, 1).DayNumber * TimeSpan.TicksPerDay,
        new DateOnly(2030, 12, 31).DayNumber * TimeSpan.TicksPerDay];

    /// <summary>Text includes different scripts, invalid UTF-16 and overflowing numbers.</summary>
    private static readonly Gen<string> HostileText = Gen.OneOf(
        Gen.Char.Array[0, TextLength].Select(static chars => new string(chars)),
        Gen.Char['0', '9'].Select(static digit => new string(digit, LongTextLength)),
        Gen.OneOf("NaN", "Infinity", "1e9999", "12:34", "true", "٠١٢", "https://[", "./folder"));

    /// <summary>These cultures differ in number, time and calendar formats.</summary>
    private static readonly Gen<string> Cultures = Gen.OneOf("en-US", "fr-FR", "ar-SA");

    /// <summary>Compares numeric formatting, parsing and nullable conversion with .NET.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task NumericConverters_MatchPlatformSemantics()
    {
        await CheckScalar(Gen.Byte, "D");
        await CheckScalar(Gen.Short, "D");
        await CheckScalar(Gen.Int, "D");
        await CheckScalar(Gen.Long, "D");
        await CheckScalar(Gen.Int.Select(BitConverter.Int32BitsToSingle), "F");
        await CheckScalar(Gen.Long.Select(BitConverter.Int64BitsToDouble), "F");
        await CheckScalar(Gen.Decimal, "F");
    }

    /// <summary>Compares scalar text conversions with culture-sensitive .NET parsing and formatting.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task ScalarConverters_MatchPlatformSemantics()
    {
        await CheckScalar(Gen.Bool, null);
        await CheckScalar(Gen.Guid, null);
        await CheckScalar(CalendarTicks.Select(static ticks => new DateTime(ticks, DateTimeKind.Utc)), null);
        await CheckScalar(Gen.Select(CalendarTicks, Gen.Int[-MaxOffsetMinutes, MaxOffsetMinutes], static (ticks, offset) => new DateTimeOffset(ticks, TimeSpan.FromMinutes(offset))), null);
        await CheckScalar(Gen.Long.Select(TimeSpan.FromTicks), null);
        await CheckScalar(CalendarTicks.Select(static ticks => DateOnly.FromDateTime(new(ticks, DateTimeKind.Utc))), null);
        await CheckScalar(Gen.Long[0, TimeSpan.TicksPerDay - 1].Select(static ticks => new TimeOnly(ticks)), null);
    }

    /// <summary>Checks URI, identity and equality conversions, including null and non-string inputs.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ReferenceConverters_MatchPlatformSemantics() =>
        Gen.Select(HostileText.Null(), HostileText.Null(), Gen.Int).SampleAsync(
            static async (text, hint, number) =>
            {
                var valid = Uri.TryCreate(text, UriKind.RelativeOrAbsolute, out var parsed);
                await CheckConversion(new StringToUriTypeConverter(), text, hint, (valid, parsed));
                await CheckConversion(new UriToStringTypeConverter(), parsed, hint, (valid, parsed?.ToString()));

                var identity = new StringConverter();
                await CheckBoxed(identity, text, hint, (text is not null, text));
                await CheckBoxed(identity, number, hint, (false, null));

                var equality = new EqualityTypeConverter();
                await CheckBoxed(equality, text, hint, (true, Equals(text, hint)));
                await CheckBoxed(equality, number, number, (true, true));
                await CheckBoxed(equality, number, hint, (true, false));
            },
            iter: SamplesPerScalar);

    /// <summary>Checks one scalar in both directions and in its nullable forms.</summary>
    /// <typeparam name="T">The scalar type.</typeparam>
    /// <param name="values">The value generator.</param>
    /// <param name="numericFormat">The precision prefix for numeric types.</param>
    /// <returns>The sample task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task CheckScalar<T>(Gen<T> values, string? numericFormat)
        where T : struct, IParsable<T>
    {
        var service = new ConverterService();
        DefaultConverterRegistration.RegisterDefaults(service);
        return Gen.Select(Gen.Const((Registry: service.TypedConverters, NumericFormat: numericFormat)), values, Cultures, Gen.Int[0, MaxPrecision], HostileText)
            .SampleAsync(
                static async (settings, value, culture, precision, text) =>
                {
                    var previous = CultureInfo.CurrentCulture;
                    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                    try
                    {
                        await CheckScalarText(settings.Registry, value, settings.NumericFormat, precision, text);
                        if (settings.NumericFormat is not null)
                        {
                            await CheckNullableValue(settings.Registry, value, precision);
                        }
                    }
                    finally
                    {
                        CultureInfo.CurrentCulture = previous;
                    }
                },
                iter: SamplesPerScalar);
    }

    /// <summary>Models parsing with TryParse and formatting with the scalar's ToString.</summary>
    /// <typeparam name="T">The scalar type.</typeparam>
    /// <param name="registry">The built-in converter registry.</param>
    /// <param name="value">The scalar to format and parse.</param>
    /// <param name="numericFormat">The precision prefix for numeric types.</param>
    /// <param name="precision">The precision to test.</param>
    /// <param name="text">Additional text to parse.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CheckScalarText<T>(BindingTypeConverterRegistry registry, T value, string? numericFormat, int precision, string text)
        where T : struct, IParsable<T>
    {
        var format = GetConverter<T, string>(registry);
        var nullableFormat = GetConverter<T?, string>(registry);
        var parse = GetConverter<string, T>(registry);
        var nullableParse = GetConverter<string, T?>(registry);
        var formatted = value.ToString();

        await CheckConversion(format, value, null, (true, formatted));
        await CheckConversion(nullableFormat, value, null, (true, formatted));
        await CheckConversion(nullableFormat, null, precision, (true, null));
        await CheckBoxed(format, null, precision, (false, null));

        if (numericFormat is not null)
        {
            await CheckNumericFormat(format, nullableFormat, value, precision, numericFormat);
        }
        else
        {
            await CheckConversion(format, value, precision, (true, formatted));
            await CheckConversion(nullableFormat, value, "O", (true, formatted));
        }

        await CheckParse(parse, nullableParse, formatted, precision);
        await CheckParse(parse, nullableParse, text, precision);
        await CheckParse(parse, nullableParse, string.Empty, precision);
        await CheckParse(parse, nullableParse, null, precision);
    }

    /// <summary>Compares bounded precision and explicit formats, including the platform's format failures.</summary>
    /// <typeparam name="T">The numeric type.</typeparam>
    /// <param name="format">The non-nullable converter.</param>
    /// <param name="nullableFormat">The nullable converter.</param>
    /// <param name="value">The numeric input.</param>
    /// <param name="precision">The precision to test.</param>
    /// <param name="prefix">The numeric precision prefix.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CheckNumericFormat<T>(
        IBindingTypeConverter<T, string> format,
        IBindingTypeConverter<T?, string> nullableFormat,
        T value,
        int precision,
        string prefix)
        where T : struct
    {
        var culture = CultureInfo.CurrentCulture;
        foreach (var hint in new object[] { precision, -precision, int.MaxValue, "G", "0.00;[0.00]", "X", "D", "{0" })
        {
            var specifier = hint is int places ? string.Concat(prefix, places.ToString(culture)) : (string)hint;
            string expected;
            try
            {
                expected = ((IFormattable)value).ToString(specifier, culture);
            }
            catch (FormatException)
            {
                await Assert.That(() => format.TryConvert(value, hint, out _)).Throws<FormatException>();
                await Assert.That(() => nullableFormat.TryConvertTyped(value, hint, out _)).Throws<FormatException>();
                continue;
            }

            await CheckConversion(format, value, hint, (true, expected));
            await CheckConversion(nullableFormat, value, hint, (true, expected));
        }
    }

    /// <summary>Checks success, the parsed value and the nullable empty-input rule.</summary>
    /// <typeparam name="T">The scalar type.</typeparam>
    /// <param name="parse">The non-nullable converter.</param>
    /// <param name="nullableParse">The nullable converter.</param>
    /// <param name="text">The input to parse.</param>
    /// <param name="hint">The hint that parsing should ignore.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CheckParse<T>(IBindingTypeConverter<string, T> parse, IBindingTypeConverter<string, T?> nullableParse, string? text, object hint)
        where T : struct, IParsable<T>
    {
        var success = T.TryParse(text, CultureInfo.CurrentCulture, out var parsed);
        var empty = string.IsNullOrEmpty(text);
        await CheckConversion(parse, text, hint, (success, parsed));
        await CheckConversion(nullableParse, text, hint, (success || empty, success ? parsed : null));
    }

    /// <summary>Checks boxing, nullable wrapping and rejection of a missing scalar.</summary>
    /// <typeparam name="T">The scalar type.</typeparam>
    /// <param name="registry">The built-in converter registry.</param>
    /// <param name="value">The scalar to wrap and unwrap.</param>
    /// <param name="hint">The hint that should not change the value.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CheckNullableValue<T>(BindingTypeConverterRegistry registry, T value, object hint)
        where T : struct
    {
        var wrap = GetConverter<T, T?>(registry);
        var unwrap = GetConverter<T?, T>(registry);
        await CheckConversion(wrap, value, hint, (true, value));
        await CheckConversion(unwrap, value, hint, (true, value));
        await CheckConversion(unwrap, null, hint, (false, default));
        await CheckBoxed(wrap, null, hint, (false, null));
    }

    /// <summary>Reads the registered converter for the exact scalar pair.</summary>
    /// <typeparam name="TFrom">The source type.</typeparam>
    /// <typeparam name="TTo">The target type.</typeparam>
    /// <param name="registry">The built-in converter registry.</param>
    /// <returns>The strongly typed converter.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IBindingTypeConverter<TFrom, TTo> GetConverter<TFrom, TTo>(BindingTypeConverterRegistry registry) =>
        (IBindingTypeConverter<TFrom, TTo>)registry.TryGetConverter(typeof(TFrom), typeof(TTo))!;

    /// <summary>Compares the typed result, its boxed equivalent and rejection of a wrong source type.</summary>
    /// <typeparam name="TFrom">The source type.</typeparam>
    /// <typeparam name="TTo">The target type.</typeparam>
    /// <param name="converter">The typed converter.</param>
    /// <param name="input">The source value.</param>
    /// <param name="hint">The conversion hint.</param>
    /// <param name="expected">The expected success and output.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CheckConversion<TFrom, TTo>(
        IBindingTypeConverter<TFrom, TTo> converter,
        TFrom? input,
        object? hint,
        (bool Success, TTo? Value) expected)
    {
        var success = converter.TryConvert(input, hint, out var value);
        await Assert.That((success, value)).IsEqualTo(expected);
        await CheckBoxed(converter, input, hint, (expected.Success, expected.Success ? (object?)expected.Value : null));
        await CheckBoxed(converter, new(), hint, (false, null));
    }

    /// <summary>Compares success and output of the converter's object entry point.</summary>
    /// <param name="converter">The boxed converter.</param>
    /// <param name="input">The boxed source value.</param>
    /// <param name="hint">The conversion hint.</param>
    /// <param name="expected">The expected success and output.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CheckBoxed(IBindingTypeConverter converter, object? input, object? hint, (bool Success, object? Value) expected)
    {
        var success = converter.TryConvertTyped(input, hint, out var value);
        await Assert.That((success, value)).IsEqualTo(expected);
    }
}
