// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using Foundation;

#if REACTIVE_SHIM
namespace ReactiveUI.Binding.Reactive.Observables;
#else
namespace ReactiveUI.Binding.Observables;
#endif

/// <summary>One key-value observer registered on an object, removed when disposed.</summary>
/// <remarks>
/// Only the native calls live here. Delivery, distinct suppression and dispose-once come from
/// <see cref="CallbackPropertyObservable{TSource, TValue}"/>, which calls <see cref="Dispose"/> at most once.
/// </remarks>
internal sealed class KvoRegistration : IDisposable
{
    /// <summary>The object the observer is registered on.</summary>
    private readonly NSObject _source;

    /// <summary>The key path the observer is registered for.</summary>
    private readonly NSString _keyPath;

    /// <summary>The native observer.</summary>
    private readonly KvoCallbackObserver _observer;

    /// <summary>Keeps the native observer alive while it is registered.</summary>
    private readonly GCHandle _handle;

    /// <summary>Initializes a new instance of the <see cref="KvoRegistration"/> class and registers the observer.</summary>
    /// <param name="source">The object to observe.</param>
    /// <param name="keyPath">The key path to observe.</param>
    /// <param name="options">Which value the registration asks KVO to report.</param>
    /// <param name="callback">Runs on each change the registration reports.</param>
    public KvoRegistration(NSObject source, NSString keyPath, NSKeyValueObservingOptions options, Action callback)
    {
        _source = source;
        _keyPath = keyPath;
        _observer = new(callback);
        _handle = GCHandle.Alloc(_observer);
        source.AddObserver(_observer, keyPath, options, IntPtr.Zero);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _source.RemoveObserver(_observer, _keyPath);
        _handle.Free();
        _observer.Dispose();
    }
}
