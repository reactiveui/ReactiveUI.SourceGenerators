// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using ReactiveUI.Binding.SourceGenerators.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>Checks the native command members generated code may write to or attach through.</summary>
public class NativeCommandMembersTests
{
    /// <summary>Stand-ins for a native control hierarchy.</summary>
    private const string Source = """
        namespace UIKit
        {
            public enum UIControlEvent { TouchUpInside }
        }

        namespace Native
        {
            public class BaseControl
            {
                public void AddTarget(System.EventHandler handler, UIKit.UIControlEvent events) { }
            }

            public class Control : BaseControl
            {
                public void AddTarget(int unrelated) { }
                public void RemoveTarget(System.EventHandler handler, int events) { }
                public event System.EventHandler Clicked;
                public static bool Shared { get; set; }
                public bool ReadOnly => true;
                public bool Locked { get; private set; }
                public bool Enabled { get; set; }
                public int Count { get; set; }
                public UIKit.UIControlEvent Mode { get; set; }
            }
        }
        """;

    /// <summary>A member is writable when it is a public, settable instance property of exactly the named type.</summary>
    /// <param name="member">The member name.</param>
    /// <param name="propertyType">The native property type.</param>
    /// <param name="writable">Whether generated code may assign it.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("Clicked", "bool", false)]
    [Arguments("Shared", "bool", false)]
    [Arguments("ReadOnly", "bool", false)]
    [Arguments("Locked", "bool", false)]
    [Arguments("Enabled", "bool", true)]
    [Arguments("Count", "bool", false)]
    [Arguments("Mode", "UIKit.UIControlEvent", true)]
    [Arguments("Mode", "UIKit.UIControlState", false)]
    [Arguments("Missing", "bool", false)]
    public async Task HasWritableProperty_NeedsAPublicInstanceSetterOfTheNamedType(string member, string propertyType, bool writable) =>
        await Assert.That(NativeCommandMembers.HasWritableProperty(Control(), member, propertyType)).IsEqualTo(writable);

    /// <summary>The target overload is found on a base type, past an unrelated overload of the same name.</summary>
    /// <param name="method">The native method name.</param>
    /// <param name="found">Whether the delegate-based overload exists.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("AddTarget", true)]
    [Arguments("RemoveTarget", false)]
    [Arguments("Missing", false)]
    public async Task HasTargetMethod_SearchesTheBaseChain(string method, bool found) =>
        await Assert.That(NativeCommandMembers.HasTargetMethod(Control(), method)).IsEqualTo(found);

    /// <summary>Gets the stand-in control.</summary>
    /// <returns>The control's symbol.</returns>
    private static INamedTypeSymbol Control() =>
        TestHelper.CreateCompilation(Source).GetTypeByMetadataName("Native.Control")!;
}
