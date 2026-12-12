// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Windows.Input;
using AppKit;

namespace ReactiveUI.Binding.Apple.Tests;

/// <summary>Tests for <see cref="AppKitCommandTarget"/>.</summary>
public partial class AppKitCommandTargetTests
{
    /// <summary>The parameter the target hands the command.</summary>
    private const string Parameter = "parameter";

    /// <summary>The action runs the command with the current parameter only when the command accepts it.</summary>
    /// <param name="canExecute">Whether the command accepts the parameter.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Execute_RunsTheCommandOnlyWhenAllowed(bool canExecute)
    {
        var command = new FixedCommand(canExecute);
        using var target = new AppKitCommandTarget(command, static () => Parameter);

        target.Execute(target);

        await Assert.That(command.Executed).IsEqualTo(canExecute ? Parameter : null);
        await Assert.That(target.IsEnabled).IsEqualTo(canExecute);
    }

    /// <summary>A menu item reports what <see cref="AppKitCommandTarget.IsEnabled"/> holds.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ValidateMenuItem_ReportsIsEnabled()
    {
        NSApplication.CheckForIllegalCrossThreadCalls = false;
        using var target = new AppKitCommandTarget(new FixedCommand(true), static () => null);
        using var item = new NSMenuItem();

        target.IsEnabled = false;

        await Assert.That(target.ValidateMenuItem(item)).IsFalse();
    }

    /// <summary>A missing command or parameter reader is rejected.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NullArguments_Throw()
    {
        await Assert.That(static () => new AppKitCommandTarget(null!, static () => null)).ThrowsExactly<ArgumentNullException>();
        await Assert.That(static () => new AppKitCommandTarget(new FixedCommand(true), null!)).ThrowsExactly<ArgumentNullException>();
    }

    /// <summary>A command whose answer to <see cref="ICommand.CanExecute"/> is fixed and which records what it ran with.</summary>
    /// <param name="canExecute">The answer to every <see cref="ICommand.CanExecute"/> call.</param>
    private sealed class FixedCommand(bool canExecute) : ICommand
    {
        /// <inheritdoc/>
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        /// <summary>Gets the parameter the command last ran with.</summary>
        public object? Executed { get; private set; }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CanExecute(object? parameter) => canExecute;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Execute(object? parameter) => Executed = parameter;
    }
}
