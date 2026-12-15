// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks the view model each form of <c>[IViewFor]</c> reports at run time.</summary>
public sealed class IViewForAttributeTests
{
    /// <summary>The named form reports the text it was given.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task NamedForm_ReportsItsText() =>
        await Assert.That(new IViewForAttribute("App.MainViewModel").ViewModelType).IsEqualTo("App.MainViewModel");

    /// <summary>The generic form reports its type argument.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task GenericForm_ReportsItsTypeArgument() =>
        await Assert.That(new IViewForAttribute<IViewForAttributeTests>().ViewModelType).IsEqualTo(typeof(IViewForAttributeTests));
}
