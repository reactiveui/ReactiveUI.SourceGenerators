// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Windows.Input;
using CsCheck;

namespace ReactiveUI.Binding.Apple.Tests;

/// <summary>Model checks for which parameters an AppKit action runs.</summary>
public partial class AppKitCommandTargetTests
{
    /// <summary>The longest generated script.</summary>
    private const int MaxSteps = 32;

    /// <summary>Each action runs the command with the parameter read at that moment, only when the command accepts it.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Actions_RunTheAcceptedParametersInOrder() =>
        Gen.Select(Gen.Bool, Gen.Int[0, 100]).Array[0, MaxSteps].SampleAsync(
            static async steps =>
            {
                var command = new SwitchableCommand();
                object? parameter = null;
                using var target = new AppKitCommandTarget(command, () => parameter);
                var expected = new List<object?>();

                foreach (var (allowed, value) in steps)
                {
                    command.Allowed = allowed;
                    parameter = value;
                    if (allowed)
                    {
                        expected.Add(value);
                    }

                    target.Execute(target);
                }

                await Assert.That(string.Join(',', command.Executed)).IsEqualTo(string.Join(',', expected));
            });

    /// <summary>A command whose answer to <see cref="ICommand.CanExecute"/> can change and which records every run.</summary>
    private sealed class SwitchableCommand : ICommand
    {
        /// <inheritdoc/>
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        /// <summary>Gets or sets a value indicating whether the command accepts a parameter.</summary>
        public bool Allowed { get; set; }

        /// <summary>Gets the parameters the command ran with, in order.</summary>
        public List<object?> Executed { get; } = [];

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CanExecute(object? parameter) => Allowed;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Execute(object? parameter) => Executed.Add(parameter);
    }
}
