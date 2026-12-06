// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using Foundation;

#if REACTIVE_SHIM
namespace ReactiveUI.Binding.Reactive.Observables;
#else
namespace ReactiveUI.Binding.Observables;
#endif

/// <summary>Observes an Apple object's property through key-value observing.</summary>
/// <typeparam name="T">The type of the property value.</typeparam>
/// <remarks>
/// <para>
/// Each subscription registers its own observer for the key path and delivers the current value straight away. The
/// sequence never completes. Disposing a subscription removes the observer once, however many times it is disposed.
/// </para>
/// <para>
/// Delivery comes from <see cref="CallbackPropertyObservable{TSource, TValue}"/>, the same type every other native
/// mechanism uses, wired to a <see cref="KvoRegistration"/>.
/// </para>
/// </remarks>
[DebuggerDisplay("KvoPropertyObservable: KvoProperty: {_keyPath}")]
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class KvoPropertyObservable<T> : IObservable<T>
{
    /// <summary>The key path of the observed property.</summary>
    private readonly string _keyPath;

    /// <summary>The observation every subscription goes through.</summary>
    private readonly CallbackPropertyObservable<NSObject, T> _observable;

    /// <summary>Initializes a new instance of the <see cref="KvoPropertyObservable{T}"/> class.</summary>
    /// <param name="source">The object whose property is observed.</param>
    /// <param name="keyPath">The key path of the observed property.</param>
    /// <param name="getter">Reads the property from the source.</param>
    /// <param name="distinct">Whether a value equal to the last one delivered is suppressed.</param>
    /// <param name="beforeChange">Whether the observation reports the value before a change rather than after it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/>, <paramref name="keyPath"/> or <paramref name="getter"/> is <see langword="null"/>.</exception>
    public KvoPropertyObservable(NSObject source, string keyPath, Func<NSObject, T> getter, bool distinct, bool beforeChange)
    {
        ArgumentExceptionHelper.ThrowIfNull(source);
        ArgumentExceptionHelper.ThrowIfNull(keyPath);

        _keyPath = keyPath;
        var key = (NSString)keyPath;
        var options = beforeChange ? NSKeyValueObservingOptions.Old : NSKeyValueObservingOptions.New;
        _observable = new(source, (target, callback) => new KvoRegistration(target, key, options, callback), getter, distinct);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="observer"/> is <see langword="null"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IDisposable Subscribe(IObserver<T> observer) => _observable.Subscribe(observer);
}
