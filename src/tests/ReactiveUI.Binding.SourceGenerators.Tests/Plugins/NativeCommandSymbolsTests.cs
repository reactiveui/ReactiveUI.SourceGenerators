// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using ReactiveUI.Binding.SourceGenerators.Models;
using ReactiveUI.Binding.SourceGenerators.Plugins.CommandBinding;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Plugins;

/// <summary>Checks the native event route a command binds through.</summary>
public class NativeCommandSymbolsTests
{
    /// <summary>The event the stand-in controls raise.</summary>
    private const string TappedEvent = "Tapped";

    /// <summary>Stand-ins for native controls, with and without a writable enabled flag.</summary>
    private const string Source = """
        namespace Native
        {
            public class PlainControl
            {
                public event System.EventHandler Tapped;
            }

            public class ToggleControl : PlainControl
            {
                public bool Enabled { get; set; }
            }
        }
        """;

    /// <summary>A control with the event and a writable enabled flag has a route.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Event_EventAndEnabledFlag_ReturnsTheRoute()
    {
        var route = NativeCommandSymbols.Event(Control("Native.ToggleControl"), NativeCommandKind.UIKitEvent, TappedEvent);

        await Assert.That(route).IsNotNull();
        await Assert.That(route!.EventName).IsEqualTo(TappedEvent);
        await Assert.That(route.HasEnabled).IsTrue();
    }

    /// <summary>A control with the event but no enabled flag has no route.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Event_NoEnabledFlag_ReturnsNull() =>
        await Assert.That(NativeCommandSymbols.Event(Control("Native.PlainControl"), NativeCommandKind.UIKitEvent, TappedEvent)).IsNull();

    /// <summary>A control without the event has no route.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Event_NoEvent_ReturnsNull() =>
        await Assert.That(NativeCommandSymbols.Event(Control("Native.ToggleControl"), NativeCommandKind.UIKitEvent, "Pressed")).IsNull();

    /// <summary>Gets a stand-in control.</summary>
    /// <param name="metadataName">The control's metadata name.</param>
    /// <returns>The control's symbol.</returns>
    private static INamedTypeSymbol Control(string metadataName) =>
        TestHelper.CreateCompilation(Source).GetTypeByMetadataName(metadataName)!;
}
