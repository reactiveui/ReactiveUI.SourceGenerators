// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Concurrency;
using ReactiveUI.Primitives.Signals;

namespace ReactiveUI.Binding.Tests.Bindings;

/// <summary>
/// Every <c>ToPropertyUnsafe</c> overload backs the property with the source's value. The selector overloads use a
/// model that raises only after-change notifications, and the name overloads one that raises both, so the factory
/// overloads run with and without a before-change raiser.
/// </summary>
public sealed partial class ToPropertyUnsafeTests
{
    /// <summary>The value the converting selector test delivers.</summary>
    private const int Delivered = 3;

    /// <summary>Gets a null scheduler: notifications are raised on the producing thread.</summary>
    private static ISequencer? NoScheduler => null;

    /// <summary>Every selector overload delivers the source's value.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SelectorOverloads_DeliverTheSourceValue()
    {
        var model = new PublicArgsModel();
        var source = Signal.Return<string?>(First);
        ObservableAsPropertyHelper<string?>[] helpers =
        [
            source.ToPropertyUnsafe(model, static x => x.Name),
            source.ToPropertyUnsafe(model, static x => x.Name, true),
            source.ToPropertyUnsafe(model, static x => x.Name, NoScheduler),
            source.ToPropertyUnsafe(model, static x => x.Name, true, NoScheduler),
            source.ToPropertyUnsafe(model, static x => x.Name, Initial),
            source.ToPropertyUnsafe(model, static x => x.Name, Initial, NoScheduler),
            source.ToPropertyUnsafe(model, static x => x.Name, Initial, true),
            source.ToPropertyUnsafe(model, static x => x.Name, Initial, true, NoScheduler),
            source.ToPropertyUnsafe(model, static x => x.Name, static () => Initial),
            source.ToPropertyUnsafe(model, static x => x.Name, static () => Initial, NoScheduler),
            source.ToPropertyUnsafe(model, static x => x.Name, static () => Initial, true),
            source.ToPropertyUnsafe(model, static x => x.Name, static () => Initial, true, NoScheduler),
        ];

        await AssertDelivered(helpers);
    }

    /// <summary>Every selector overload with an <c>out</c> helper delivers the source's value through it.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SelectorOutOverloads_DeliverTheSourceValue()
    {
        var model = new PublicArgsModel();
        var source = Signal.Return<string?>(First);
        var helpers = new ObservableAsPropertyHelper<string?>[9];
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[0]);
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[1], true);
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[2], true, NoScheduler);
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[3], Initial);
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[4], Initial, true);
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[5], Initial, true, NoScheduler);
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[6], static () => Initial);
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[7], static () => Initial, true);
        _ = source.ToPropertyUnsafe(model, static x => x.Name, out helpers[8], static () => Initial, true, NoScheduler);

        await AssertDelivered(helpers);
    }

    /// <summary>A name overload rejects a missing or blank property name.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NameOverloads_RejectMissingOrBlankNames()
    {
        var model = new DerivedEventModel();
        var source = Signal.Return<string?>(First);

        await Assert.That(() => source.ToPropertyUnsafe(model, (string)null!)).ThrowsExactly<ArgumentNullException>();
        await Assert.That(() => source.ToPropertyUnsafe(model, " ")).ThrowsExactly<ArgumentException>();
    }

    /// <summary>Every name overload delivers the source's value.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NameOverloads_DeliverTheSourceValue()
    {
        var model = new DerivedEventModel();
        var source = Signal.Return<string?>(First);
        ObservableAsPropertyHelper<string?>[] helpers =
        [
            source.ToPropertyUnsafe(model, PropertyName, Initial),
            source.ToPropertyUnsafe(model, PropertyName, Initial, NoScheduler),
            source.ToPropertyUnsafe(model, PropertyName, Initial, true),
            source.ToPropertyUnsafe(model, PropertyName, Initial, true, NoScheduler),
            source.ToPropertyUnsafe(model, PropertyName),
            source.ToPropertyUnsafe(model, PropertyName, true),
            source.ToPropertyUnsafe(model, PropertyName, NoScheduler),
            source.ToPropertyUnsafe(model, PropertyName, true, NoScheduler),
            source.ToPropertyUnsafe(model, PropertyName, static () => Initial),
            source.ToPropertyUnsafe(model, PropertyName, static () => Initial, true),
            source.ToPropertyUnsafe(model, PropertyName, static () => Initial, true, NoScheduler),
        ];

        await AssertDelivered(helpers);
    }

    /// <summary>Every name overload with an <c>out</c> helper delivers the source's value through it.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NameOutOverloads_DeliverTheSourceValue()
    {
        var model = new DerivedEventModel();
        var source = Signal.Return<string?>(First);
        var helpers = new ObservableAsPropertyHelper<string?>[6];
        _ = source.ToPropertyUnsafe(model, PropertyName, out helpers[0]);
        _ = source.ToPropertyUnsafe(model, PropertyName, out helpers[1], true);
        _ = source.ToPropertyUnsafe(model, PropertyName, out helpers[2], true, NoScheduler);
        _ = source.ToPropertyUnsafe(model, PropertyName, out helpers[3], static () => Initial);
        _ = source.ToPropertyUnsafe(model, PropertyName, out helpers[4], static () => Initial, true);
        _ = source.ToPropertyUnsafe(model, PropertyName, out helpers[5], static () => Initial, true, NoScheduler);

        await AssertDelivered(helpers);
    }

    /// <summary>A selector that converts the property to another type still names the property.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ConvertingSelector_NamesTheProperty()
    {
        var model = new CountModel();
        var helper = Signal.Return<object?>(Delivered).ToPropertyUnsafe(model, static x => (object?)x.Count);

        await Assert.That(helper.Value).IsEqualTo(Delivered);
        await Assert.That(model.Raised).Contains(nameof(CountModel.Count));
    }

    /// <summary>A selector whose body is an operator other than a conversion names no property.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NegatingSelector_Throws()
    {
        var model = new CountModel();

        await Assert.That(() => Signal.Return(1).ToPropertyUnsafe(model, static x => -x.Count)).ThrowsExactly<ArgumentException>();
    }

    /// <summary>A selector that reads a constant names no property.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ConstantSelector_Throws()
    {
        var model = new CountModel();

        await Assert.That(() => Signal.Return(1).ToPropertyUnsafe(model, static _ => 1)).ThrowsExactly<ArgumentException>();
    }

    /// <summary>Checks that every helper holds the source's value.</summary>
    /// <param name="helpers">The helpers.</param>
    /// <returns>A task representing the asynchronous check.</returns>
    private static async Task AssertDelivered(ObservableAsPropertyHelper<string?>[] helpers)
    {
        for (var index = 0; index < helpers.Length; index++)
        {
            await Assert.That(helpers[index].Value).IsEqualTo(First);
        }
    }

    /// <summary>A model with an integer property and a raise method that takes a name.</summary>
    public sealed class CountModel
    {
        /// <summary>Gets the names raised.</summary>
        public List<string> Raised { get; } = [];

        /// <summary>Gets the property value.</summary>
        public int Count => 0;

        /// <summary>Records a raised notification.</summary>
        /// <param name="propertyName">The property name.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RaisePropertyChanged(string propertyName) => Raised.Add(propertyName);
    }
}
