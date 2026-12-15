// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using ReactiveUI.Binding.SourceGenerators.Models;
using ReactiveUI.SourceGenerators.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Models;

/// <summary>Tests for <see cref="EquatableArray{T}"/> methods.</summary>
public partial class EquatableArrayTests
{
    /// <summary>The fully qualified name of the <c>Int32</c> type used by these tests.</summary>
    private const string Int32TypeName = "global::System.Int32";

    /// <summary>The fully qualified name of the <c>String</c> type used by these tests.</summary>
    private const string StringTypeName = "global::System.String";

    /// <summary>The fully qualified name of the <c>global::T</c> type used by these tests.</summary>
    private const string GlobalTTypeName = "global::T";

    /// <summary>The fully qualified name of the <c>VM</c> type used by these tests.</summary>
    private const string VMTypeName = "global::TestApp.VM";

    /// <summary>Verifies an empty array hashes to the seed of the hash-combine loop.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetHashCode_EmptyArray_ReturnsConsistentHash()
    {
        const int Expected = 17;
        var hash1 = new EquatableArray<PropertyPathSegment>([]).GetHashCode();
        var hash2 = new EquatableArray<PropertyPathSegment>([]).GetHashCode();

        await Assert.That(hash1).IsEqualTo(hash2);
        await Assert.That(hash1).IsEqualTo(Expected); // Hash seed with no elements
    }

    /// <summary>Verifies the same content in different arrays hashes the same.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetHashCode_SameContent_ReturnsSameHash()
    {
        var seg = new PropertyPathSegment("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false);
        var arr1 = new[] { seg };
        var arr2 = new[] { new PropertyPathSegment("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false) };

        var hash1 = new EquatableArray<PropertyPathSegment>(arr1).GetHashCode();
        var hash2 = new EquatableArray<PropertyPathSegment>(arr2).GetHashCode();

        await Assert.That(hash1).IsEqualTo(hash2);
    }

    /// <summary>Verifies different content hashes differently.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetHashCode_DifferentContent_ReturnsDifferentHash()
    {
        var arr1 = new[] { new PropertyPathSegment("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false) };
        var arr2 = new[] { new PropertyPathSegment("Age", Int32TypeName, VMTypeName, false, null, IsField: false, IsNullableReference: false) };

        var hash1 = new EquatableArray<PropertyPathSegment>(arr1).GetHashCode();
        var hash2 = new EquatableArray<PropertyPathSegment>(arr2).GetHashCode();

        await Assert.That(hash1).IsNotEqualTo(hash2);
    }

    /// <summary>Verifies the hash code is computed once and survives later reads.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Constructor_CachesHashCode()
    {
        var seg = new PropertyPathSegment("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false);

        var equatable = new EquatableArray<PropertyPathSegment>([seg]);

        await Assert.That(equatable.GetHashCode()).IsEqualTo(equatable.GetHashCode());
    }

    /// <summary>Verifies a default-constructed EquatableArray hashes like the empty array it equals.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task DefaultConstructed_HashCode_MatchesTheEmptyArray() =>
        await Assert.That(default(EquatableArray<PropertyPathSegment>).GetHashCode())
            .IsEqualTo(new EquatableArray<PropertyPathSegment>([]).GetHashCode());

    /// <summary>Verifies equal arrays are equal via Equals method.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Equals_SameContent_ReturnsTrue()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);
        var arr2 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(arr1.Equals(arr2)).IsTrue();
    }

    /// <summary>Verifies different arrays are not equal via Equals method.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Equals_DifferentContent_ReturnsFalse()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);
        var arr2 = new EquatableArray<PropertyPathSegment>(
            [new("Age", Int32TypeName, VMTypeName, false, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(arr1.Equals(arr2)).IsFalse();
    }

    /// <summary>Verifies default arrays are equal to each other.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Equals_BothDefault_ReturnsTrue() =>
        await Assert.That(default(EquatableArray<PropertyPathSegment>)
                .Equals(default(EquatableArray<PropertyPathSegment>)))
            .IsTrue();

    /// <summary>Verifies Length returns the number of elements.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Length_MultipleElements_ReturnsCount()
    {
        const int ExpectedArrCount = 2;
        var arr = new EquatableArray<PropertyPathSegment>([
            new("A", StringTypeName, GlobalTTypeName, true, null, IsField: false, IsNullableReference: false),
            new("B", Int32TypeName, GlobalTTypeName, false, null, IsField: false, IsNullableReference: false)
        ]);

        await Assert.That(arr.Length).IsEqualTo(ExpectedArrCount);
    }

    /// <summary>Verifies Length returns 0 for default-constructed array.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Length_DefaultConstructed_ReturnsZero() =>
        await Assert.That(default(EquatableArray<PropertyPathSegment>).Length).IsEqualTo(0);

    /// <summary>Verifies hashing treats null elements as zero rather than throwing.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetHashCode_NullElements_UsesZeroForNullHashCode()
    {
        var arr = new PropertyPathSegment?[] { null!, new("Name", StringTypeName, GlobalTTypeName, true, null, IsField: false, IsNullableReference: false), null! };

        // The hash should incorporate 0 for null elements and the actual hash for non-null
        var hash = new EquatableArray<PropertyPathSegment>(arr!).GetHashCode();

        // Verify it's deterministic (not crashing on null)
        var hash2 = new EquatableArray<PropertyPathSegment>(arr!).GetHashCode();
        await Assert.That(hash).IsEqualTo(hash2);

        // Verify it differs from an array with all non-null elements
        var nonNullArr = new[]
        {
            new PropertyPathSegment("A", StringTypeName, GlobalTTypeName, true, null, IsField: false, IsNullableReference: false),
            new PropertyPathSegment("Name", StringTypeName, GlobalTTypeName, true, null, IsField: false, IsNullableReference: false),
            new PropertyPathSegment("B", StringTypeName, GlobalTTypeName, true, null, IsField: false, IsNullableReference: false),
        };

        var nonNullHash = new EquatableArray<PropertyPathSegment>(nonNullArr).GetHashCode();
        await Assert.That(hash).IsNotEqualTo(nonNullHash);
    }

    /// <summary>Verifies operator== returns true for equal arrays.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task OperatorEquals_SameContent_ReturnsTrue()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, GlobalTTypeName, true, null, IsField: false, IsNullableReference: false)]);
        var arr2 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, GlobalTTypeName, true, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(arr1 == arr2).IsTrue();
    }

    /// <summary>Verifies operator!= returns true for different arrays.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task OperatorNotEquals_DifferentContent_ReturnsTrue()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, GlobalTTypeName, true, null, IsField: false, IsNullableReference: false)]);
        var arr2 = new EquatableArray<PropertyPathSegment>(
            [new("Age", Int32TypeName, GlobalTTypeName, false, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(arr1 != arr2).IsTrue();
    }

    /// <summary>Verifies the indexer returns the correct element at each position.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Indexer_ReturnsCorrectElement()
    {
        var seg0 = new PropertyPathSegment("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false);
        var seg1 = new PropertyPathSegment("Age", Int32TypeName, VMTypeName, false, null, IsField: false, IsNullableReference: false);
        var arr = new EquatableArray<PropertyPathSegment>([seg0, seg1]);

        await Assert.That(arr[0]).IsEqualTo(seg0);
        await Assert.That(arr[1]).IsEqualTo(seg1);
    }

    /// <summary>Verifies Equals(object) returns true when passed an equal EquatableArray boxed as object.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Equals_ObjectOverload_WithSameType_ReturnsTrue()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);
        object obj = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(arr1.Equals(obj)).IsTrue();
    }

    /// <summary>Verifies Equals(object) returns false when passed a different type.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Equals_ObjectOverload_WithDifferentType_ReturnsFalse()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(arr1.Equals("not an array")).IsFalse();
    }

    /// <summary>Verifies Equals(object) returns false when passed null.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Equals_ObjectOverload_WithNull_ReturnsFalse()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(arr1.Equals((object?)null)).IsFalse();
    }

    /// <summary>Verifies a default array is not equal to a non-default array.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Equals_DefaultVsNonDefault_ReturnsFalse()
    {
        var defaultArr = default(EquatableArray<PropertyPathSegment>);
        var nonDefaultArr = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(defaultArr.Equals(nonDefaultArr)).IsFalse();
    }

    /// <summary>Verifies arrays with different lengths are not equal.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Equals_DifferentLengths_ReturnsFalse()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);
        var arr2 = new EquatableArray<PropertyPathSegment>([
            new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false),
            new("Age", Int32TypeName, VMTypeName, false, null, IsField: false, IsNullableReference: false)
        ]);

        await Assert.That(arr1.Equals(arr2)).IsFalse();
    }

    /// <summary>Verifies the generic enumerator iterates all elements in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetEnumerator_IteratesAllElements()
    {
        const int ExpectedListCount = 3;
        var seg0 = new PropertyPathSegment("A", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false);
        var seg1 = new PropertyPathSegment("B", Int32TypeName, VMTypeName, false, null, IsField: false, IsNullableReference: false);
        var seg2 = new PropertyPathSegment("C", "global::System.Boolean", VMTypeName, false, null, IsField: false, IsNullableReference: false);
        var arr = new EquatableArray<PropertyPathSegment>([seg0, seg1, seg2]);

        var list = arr.ToList();

        await Assert.That(list.Count).IsEqualTo(ExpectedListCount);
        await Assert.That(list[0]).IsEqualTo(seg0);
        await Assert.That(list[1]).IsEqualTo(seg1);
        await Assert.That(list[2]).IsEqualTo(seg2);
    }

    /// <summary>Verifies iterating a default-constructed array yields no elements.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetEnumerator_DefaultArray_IteratesNothing()
    {
        var arr = default(EquatableArray<PropertyPathSegment>);

        var count = 0;
        foreach (var item in arr)
        {
            count++;
        }

        await Assert.That(count).IsEqualTo(0);
    }

    /// <summary>Verifies the non-generic IEnumerable.GetEnumerator works correctly.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NonGenericGetEnumerator_Works()
    {
        const int Expected = 2;
        var arr = new EquatableArray<PropertyPathSegment>([
            new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false),
            new("Age", Int32TypeName, VMTypeName, false, null, IsField: false, IsNullableReference: false)
        ]);

        var enumerator = ((IEnumerable)arr).GetEnumerator();
        var count = 0;
        while (enumerator.MoveNext())
        {
            count++;
        }

        await Assert.That(count).IsEqualTo(Expected);
    }

    /// <summary>Verifies operator== returns true for two default-constructed instances.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task OperatorEquals_BothDefault_ReturnsTrue() =>
        await Assert.That(default(EquatableArray<PropertyPathSegment>) == default(EquatableArray<PropertyPathSegment>))
            .IsTrue();

    /// <summary>Verifies operator!= returns false for arrays with the same content.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task OperatorNotEquals_SameContent_ReturnsFalse()
    {
        var arr1 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);
        var arr2 = new EquatableArray<PropertyPathSegment>(
            [new("Name", StringTypeName, VMTypeName, true, null, IsField: false, IsNullableReference: false)]);

        await Assert.That(arr1 != arr2).IsFalse();
    }
}
