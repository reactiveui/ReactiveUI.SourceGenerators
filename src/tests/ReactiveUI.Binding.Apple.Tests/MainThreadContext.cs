// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace ReactiveUI.Binding.Apple.Tests;

/// <summary>Keeps the test app's asynchronous entry point free to continue on a macOS head.</summary>
internal static class MainThreadContext
{
    /// <summary>Removes the main thread's synchronization context before the entry point runs.</summary>
    [ModuleInitializer]
    internal static void Clear()
    {
        // From .NET 11 the macOS runtime installs AppKit's context on the main thread before Main. The test entry point
        // blocks that thread until the run ends, so a continuation posted back to the context never runs.
        SynchronizationContext.SetSynchronizationContext(null);
    }
}
