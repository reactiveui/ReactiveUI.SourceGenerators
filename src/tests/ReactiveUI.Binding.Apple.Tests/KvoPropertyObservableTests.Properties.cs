// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using CsCheck;

namespace ReactiveUI.Binding.Apple.Tests;

/// <summary>Model checks for what a key-value observation delivers.</summary>
public partial class KvoPropertyObservableTests
{
    /// <summary>The longest generated script.</summary>
    private const int MaxSteps = 24;

    /// <summary>The values a script sets, few enough that repeats are common.</summary>
    private static readonly string[] Texts = [string.Empty, "a", "b", "ab"];

    /// <summary>
    /// A subscription delivers the current value, then each value set while it is subscribed; distinct delivery drops a
    /// value equal to the one before it, and nothing set after disposal arrives.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Delivery_MatchesTheModel() =>
        Gen.Select(Gen.Bool, Gen.Bool, Gen.Int[1, MaxSteps], Gen.Int[0, Texts.Length - 1].Select(static index => Texts[index]).Array[1, MaxSteps]).SampleAsync(
            static async (distinct, beforeChange, disposeAt, sets) =>
            {
                using var model = new KvoModel { Text = sets[0] };
                var values = new List<string>();
                var expected = new List<string> { sets[0] };
                var subscription = Observe(model, distinct, beforeChange).Subscribe(new ListObserver(values));

                for (var i = 1; i < sets.Length; i++)
                {
                    if (i == disposeAt)
                    {
                        subscription.Dispose();
                    }

                    model.Text = sets[i];
                    if (i < disposeAt && (!distinct || sets[i] != expected[^1]))
                    {
                        expected.Add(sets[i]);
                    }
                }

                subscription.Dispose();

                await Assert.That(values.Count).IsEqualTo(expected.Count);
                await Assert.That(Joined(values)).IsEqualTo(Joined(expected));
            });
}
