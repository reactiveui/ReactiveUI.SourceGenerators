// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Foundation;

namespace ReactiveUI.Binding.Apple.Tests;

/// <summary>Tests for <see cref="KvoPropertyObservable{T}"/> against a real Objective-C object.</summary>
public partial class KvoPropertyObservableTests
{
    /// <summary>The value a test starts with.</summary>
    private const string Initial = "initial";

    /// <summary>The value a test changes to.</summary>
    private const string Changed = "changed";

    /// <summary>A subscription delivers the current value, then each change.</summary>
    /// <param name="beforeChange">Whether the observation asks for the value before a change.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Subscribe_DeliversCurrentValueThenChanges(bool beforeChange)
    {
        using var model = new KvoModel { Text = Initial };
        var values = new List<string>();

        using (Observe(model, distinct: false, beforeChange).Subscribe(new ListObserver(values)))
        {
            model.Text = Changed;
        }

        await Assert.That(Joined(values)).IsEqualTo(Joined([Initial, Changed]));
    }

    /// <summary>Distinct delivery skips a change to the value already delivered, and plain delivery does not.</summary>
    /// <param name="distinct">Whether equal values are suppressed.</param>
    /// <param name="expected">The number of values delivered.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(true, 1)]
    [Arguments(false, 2)]
    public async Task Subscribe_SameValue_IsSuppressedOnlyWhenDistinct(bool distinct, int expected)
    {
        using var model = new KvoModel { Text = Initial };
        var values = new List<string>();

        using (Observe(model, distinct, beforeChange: false).Subscribe(new ListObserver(values)))
        {
            model.Text = Initial;
        }

        await Assert.That(values.Count).IsEqualTo(expected);
    }

    /// <summary>
    /// Plain delivery to a subscription that stays open through every set delivers each value set, repeats and empty
    /// strings included.
    /// </summary>
    /// <param name="beforeChange">Whether the observation asks for the value before a change.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Subscribe_OpenThroughEverySet_DeliversEverySet(bool beforeChange)
    {
        string[] sets = ["a", "a", string.Empty, "ab", "ab", "ab", "b", "a", "b", "b", "a", string.Empty, "ab"];
        using var model = new KvoModel { Text = sets[0] };
        var values = new List<string>();

        using (Observe(model, distinct: false, beforeChange).Subscribe(new ListObserver(values)))
        {
            for (var i = 1; i < sets.Length; i++)
            {
                model.Text = sets[i];
            }
        }

        await Assert.That(values.Count).IsEqualTo(sets.Length);
        await Assert.That(Joined(values)).IsEqualTo(string.Join('|', sets));
    }

    /// <summary>Disposing removes the observer once, however many times it is disposed.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Dispose_StopsDeliveryAndIsIdempotent()
    {
        using var model = new KvoModel { Text = Initial };
        var values = new List<string>();
        var subscription = Observe(model, distinct: false, beforeChange: false).Subscribe(new ListObserver(values));

        subscription.Dispose();
        subscription.Dispose();
        model.Text = Changed;

        await Assert.That(Joined(values)).IsEqualTo(Initial);
    }

    /// <summary>A missing source, key path, getter or observer is rejected.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NullArguments_Throw()
    {
        using var model = new KvoModel();

        await Assert.That(static () => new KvoPropertyObservable<string>(null!, KvoModel.TextKey, ReadText, false, false)).ThrowsExactly<ArgumentNullException>();
        await Assert.That(() => new KvoPropertyObservable<string>(model, null!, ReadText, false, false)).ThrowsExactly<ArgumentNullException>();
        await Assert.That(() => new KvoPropertyObservable<string>(model, KvoModel.TextKey, null!, false, false)).ThrowsExactly<ArgumentNullException>();
        await Assert.That(() => Observe(model, false, false).Subscribe(null!)).ThrowsExactly<ArgumentNullException>();
    }

    /// <summary>Joins values into one string, so a sequence compares without reflection.</summary>
    /// <param name="values">The values.</param>
    /// <returns>The values separated by a character none of them holds.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Joined(List<string> values) => string.Join('|', values);

    /// <summary>Observes the model's text.</summary>
    /// <param name="model">The model.</param>
    /// <param name="distinct">Whether equal values are suppressed.</param>
    /// <param name="beforeChange">Whether the value before a change is reported.</param>
    /// <returns>The observation.</returns>
    private static KvoPropertyObservable<string> Observe(KvoModel model, bool distinct, bool beforeChange) =>
        new(model, KvoModel.TextKey, ReadText, distinct, beforeChange);

    /// <summary>Reads the model's text.</summary>
    /// <param name="source">The model.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string ReadText(NSObject source) => ((KvoModel)source).Text;

    /// <summary>Collects the values it receives.</summary>
    /// <param name="values">The list the values go into.</param>
    private sealed class ListObserver(List<string> values) : IObserver<string>
    {
        /// <inheritdoc/>
        public void OnCompleted()
        {
        }

        /// <inheritdoc/>
        public void OnError(Exception error) => throw error;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnNext(string value) => values.Add(value);
    }
}
