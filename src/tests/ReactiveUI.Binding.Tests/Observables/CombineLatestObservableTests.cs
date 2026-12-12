// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Binding.Observables;
using ReactiveUI.Primitives.Signals;

namespace ReactiveUI.Binding.Tests.Observables;

/// <summary>
/// Tests for <see cref="CombineLatestObservable"/>, which combines the latest value of two to sixteen sources. Each
/// arity hands every source's value to the selector in order.
/// </summary>
public class CombineLatestObservableTests
{
    /// <summary>The most sources an overload combines.</summary>
    private const int MostSources = 16;

    /// <summary>One source per position, each producing its one-based position.</summary>
    private static readonly IObservable<int>[] S = CreateSources();

    /// <summary>2 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_2Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(S[0], S[1], static (a, b) => $"{a}-{b}-"),
            "1-2-");

    /// <summary>3 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_3Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(S[0], S[1], S[2], static (a, b, c) => $"{a}-{b}-{c}-"),
            "1-2-3-");

    /// <summary>4 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_4Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(S[0], S[1], S[2], S[3], static (a, b, c, d) => $"{a}-{b}-{c}-{d}-"),
            "1-2-3-4-");

    /// <summary>5 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_5Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(S[0], S[1], S[2], S[3], S[4], static (a, b, c, d, e) => $"{a}-{b}-{c}-{d}-{e}-"),
            "1-2-3-4-5-");

    /// <summary>6 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_6Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(S[0], S[1], S[2], S[3], S[4], S[5], static (a, b, c, d, e, f) => $"{a}-{b}-{c}-{d}-{e}-{f}-"),
            "1-2-3-4-5-6-");

    /// <summary>7 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_7Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                static (a, b, c, d, e, f, g) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-"),
            "1-2-3-4-5-6-7-");

    /// <summary>8 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_8Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                static (a, b, c, d, e, f, g, h) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-"),
            "1-2-3-4-5-6-7-8-");

    /// <summary>9 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_9Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                S[8],
                static (a, b, c, d, e, f, g, h, i) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-{i}-"),
            "1-2-3-4-5-6-7-8-9-");

    /// <summary>10 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_10Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                S[8],
                S[9],
                static (a, b, c, d, e, f, g, h, i, j) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-{i}-{j}-"),
            "1-2-3-4-5-6-7-8-9-10-");

    /// <summary>11 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_11Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                S[8],
                S[9],
                S[10],
                static (a, b, c, d, e, f, g, h, i, j, k) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-{i}-{j}-{k}-"),
            "1-2-3-4-5-6-7-8-9-10-11-");

    /// <summary>12 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_12Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                S[8],
                S[9],
                S[10],
                S[11],
                static (a, b, c, d, e, f, g, h, i, j, k, l) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-{i}-{j}-{k}-{l}-"),
            "1-2-3-4-5-6-7-8-9-10-11-12-");

    /// <summary>13 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_13Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                S[8],
                S[9],
                S[10],
                S[11],
                S[12],
                static (a, b, c, d, e, f, g, h, i, j, k, l, m) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-{i}-{j}-{k}-{l}-{m}-"),
            "1-2-3-4-5-6-7-8-9-10-11-12-13-");

    /// <summary>14 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_14Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                S[8],
                S[9],
                S[10],
                S[11],
                S[12],
                S[13],
                static (a, b, c, d, e, f, g, h, i, j, k, l, m, n) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-{i}-{j}-{k}-{l}-{m}-{n}-"),
            "1-2-3-4-5-6-7-8-9-10-11-12-13-14-");

    /// <summary>15 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_15Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                S[8],
                S[9],
                S[10],
                S[11],
                S[12],
                S[13],
                S[14],
                static (a, b, c, d, e, f, g, h, i, j, k, l, m, n, o) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-{i}-{j}-{k}-{l}-{m}-{n}-{o}-"),
            "1-2-3-4-5-6-7-8-9-10-11-12-13-14-15-");

    /// <summary>16 sources reach the selector in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Create_16Sources_PassesEachInOrder() =>
        AssertCombines(
            CombineLatestObservable.Create(
                S[0],
                S[1],
                S[2],
                S[3],
                S[4],
                S[5],
                S[6],
                S[7],
                S[8],
                S[9],
                S[10],
                S[11],
                S[12],
                S[13],
                S[14],
                S[15],
                static (a, b, c, d, e, f, g, h, i, j, k, l, m, n, o, p) => $"{a}-{b}-{c}-{d}-{e}-{f}-{g}-{h}-{i}-{j}-{k}-{l}-{m}-{n}-{o}-{p}-"),
            "1-2-3-4-5-6-7-8-9-10-11-12-13-14-15-16-");

    /// <summary>Creates one source per position, each producing its one-based position.</summary>
    /// <returns>The sources.</returns>
    private static IObservable<int>[] CreateSources()
    {
        var sources = new IObservable<int>[MostSources];
        for (var index = 0; index < sources.Length; index++)
        {
            sources[index] = Signal.Return(index + 1);
        }

        return sources;
    }

    /// <summary>Checks that the combined observable produces the expected value on subscription.</summary>
    /// <param name="combined">The combined observable.</param>
    /// <param name="expected">The value the selector should produce.</param>
    /// <returns>A task representing the asynchronous check.</returns>
    private static async Task AssertCombines(IObservable<string> combined, string expected)
    {
        string? received = null;
        using (combined.Subscribe(value => received = value))
        {
            await Assert.That(received).IsEqualTo(expected);
        }
    }
}
