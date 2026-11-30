// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.Bindings.Converters;

/// <summary>Checks registration snapshots and converter selection against an ordered model.</summary>
public partial class ConverterRegistryTests
{
    /// <summary>The highest number of registrations per registry per sample.</summary>
    private const int MaxRegistrations = 16;

    /// <summary>The type pairs used in registrations and lookups.</summary>
    private static readonly Type[] Types = [typeof(string), typeof(int), typeof(int?), typeof(object)];

    /// <summary>A small pool of affinities includes ties and non-applicable converters.</summary>
    private static readonly Gen<(Type From, Type To, int Score)[]> Registrations =
        Gen.Select(Gen.OneOf(Types), Gen.OneOf(Types), Gen.OneOf(-2, -1, 0, 1, 2, 3)).Array[0, MaxRegistrations];

    /// <summary>Checks affinity, exact type matching, precedence and snapshots across new registrations.</summary>
    /// <returns>The sample task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ResolveConverter_MatchesRegistrationOrderAndAffinity() =>
        Gen.Select(Registrations, Registrations, Registrations, Registrations).SampleAsync(
            static async (typed, fallback, setMethod, later) =>
            {
                var service = new ConverterService();
                var typedModel = MakeConverters(typed);
                var fallbackModel = MakeConverters(fallback);
                var setMethodModel = MakeConverters(setMethod);
                var laterModel = MakeConverters(later);
                AddConverters(service.TypedConverters.Register, typedModel);
                AddConverters(service.FallbackConverters.Register, fallbackModel);
                AddConverters(service.SetMethodConverters.Register, setMethodModel);

                await CheckWinners(service, typedModel, fallbackModel, setMethodModel);
                var typedSnapshot = service.TypedConverters.GetAllConverters();
                var fallbackSnapshot = service.FallbackConverters.GetAllConverters();
                var setSnapshot = service.SetMethodConverters.GetAllConverters();

                AddConverters(service.TypedConverters.Register, laterModel);
                AddConverters(service.FallbackConverters.Register, laterModel);
                AddConverters(service.SetMethodConverters.Register, laterModel);

                await Assert.That(typedSnapshot.ToHashSet().SetEquals(typedModel)).IsTrue();
                await Assert.That(typedSnapshot.Count()).IsEqualTo(typedModel.Length);
                await Assert.That(fallbackSnapshot.SequenceEqual(fallbackModel)).IsTrue();
                await Assert.That(setSnapshot.SequenceEqual(setMethodModel)).IsTrue();
                await Assert.That(service.TypedConverters.GetAllConverters().ToHashSet().SetEquals(typedModel.Concat(laterModel))).IsTrue();
                await Assert.That(service.TypedConverters.GetAllConverters().Count()).IsEqualTo(typedModel.Length + laterModel.Length);
                await Assert.That(service.FallbackConverters.GetAllConverters().SequenceEqual(fallbackModel.Concat(laterModel))).IsTrue();
                await Assert.That(service.SetMethodConverters.GetAllConverters().SequenceEqual(setMethodModel.Concat(laterModel))).IsTrue();
                await CheckWinners(service, [.. typedModel, .. laterModel], [.. fallbackModel, .. laterModel], [.. setMethodModel, .. laterModel]);
            });

    /// <summary>Converts generated specifications into distinct converter instances.</summary>
    /// <param name="registrations">The ordered converter specifications.</param>
    /// <returns>The converter instances.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ScoredConverter[] MakeConverters((Type From, Type To, int Score)[] registrations) =>
        [.. registrations.Select(static entry => new ScoredConverter(entry.From, entry.To, entry.Score))];

    /// <summary>Registers converters in model order.</summary>
    /// <param name="register">The target registry's registration method.</param>
    /// <param name="converters">The converters to register.</param>
    private static void AddConverters(Action<ScoredConverter> register, ScoredConverter[] converters)
    {
        foreach (var converter in converters)
        {
            register(converter);
        }
    }

    /// <summary>Asserts that each registry and the service return the modeled winner.</summary>
    /// <param name="service">The service under test.</param>
    /// <param name="typed">The typed registration model.</param>
    /// <param name="fallback">The fallback registration model.</param>
    /// <param name="setMethod">The set-method registration model.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CheckWinners(ConverterService service, ScoredConverter[] typed, ScoredConverter[] fallback, ScoredConverter[] setMethod)
    {
        foreach (var from in Types)
        {
            foreach (var to in Types)
            {
                var bestTyped = Winner(typed, from, to);
                var bestFallback = Winner(fallback, from, to);
                var bestSetMethod = Winner(setMethod, from, to);
                await Assert.That(service.TypedConverters.TryGetConverter(from, to)).IsEqualTo(bestTyped);
                await Assert.That(service.FallbackConverters.TryGetConverter(from, to)).IsEqualTo(bestFallback);
                await Assert.That(service.ResolveSetMethodConverter(from, to)).IsEqualTo(bestSetMethod);
                await Assert.That(service.ResolveConverter(from, to)).IsEqualTo(bestTyped ?? bestFallback);
            }
        }
    }

    /// <summary>Finds the first maximum among eligible pairs.</summary>
    /// <param name="converters">The registration order.</param>
    /// <param name="from">The queried source type.</param>
    /// <param name="to">The queried target type.</param>
    /// <returns>The highest eligible converter, if any.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ScoredConverter? Winner(ScoredConverter[] converters, Type from, Type to) =>
        converters.Where(converter => converter.FromType == from && converter.ToType == to && converter.Score > 0)
            .MaxBy(static converter => converter.Score);

    /// <summary>Supplies a fixed score to each registry for one type pair.</summary>
    /// <param name="from">The source type.</param>
    /// <param name="to">The target type.</param>
    /// <param name="score">The reported affinity.</param>
    private sealed class ScoredConverter(Type from, Type to, int score) : IBindingTypeConverter, IBindingFallbackConverter, ISetMethodBindingConverter
    {
        /// <inheritdoc/>
        public Type FromType { get; } = from;

        /// <inheritdoc/>
        public Type ToType { get; } = to;

        /// <summary>Gets the modeled affinity.</summary>
        internal int Score { get; } = score;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAffinityForObjects() => Score;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAffinityForObjects(Type? fromType, Type? toType) => fromType == FromType && toType == ToType ? Score : 0;

        /// <inheritdoc/>
        public bool TryConvertTyped(object? from, object? conversionHint, out object? result)
        {
            result = null;
            return false;
        }

        /// <inheritdoc/>
        public bool TryConvert(Type fromType, object from, Type toType, object? conversionHint, [NotNullWhen(true)] out object? result)
        {
            result = null;
            return false;
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public object? PerformSet(object? toTarget, object? newValue, object?[]? arguments) => newValue;
    }
}
