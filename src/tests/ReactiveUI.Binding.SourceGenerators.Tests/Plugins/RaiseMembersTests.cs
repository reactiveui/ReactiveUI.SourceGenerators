// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using ReactiveUI.Binding.SourceGenerators.Models;
using ReactiveUI.Binding.SourceGenerators.Plugins.PropertyRaise;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Plugins;

/// <summary>Checks which raise methods and events generated code can call to raise a type's notifications.</summary>
public class RaiseMembersTests
{
    /// <summary>The after-change raise method name the stand-ins use most.</summary>
    private const string RaiseChanged = "RaisePropertyChanged";

    /// <summary>The event-args overload name the stand-ins use.</summary>
    private const string OnChanged = "OnPropertyChanged";

    /// <summary>Stand-in types, one per shape a raise member can take.</summary>
    private const string Source = """
        using System.ComponentModel;

        namespace Raise
        {
            public abstract class Events
            {
                public event PropertyChangedEventHandler PropertyChanged;
                public static event PropertyChangedEventHandler StaticChanged;
                public abstract event PropertyChangedEventHandler AbstractChanged;
                public event PropertyChangedEventHandler CustomChanged { add { } remove { } }
                public event System.EventHandler OtherChanged;
            }

            public class StaticRaise { public static void RaisePropertyChanged(string name) { } }
            public class GenericRaise { public void RaisePropertyChanged<T>(string name) { } }
            public class NoParameters { public void RaisePropertyChanged() { } }
            public class RefParameter { public void RaisePropertyChanged(ref string name) { } }
            public class RequiredSecond { public void RaisePropertyChanged(string name, int extra) { } }
            public class OptionalSecond { public void RaisePropertyChanged(string name, int extra = 0) { } }
            public class ArgsRaise { public void OnPropertyChanged(PropertyChangedEventArgs args) { } }
            public class TwoNames
            {
                public void RaisePropertyChanged(string name) { }
                public void OnPropertyChanged(string name) { }
            }

            public class HiddenBase { private void RaisePropertyChanged(string name) { } }
            public class HiddenDerived : HiddenBase { }
            public class ArgsBase { public void OnPropertyChanged(PropertyChangedEventArgs args) { } }
            public class NameOverArgs : ArgsBase { public void RaisePropertyChanged(string name) { } }
            public class ChangingRaise { public void RaisePropertyChanging(string name) { } }
        }
        """;

    /// <summary>The stand-in compilation.</summary>
    private static readonly Compilation Compilation = TestHelper.CreateCompilation(Source);

    /// <summary>Only a non-static, non-abstract field-like event of the handler type can be invoked.</summary>
    /// <param name="name">The event name.</param>
    /// <param name="found">Whether generated code can invoke it.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("PropertyChanged", true)]
    [Arguments("StaticChanged", false)]
    [Arguments("AbstractChanged", false)]
    [Arguments("CustomChanged", false)]
    [Arguments("OtherChanged", false)]
    [Arguments("Missing", false)]
    public async Task FindFieldLikeEvent_NeedsAnInvokableEventOfTheHandlerType(string name, bool found)
    {
        var call = RaiseMembers.FindFieldLikeEvent(Type("Raise.Events"), name, Type("System.ComponentModel.PropertyChangedEventHandler"));

        await Assert.That(call.HasValue).IsEqualTo(found);
    }

    /// <summary>A compilation without the handler type has no event to invoke.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task FindFieldLikeEvent_NoHandlerType_ReturnsNull() =>
        await Assert.That(RaiseMembers.FindFieldLikeEvent(Type("Raise.Events"), "PropertyChanged", null).HasValue).IsFalse();

    /// <summary>A raise method must be an accessible, non-generic instance method callable with one plain argument.</summary>
    /// <param name="typeName">The stand-in type.</param>
    /// <param name="member">The method found, or null when there is none.</param>
    /// <param name="byArgs">Whether the method found takes event args.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("Raise.StaticRaise", null, false)]
    [Arguments("Raise.GenericRaise", null, false)]
    [Arguments("Raise.NoParameters", null, false)]
    [Arguments("Raise.RefParameter", null, false)]
    [Arguments("Raise.RequiredSecond", null, false)]
    [Arguments("Raise.OptionalSecond", RaiseChanged, false)]
    [Arguments("Raise.ArgsRaise", OnChanged, true)]
    [Arguments("Raise.TwoNames", RaiseChanged, false)]
    [Arguments("Raise.HiddenDerived", null, false)]
    [Arguments("Raise.NameOverArgs", OnChanged, true)]
    public async Task FindMethod_PrefersEventArgsAcrossTheHierarchy(string typeName, string? member, bool byArgs)
    {
        var call = FindChanged(typeName, Type("System.ComponentModel.PropertyChangedEventArgs"));

        await Assert.That(call?.Member).IsEqualTo(member);
        await Assert.That(call?.Argument == PropertyRaiseArgumentKind.EventArgs).IsEqualTo(byArgs);
    }

    /// <summary>Without an event-args type, an event-args overload cannot be used and no name overload exists.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task FindMethod_NoEventArgsType_SkipsEventArgsOverloads() =>
        await Assert.That(FindChanged("Raise.ArgsRaise", null).HasValue).IsFalse();

    /// <summary>A before-change search looks for the before-change names.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task FindMethod_Changing_FindsTheChangingRaiseMethod()
    {
        var call = RaiseMembers.FindMethod(Type("Raise.ChangingRaise"), true, null, Compilation.Assembly, Compilation);

        await Assert.That(call?.Member).IsEqualTo("RaisePropertyChanging");
    }

    /// <summary>Finds an after-change raise method callable from the consumer assembly.</summary>
    /// <param name="typeName">The stand-in type.</param>
    /// <param name="eventArgsType">The event-args type, or null when the compilation has none.</param>
    /// <returns>The call, or null.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static PropertyRaiseCall? FindChanged(string typeName, INamedTypeSymbol? eventArgsType) =>
        RaiseMembers.FindMethod(Type(typeName), false, eventArgsType, Compilation.Assembly, Compilation);

    /// <summary>Gets a type from the stand-in compilation.</summary>
    /// <param name="metadataName">The metadata name.</param>
    /// <returns>The type.</returns>
    private static INamedTypeSymbol Type(string metadataName) => Compilation.GetTypeByMetadataName(metadataName)!;
}
