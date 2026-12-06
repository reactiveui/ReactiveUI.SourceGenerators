// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using ReactiveUI.SourceGenerators.Helpers;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks how a Roslyn array is read as a plain array.</summary>
public sealed class RoslynArrayTests
{
    /// <summary>A populated array is read without a copy.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task Unwrap_Populated_ReturnsTheSameItems()
    {
        var array = ImmutableArray.Create("a", "b");

        await Assert.That(RoslynArray.Unwrap(array)).IsEquivalentTo(["a", "b"]);
    }

    /// <summary>A default array, which has no backing array, reads as empty.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task Unwrap_Default_ReturnsEmpty() =>
        await Assert.That(RoslynArray.Unwrap(default(ImmutableArray<int>))).IsEmpty();
}
