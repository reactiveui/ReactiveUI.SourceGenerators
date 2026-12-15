// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Splat;

namespace ReactiveUI.Binding.Wpf.Tests;

/// <summary>
/// Tests for the WPF builder extensions. Compiled twice: once against ReactiveUI.Binding.Wpf and once, under
/// REACTIVE_SHIM, against ReactiveUI.Binding.Reactive.Wpf, so both leaves are exercised by the same assertions.
/// </summary>
/// <remarks>
/// Each call goes through an explicit interface cast on purpose: the concrete builder implements both
/// interfaces and WithWpf is offered on each, so a concrete-typed receiver would not pick one.
/// </remarks>
public class WpfBindingBuilderExtensionsTests
{
    /// <summary>Verifies that WithWpf on the binding builder returns the same builder for chaining.</summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Test]
    public async Task WithWpf_OnBindingBuilder_ReturnsTheSameBuilder()
    {
        var builder = new ReactiveUIBindingBuilder(new ModernDependencyResolver(), null);

        var result = ((IReactiveUIBindingBuilder)builder).WithWpf();

        await Assert.That(result).IsSameReferenceAs(builder);
    }

    /// <summary>Verifies that WithWpf on the app builder forwards to the binding builder overload.</summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Test]
    public async Task WithWpf_OnAppBuilder_ReturnsTheSameBuilder()
    {
        var builder = new ReactiveUIBindingBuilder(new ModernDependencyResolver(), null);

        var result = ((IAppBuilder)builder).WithWpf();

        await Assert.That(result).IsSameReferenceAs(builder);
    }

    /// <summary>Verifies that WithWpf rejects a null builder rather than failing later.</summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Test]
    public async Task WithWpf_NullBuilder_ThrowsArgumentNullException() =>
        await Assert.That(static () => ((IReactiveUIBindingBuilder)null!).WithWpf())
            .ThrowsExactly<ArgumentNullException>();
}
