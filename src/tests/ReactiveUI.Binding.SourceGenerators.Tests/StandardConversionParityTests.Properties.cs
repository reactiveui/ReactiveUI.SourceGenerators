// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using ReactiveUI.Binding.SourceGenerators.Plugins.Conversion;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using CultureInfo = System.Globalization.CultureInfo;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Checks generated conversion stages against every registered standard converter.</summary>
public partial class StandardConversionParityTests
{
    /// <summary>The number of generated inputs per built-in conversion pair.</summary>
    private const int SamplesPerPair = 64;

    /// <summary>Language conversions have the lowest positive priority.</summary>
    private const int LanguageAffinity = 1;

    /// <summary>Bounded numeric hints exercise width, precision, custom format and default formatting.</summary>
    private static readonly Gen<object?> Hints = Gen.OneOf(
        Gen.Int[0, 24].Select(static precision => (object?)precision),
        Gen.OneOf<object?>("G", "F2", "0.00;[0.00]", null, false));

    /// <summary>Compiles each stage once and compares each emitted value or refusal with the runtime provider.</summary>
    /// <returns>The assertion task.</returns>
    [Test]
    public async Task GeneratedStages_MatchRuntimeConverters()
    {
        var providers = BuiltInConverters();
        var result = TestHelper.RunGenerator(BuildStages(providers), LanguageVersion.CSharp10);
        await result.CompilationSucceeds();

        var (assembly, context) = TestHelper.EmitAndLoad(result, true);
        try
        {
            var stages = assembly.GetType("ConversionStages")!;
            for (var index = 0; index < providers.Length; index++)
            {
                var run = stages.GetMethod($"Convert{index}")!.CreateDelegate<Func<object?, object?, (bool Success, object? Value)>>();
                await SampleStage(providers[index], run);
            }
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>The registry prefers a built-in converter to a language conversion for the same pair.</summary>
    /// <returns>The assertion task.</returns>
    [Test]
    public async Task Select_PrefersTheStrongestApplicableConversion()
    {
        var compilation = (CSharpCompilation)TestHelper.CreateCompilation(string.Empty);
        var providers = BuiltInConverters();
        foreach (var provider in providers)
        {
            var direct = ConversionPluginRegistry.Select(TypeSymbol(compilation, provider.FromType), TypeSymbol(compilation, provider.ToType), compilation);
            await Assert.That(direct?.Affinity).IsEqualTo(provider.GetAffinityForObjects());
        }

        var byType = providers.ToDictionary(static converter => (converter.FromType, converter.ToType));
        var types = providers.SelectMany(static converter => new[] { converter.FromType, converter.ToType }).Distinct().ToArray();
        await Gen.Select(Gen.Const((compilation, byType)), Gen.OneOf(types), Gen.OneOf(types)).SampleAsync(
            static async (settings, source, target) =>
            {
                var from = TypeSymbol(settings.compilation, source);
                var to = TypeSymbol(settings.compilation, target);
                var candidate = ConversionPluginRegistry.Select(from, to, settings.compilation);
                var assignment = settings.compilation.ClassifyConversion(from, to);
                var languageAffinity = assignment.IsImplicit && !assignment.IsBoxing ? LanguageAffinity : (int?)null;
                var expected = settings.byType.TryGetValue((source, target), out var provider)
                    ? provider.GetAffinityForObjects()
                    : languageAffinity;
                await Assert.That(candidate?.Affinity).IsEqualTo(expected);
            });
    }

    /// <summary>Only an expression-bodied selector supplies a valid source or target symbol.</summary>
    /// <param name="cancellationToken">Cancels syntax lookup.</param>
    /// <returns>The assertion task.</returns>
    [Test]
    public async Task Select_RejectsSelectorsWithoutExpressionTypes(CancellationToken cancellationToken)
    {
        const int ExpectedSelectorCount = 3;
        var compilation = TestHelper.CreateCompilation(
            """
            using System;
            class Usage
            {
                private static void Accept(Func<int, int> selector) { }
                public static void Run()
                {
                    Accept(x => x + 1);
                    Accept(x => { return x; });
                    Accept(Math.Abs);
                }
            }
            """);
        var tree = compilation.SyntaxTrees.Single();
        var model = compilation.GetSemanticModel(tree);
        var selectors = (await tree.GetRootAsync(cancellationToken)).DescendantNodes()
            .OfType<ArgumentSyntax>()
            .Select(argument => ConversionPluginRegistry.SelectorType(argument.Expression, model, cancellationToken))
            .ToArray();
        await Assert.That(selectors.Length).IsEqualTo(ExpectedSelectorCount);
        await Assert.That(selectors[0]?.SpecialType).IsEqualTo(SpecialType.System_Int32);
        await Assert.That(selectors[1]).IsNull();
        await Assert.That(selectors[2]).IsNull();
        await Assert.That(ConversionPluginRegistry.Select(selectors[1], selectors[0], compilation)).IsNull();
        await Assert.That(ConversionPluginRegistry.Select(selectors[0], selectors[2], compilation)).IsNull();
    }

    /// <summary>A converter for a framework scalar does not match same-named consumer types.</summary>
    /// <returns>The assertion task.</returns>
    [Test]
    public async Task Select_RejectsLookalikeFrameworkTypes()
    {
        var compilation = TestHelper.CreateCompilation(
            """
            namespace Consumer { public struct Guid { } }
            namespace Consumer.System { public struct Guid { } }
            """);
        var text = compilation.GetSpecialType(SpecialType.System_String);
        var names = Gen.OneOf("Consumer.Guid", "Consumer.System.Guid");
        await Gen.Select(Gen.Const((compilation, text)), names).SampleAsync(static async (settings, name) =>
        {
            var lookalike = settings.compilation.GetTypeByMetadataName(name);
            await Assert.That(lookalike).IsNotNull();
            await Assert.That(ConversionPluginRegistry.Select(settings.text, lookalike, settings.compilation)).IsNull();
            await Assert.That(ConversionPluginRegistry.Select(lookalike, settings.text, settings.compilation)).IsNull();
        });
    }

    /// <summary>Builds a stage per built-in pair through the compiler's normal conversion emitter.</summary>
    /// <param name="providers">The pairs covered by the runtime.</param>
    /// <returns>The source of the executable stage fixture.</returns>
    /// <exception cref="InvalidOperationException">A standard converter is missing a generated counterpart.</exception>
    private static string BuildStages(IBindingTypeConverter[] providers)
    {
        var compilation = TestHelper.CreateCompilation(string.Empty);
        var writer = SourceWriter.Rent();
        _ = writer.Line("using ReactiveUI.Primitives;")
            .Line("public static class ConversionStages")
            .OpenBlock();

        for (var index = 0; index < providers.Length; index++)
        {
            var provider = providers[index];
            var source = TypeSymbol(compilation, provider.FromType);
            var target = TypeSymbol(compilation, provider.ToType);
            var from = source.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var to = target.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var conversion = ConversionPluginRegistry.Select(source, target, compilation)
                ?? throw new InvalidOperationException($"No generated conversion for {from} to {to}.");

            _ = writer.Line($"public static (bool Success, object Value) Convert{index}(object value, object hint)")
                .OpenBlock()
                .Line($"System.IObservable<{from}> source = new ReactiveUI.Primitives.Advanced.ImmediateReturnSignal<{from}>(({from})value);");
            ConversionEmitter.EmitStage(writer, "source", "converted", from, to, conversion, new("hint", "null"));
            _ = writer.Line("var result = (false, (object)null);")
                .Line("using (converted.Subscribe(emitted => result = (true, emitted)))")
                .OpenBlock()
                .Line("return result;")
                .CloseBlock()
                .CloseBlock();
        }

        return writer.CloseBlock().ToStringAndReturn();
    }

    /// <summary>Matches a runtime type to its symbol, retaining nullable value wrappers.</summary>
    /// <param name="compilation">The host compilation.</param>
    /// <param name="type">The runtime provider's declared type.</param>
    /// <returns>The matching framework symbol.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static INamedTypeSymbol TypeSymbol(Compilation compilation, Type type) =>
        Nullable.GetUnderlyingType(type) is { } valueType
            ? compilation.GetSpecialType(SpecialType.System_Nullable_T).Construct(TypeSymbol(compilation, valueType))
            : compilation.GetTypeByMetadataName(type.FullName!)!;

    /// <summary>Gets standard providers without relying on process-wide registrations.</summary>
    /// <returns>The declared built-in converter pairs.</returns>
    private static IBindingTypeConverter[] BuiltInConverters()
    {
        var service = new ConverterService();
        DefaultConverterRegistration.RegisterDefaults(service);
        return [.. service.TypedConverters.GetAllConverters()];
    }

    /// <summary>Exercises ordinary and hostile input, nulls, custom format and culture-sensitive branches.</summary>
    /// <param name="provider">The runtime converter.</param>
    /// <param name="run">The compiled generated conversion stage.</param>
    /// <returns>The sample task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task SampleStage(IBindingTypeConverter provider, Func<object?, object?, (bool Success, object? Value)> run) =>
        Gen.Select(Gen.Const((provider, run)), Gen.Long, Hints, Utf16TextGenerators.AnyText, Gen.OneOf("en-US", "fr-FR", "ar-SA"))
            .SampleAsync(
                static async (stage, bits, hint, text, culture) =>
                {
                    var previous = CultureInfo.CurrentCulture;
                    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                    try
                    {
                        var source = stage.provider.FromType;
                        var target = stage.provider.ToType;
                        await CheckAgreement(stage.provider, stage.run, ValueFor(source, bits), hint);

                        if (!source.IsValueType || Nullable.GetUnderlyingType(source) is not null)
                        {
                            await CheckAgreement(stage.provider, stage.run, null, hint);
                        }

                        if (source == typeof(string))
                        {
                            await CheckAgreement(stage.provider, stage.run, ValueFor(target, bits).ToString(), hint);
                            await CheckAgreement(stage.provider, stage.run, text, hint);
                            await CheckAgreement(stage.provider, stage.run, string.Empty, hint);
                        }

                        if (source == typeof(object))
                        {
                            await CheckAgreement(stage.provider, stage.run, bits, bits);
                        }
                    }
                    finally
                    {
                        CultureInfo.CurrentCulture = previous;
                    }
                },
                iter: SamplesPerPair);

    /// <summary>Compares actual delivery with the runtime conversion result and assignment fallback.</summary>
    /// <param name="provider">The matching runtime converter.</param>
    /// <param name="run">The compiled generated stage.</param>
    /// <param name="input">The incoming value.</param>
    /// <param name="hint">The caller's conversion hint.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CheckAgreement(
        IBindingTypeConverter provider,
        Func<object?, object?, (bool Success, object? Value)> run,
        object? input,
        object? hint)
    {
        var success = provider.TryConvertTyped(input, hint, out var value);
        var expected = success || provider.FromType == provider.ToType ? (true, success ? value : input) : (false, null);
        await Assert.That(run(input, hint)).IsEqualTo(expected);
    }

    /// <summary>Creates representative values from the scalar type's bits or legal range.</summary>
    /// <param name="type">The declared CLR conversion type.</param>
    /// <param name="bits">The random sample bits.</param>
    /// <returns>A value that can be cast to the declared type.</returns>
    private static object ValueFor(Type type, long bits)
    {
        const int DaysInCalendarRange = 10_000;
        const int CalendarStartYear = 2000;
        const decimal FractionScale = 1000M;
        const int MaxOffsetMinutes = 14 * 60;
        var nonNullable = Nullable.GetUnderlyingType(type) ?? type;
        var date = new DateOnly(CalendarStartYear, 1, 1).AddDays((int)(unchecked((ulong)bits) % DaysInCalendarRange));
        var time = new TimeOnly((long)(unchecked((ulong)bits) % TimeSpan.TicksPerDay));
        return Type.GetTypeCode(nonNullable) switch
        {
            TypeCode.Byte => unchecked((byte)bits),
            TypeCode.Int16 => unchecked((short)bits),
            TypeCode.Int32 => unchecked((int)bits),
            TypeCode.Int64 => bits,
            TypeCode.Single => BitConverter.Int32BitsToSingle(unchecked((int)bits)),
            TypeCode.Double => BitConverter.Int64BitsToDouble(bits),
            TypeCode.Decimal => bits / FractionScale,
            TypeCode.Boolean => (bits & 1) != 0,
            TypeCode.DateTime => date.ToDateTime(time, DateTimeKind.Utc),
            TypeCode.String => bits.ToString(CultureInfo.CurrentCulture),
            _ => nonNullable.Name switch
            {
                nameof(DateOnly) => date,
                nameof(TimeOnly) => time,
                nameof(TimeSpan) => TimeSpan.FromTicks(bits),
                nameof(DateTimeOffset) => new DateTimeOffset(date, time, TimeSpan.FromMinutes(bits % MaxOffsetMinutes)),
                nameof(Guid) => new Guid([.. BitConverter.GetBytes(bits), .. BitConverter.GetBytes(~bits)]),
                nameof(Uri) => new Uri($"./path/{bits}", UriKind.Relative),
                _ => bits,
            },
        };
    }
}
