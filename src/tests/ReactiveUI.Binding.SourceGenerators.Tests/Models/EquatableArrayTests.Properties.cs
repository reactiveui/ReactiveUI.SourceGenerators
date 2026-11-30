// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.SourceGenerators.Helpers;
using IntImmutableArray = System.Collections.Immutable.ImmutableArray<int>;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;
using NonGenericEnumerable = System.Collections.IEnumerable;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Models;

/// <summary>Property-based tests for <see cref="EquatableArray{T}"/>.</summary>
public partial class EquatableArrayTests
{
    /// <summary>The smallest element a generated array holds. A narrow range makes equal arrays common.</summary>
    private const int MinElement = -3;

    /// <summary>The largest element a generated array holds.</summary>
    private const int MaxElement = 3;

    /// <summary>The longest array generated.</summary>
    private const int MaxLength = 12;

    /// <summary>Two wrappers over the same content are equal and hash the same.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_SameContent_IsEqualWithSameHash()
    {
        var generator = ShortArrays();

        await generator.SampleAsync(static async content =>
        {
            var left = new EquatableArray<int>(content);
            EquatableArray<int> right = new((int[])content.Clone());

            await Assert.That(left.Equals(right)).IsTrue();
            await Assert.That(left == right).IsTrue();
            await Assert.That(left != right).IsFalse();
            await Assert.That(left.Equals((object)right)).IsTrue();
            await Assert.That(left.GetHashCode()).IsEqualTo(right.GetHashCode());
        });
    }

    /// <summary>Equality agrees with element-by-element comparison, and equal wrappers hash the same.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_Equality_MatchesSequenceComparison()
    {
        var generator = Gen.Select(ShortArrays(), ShortArrays());

        await generator.SampleAsync(static async (first, second) =>
        {
            var left = new EquatableArray<int>(first);
            EquatableArray<int> right = new(second);
            var expected = first.AsSpan().SequenceEqual(second);

            await Assert.That(left.Equals(right)).IsEqualTo(expected);
            await Assert.That(right.Equals(left)).IsEqualTo(expected);
            await Assert.That(left != right).IsEqualTo(!expected);
            if (expected)
            {
                await Assert.That(left.GetHashCode()).IsEqualTo(right.GetHashCode());
            }
        });
    }

    /// <summary>A default wrapper is equal to an empty one, so it has to hash the same as well.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_DefaultAndEmpty_AreEqualWithSameHash()
    {
        EquatableArray<int> unset = default;
        var empty = new EquatableArray<int>([]);
        EquatableArray<int> nullWrapped = new(null!);

        await Assert.That(unset.Equals(empty)).IsTrue();
        await Assert.That(empty.Equals(unset)).IsTrue();
        await Assert.That(unset.GetHashCode()).IsEqualTo(empty.GetHashCode());
        await Assert.That(nullWrapped.Equals(unset)).IsTrue();
        await Assert.That(nullWrapped.GetHashCode()).IsEqualTo(unset.GetHashCode());
        await Assert.That(unset.Length).IsEqualTo(0);
        await Assert.That(unset.IsEmpty).IsTrue();
        await Assert.That(unset.AsSpan().Length).IsEqualTo(0);
        await Assert.That(unset.ToArray().Length).IsEqualTo(0);
    }

    /// <summary>A wrapper is never equal to an object of another type.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_ObjectOfAnotherType_IsNotEqual()
    {
        var generator = ShortArrays();

        await generator.SampleAsync(static async content =>
        {
            var wrapped = new EquatableArray<int>(content);

            await Assert.That(wrapped.Equals((object?)null)).IsFalse();
            await Assert.That(wrapped.Equals((object)content)).IsFalse();
            await Assert.That(wrapped.Equals((object)"text")).IsFalse();
        });
    }

    /// <summary>The length, span, indexer and copy all describe the content the wrapper was built from.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_Accessors_DescribeTheContent()
    {
        var generator = ShortArrays();

        await generator.SampleAsync(static async content =>
        {
            var wrapped = new EquatableArray<int>(content);

            await Assert.That(wrapped.Length).IsEqualTo(content.Length);
            await Assert.That(wrapped.IsEmpty).IsEqualTo(content.Length == 0);
            await Assert.That(wrapped.AsSpan().SequenceEqual(content)).IsTrue();
            for (var i = 0; i < content.Length; i++)
            {
                await Assert.That(wrapped[i]).IsEqualTo(content[i]);
            }

            var copy = wrapped.ToArray();
            await Assert.That(copy.AsSpan().SequenceEqual(content)).IsTrue();
            if (copy.Length > 0)
            {
                copy[0]++;
                await Assert.That(wrapped[0]).IsEqualTo(content[0]);
            }
        });
    }

    /// <summary>Both enumerators yield the content in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_Enumeration_YieldsTheContentInOrder()
    {
        var generator = ShortArrays();

        await generator.SampleAsync(static async content =>
        {
            var wrapped = new EquatableArray<int>(content);

            List<int> generic = [];
            foreach (var item in (IEnumerable<int>)wrapped)
            {
                generic.Add(item);
            }

            List<int> legacy = [];
            foreach (var item in (NonGenericEnumerable)wrapped)
            {
                legacy.Add((int)item);
            }

            await Assert.That(generic.ToArray().AsSpan().SequenceEqual(content)).IsTrue();
            await Assert.That(legacy.ToArray().AsSpan().SequenceEqual(content)).IsTrue();
        });
    }

    /// <summary>Wrapping a Roslyn array keeps its content, and a default Roslyn array wraps as empty.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_FromRoslyn_KeepsTheContent()
    {
        var unset = EquatableArray<int>.FromRoslyn(default);
        EquatableArray<int> empty = new([]);
        await Assert.That(unset.IsEmpty).IsTrue();
        await Assert.That(unset.Equals(empty)).IsTrue();

        var generator = ShortArrays();

        await generator.SampleAsync(static async content =>
        {
            IntImmutableArray roslyn = [.. content];
            var wrapped = EquatableArray<int>.FromRoslyn(roslyn);
            EquatableArray<int> expected = new(content);

            await Assert.That(wrapped.Equals(expected)).IsTrue();
            await Assert.That(wrapped.GetHashCode()).IsEqualTo(expected.GetHashCode());
        });
    }

    /// <summary>Creates a generator of short arrays of small integers.</summary>
    /// <returns>The generator.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Gen<int[]> ShortArrays() => Gen.Int[MinElement, MaxElement].Array[0, MaxLength];
}
