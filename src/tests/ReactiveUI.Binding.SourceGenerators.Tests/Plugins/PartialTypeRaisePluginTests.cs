// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using ReactiveUI.Binding.SourceGenerators.Plugins.PropertyRaise;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Plugins;

/// <summary>Checks when an accessor can be added to a partial type to raise its notifications.</summary>
public class PartialTypeRaisePluginTests
{
    /// <summary>Stand-in types, one per reason the plugin can decline.</summary>
    private const string Source = """
        using System.ComponentModel;

        namespace Partial
        {
            public partial class Raises : INotifyPropertyChanged
            {
                public event PropertyChangedEventHandler PropertyChanged;
            }

            public partial class Silent { }

            public class NotPartial : INotifyPropertyChanged
            {
                public event PropertyChangedEventHandler PropertyChanged;
            }

            public partial struct PartialStruct : INotifyPropertyChanged
            {
                public event PropertyChangedEventHandler PropertyChanged;
            }
        }
        """;

    /// <summary>The stand-in compilation.</summary>
    private static readonly Compilation Compilation = TestHelper.CreateCompilation(Source);

    /// <summary>A partial class with a field-like event gets the accessor.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_PartialClassWithEvent_ReturnsTheMechanism()
    {
        var info = new PartialTypeRaisePlugin().Select(Type("Partial.Raises"), Compilation);

        await Assert.That(info).IsNotNull();
        await Assert.That(info!.Mechanism).IsEqualTo(PartialTypeRaisePlugin.MechanismName);
    }

    /// <summary>A type that raises nothing, a non-partial class, a struct and a type from metadata get nothing.</summary>
    /// <param name="metadataName">The type.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("Partial.Silent")]
    [Arguments("Partial.NotPartial")]
    [Arguments("Partial.PartialStruct")]
    [Arguments("System.Collections.ObjectModel.ObservableCollection`1")]
    public async Task Select_NoAccessorPossible_ReturnsNull(string metadataName) =>
        await Assert.That(new PartialTypeRaisePlugin().Select(Type(metadataName), Compilation)).IsNull();

    /// <summary>Gets a type from the stand-in compilation.</summary>
    /// <param name="metadataName">The metadata name.</param>
    /// <returns>The type.</returns>
    private static INamedTypeSymbol Type(string metadataName) => Compilation.GetTypeByMetadataName(metadataName)!;
}
