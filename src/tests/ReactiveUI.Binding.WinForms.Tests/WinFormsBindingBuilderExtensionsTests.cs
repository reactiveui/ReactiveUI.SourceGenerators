// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Splat;

namespace ReactiveUI.Binding.WinForms.Tests;

/// <summary>
/// Tests for the WinForms builder extensions. Compiled twice: once against ReactiveUI.Binding.WinForms and once,
/// under REACTIVE_SHIM, against ReactiveUI.Binding.Reactive.WinForms, so both leaves are exercised by the same
/// assertions.
/// </summary>
/// <remarks>
/// Each call goes through an explicit interface cast on purpose: the concrete builder implements both
/// interfaces and WithWinForms is offered on each, so a concrete-typed receiver would not pick one.
/// </remarks>
public class WinFormsBindingBuilderExtensionsTests
{
    /// <summary>Verifies that WithWinForms on the binding builder returns the same builder for chaining.</summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Test]
    public async Task WithWinForms_OnBindingBuilder_ReturnsTheSameBuilder()
    {
        var builder = new ReactiveUIBindingBuilder(new ModernDependencyResolver(), null);

        var result = ((IReactiveUIBindingBuilder)builder).WithWinForms();

        await Assert.That(result).IsSameReferenceAs(builder);
    }

    /// <summary>Verifies that WithWinForms on the app builder forwards to the binding builder overload.</summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Test]
    public async Task WithWinForms_OnAppBuilder_ReturnsTheSameBuilder()
    {
        var builder = new ReactiveUIBindingBuilder(new ModernDependencyResolver(), null);

        var result = ((IAppBuilder)builder).WithWinForms();

        await Assert.That(result).IsSameReferenceAs(builder);
    }

    /// <summary>Verifies that WithWinForms rejects a null builder rather than failing later.</summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Test]
    public async Task WithWinForms_NullBuilder_ThrowsArgumentNullException() =>
        await Assert.That(static () => ((IReactiveUIBindingBuilder)null!).WithWinForms())
            .ThrowsExactly<ArgumentNullException>();
}
