// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using ReactiveUI.Binding.SourceGenerators.Plugins.SetMethod;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Plugins;

/// <summary>Checks when a binding may fill a WinForms control collection directly.</summary>
public class WinFormsCollectionSymbolsTests
{
    /// <summary>The layout owner property every stand-in collection exposes.</summary>
    private const string OwnerProperty = "Owner";

    /// <summary>The suffix that marks a target as an array of the named type.</summary>
    private const string ArraySuffix = "[]";

    /// <summary>The collection type name a well-formed stand-in has.</summary>
    private const string GoodCollection = "Stand.Good";

    /// <summary>Stand-in WinForms controls and collections, one per way the contract can fail.</summary>
    private const string Source = """
        using System.Collections.Generic;

        namespace System.Windows.Forms
        {
            public class Control { }
            public class Button : Control { }
        }

        namespace Stand
        {
            using System.Windows.Forms;

            public class Layout { public void SuspendLayout() { } public void ResumeLayout() { } }
            public class NoSuspend { public void ResumeLayout() { } }
            public class NoResume { public void SuspendLayout() { } public static void ResumeLayout() { } }
            public class Good { public Layout Owner { get; } public void Clear() { } public void AddRange(Control[] controls) { } }
            public class DerivedGood : Good { }
            public class OwnerMethod { public Layout Owner() => null; }
            public class StaticOwner { public static Layout Owner { get; } }
            public class PrivateOwner { private Layout Owner { get; } }
            public class ArrayOwner { public Layout[] Owner { get; } }
            public class OwnerNoSuspend { public NoSuspend Owner { get; } }
            public class OwnerNoResume { public NoResume Owner { get; } }
            public class NoClear { public Layout Owner { get; } public void Clear(int keep) { } public void AddRange(Control[] controls) { } }
            public class BadAddRange
            {
                public Layout Owner { get; }
                public void Clear() { }
                public void AddRange(int[] values) { }
                public void AddRange(Control control) { }
                public static void AddRange(Control[] controls, int count) { }
            }

            public class Sources
            {
                public List<Button> Buttons;
                public Button[] ButtonArray;
                public List<int> Numbers;
                public List<Control> Controls;
                public List<System.IDisposable> Disposables;
                public object Anything;
            }
        }
        """;

    /// <summary>The stand-in compilation.</summary>
    private static readonly Compilation Compilation = TestHelper.CreateCompilation(Source);

    /// <summary>A collection has the contract only with a public layout owner, both layout calls, Clear and a control-array AddRange.</summary>
    /// <param name="collection">The collection type.</param>
    /// <param name="valid">Whether direct mutation is supported.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(GoodCollection, true)]
    [Arguments("Stand.DerivedGood", true)]
    [Arguments("Stand.OwnerMethod", false)]
    [Arguments("Stand.StaticOwner", false)]
    [Arguments("Stand.PrivateOwner", false)]
    [Arguments("Stand.ArrayOwner", false)]
    [Arguments("Stand.OwnerNoSuspend", false)]
    [Arguments("Stand.OwnerNoResume", false)]
    [Arguments("Stand.NoClear", false)]
    [Arguments("Stand.BadAddRange", false)]
    [Arguments("Stand.Layout", false)]
    public async Task HasCollectionContract_NeedsEveryOperation(string collection, bool valid) =>
        await Assert.That(WinFormsCollectionSymbols.HasCollectionContract(Type(collection), OwnerProperty)).IsEqualTo(valid);

    /// <summary>The source must be a sequence of a type derived from a control.</summary>
    /// <param name="sourceField">The stand-in field whose type is the source.</param>
    /// <param name="accepted">Whether the setter applies.</param>
    /// <param name="isArray">Whether the setter is told the source is an array.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("Buttons", true, false)]
    [Arguments("ButtonArray", true, true)]
    [Arguments("Numbers", false, false)]
    [Arguments("Controls", false, false)]
    [Arguments("Disposables", false, false)]
    [Arguments("Anything", false, false)]
    public async Task Select_NeedsASequenceOfDerivedControls(string sourceField, bool accepted, bool isArray)
    {
        var info = WinFormsCollectionSymbols.Select(SourceType(sourceField), Type(GoodCollection), GoodCollection, OwnerProperty);

        await Assert.That(info is not null).IsEqualTo(accepted);
        await Assert.That(info?.SourceIsArray ?? false).IsEqualTo(isArray);
    }

    /// <summary>The target must be the named collection type, and that type must have the contract.</summary>
    /// <param name="target">The target type, or an array of it when it ends in <c>[]</c>.</param>
    /// <param name="collectionName">The native collection name the plugin requires.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("Stand.Good[]", GoodCollection)]
    [Arguments(GoodCollection, "Stand.Other")]
    [Arguments("Stand.NoClear", "Stand.NoClear")]
    public async Task Select_WrongTarget_ReturnsNull(string target, string collectionName)
    {
        ITypeSymbol targetType = target.EndsWith(ArraySuffix, StringComparison.Ordinal)
            ? Compilation.CreateArrayTypeSymbol(Type(target[..^ArraySuffix.Length]))
            : Type(target);

        await Assert.That(WinFormsCollectionSymbols.Select(SourceType("Buttons"), targetType, collectionName, OwnerProperty)).IsNull();
    }

    /// <summary>The registry needs both a source and a target.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Registry_MissingSide_ReturnsNull()
    {
        await Assert.That(SetMethodPluginRegistry.Select(null, Type(GoodCollection))).IsNull();
        await Assert.That(SetMethodPluginRegistry.Select(SourceType("Buttons"), null)).IsNull();
    }

    /// <summary>Gets the type of a field on the stand-in source holder.</summary>
    /// <param name="field">The field name.</param>
    /// <returns>The field's type.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ITypeSymbol SourceType(string field) => ((IFieldSymbol)Type("Stand.Sources").GetMembers(field)[0]).Type;

    /// <summary>Gets a type from the stand-in compilation.</summary>
    /// <param name="metadataName">The metadata name.</param>
    /// <returns>The type.</returns>
    private static INamedTypeSymbol Type(string metadataName) => Compilation.GetTypeByMetadataName(metadataName)!;
}
