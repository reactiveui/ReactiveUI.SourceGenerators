// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Windows.Input;
using CsCheck;
using ReactiveUI.Binding.CommandBinding;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.CommandBinding;

/// <summary>Model checks for which command runs which values.</summary>
public partial class CommandInvokerTests
{
    /// <summary>The commands a script can switch between.</summary>
    private const int CommandCount = 3;

    /// <summary>The longest generated script.</summary>
    private const int MaxSteps = 32;

    /// <summary>The largest value a script offers.</summary>
    private const int MaxValue = 20;

    /// <summary>A fixed command runs exactly the values it accepts, in order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_FixedCommand_RunsTheAcceptedValuesInOrder() =>
        Gen.Select(Gen.Int[0, MaxValue], Gen.Int[0, MaxValue].Array[0, MaxSteps]).SampleAsync(
            static async (threshold, values) =>
            {
                var command = new ThresholdCommand(threshold);
                var source = new Subject<int>();
                using var invocation = CommandInvoker.Invoke(source, command);

                foreach (var value in values)
                {
                    source.OnNext(value);
                }

                await Assert.That(command.Executed).IsEquivalentTo(values.Where(value => value >= threshold), TUnit.Assertions.Enums.CollectionOrdering.Matching);
            });

    /// <summary>
    /// With commands that change over time, each value runs on the command produced last, when that command accepts
    /// it; a null command, or none yet, drops the value; switching commands runs nothing.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_ObservedCommand_MatchesTheLatchModel() =>
        Gen.Select(Gen.Bool, Gen.Int[-1, CommandCount - 1], Gen.Int[0, MaxValue]).Array[0, MaxSteps].SampleAsync(
            static async steps =>
            {
                var commands = new ThresholdCommand[CommandCount];
                var expected = new List<int>[CommandCount];
                for (var i = 0; i < CommandCount; i++)
                {
                    commands[i] = new(i * (MaxValue / CommandCount));
                    expected[i] = [];
                }

                var commandSource = new Subject<ICommand?>();
                var values = new Subject<int>();
                using var invocation = CommandInvoker.Invoke(values, commandSource);
                var current = -1;
                foreach (var (isSwitch, index, value) in steps)
                {
                    if (isSwitch)
                    {
                        current = index;
                        commandSource.OnNext(index < 0 ? null : commands[index]);
                        continue;
                    }

                    if (current >= 0 && value >= commands[current].Threshold)
                    {
                        expected[current].Add(value);
                    }

                    values.OnNext(value);
                }

                for (var i = 0; i < CommandCount; i++)
                {
                    await Assert.That(commands[i].Executed).IsEquivalentTo(expected[i], TUnit.Assertions.Enums.CollectionOrdering.Matching);
                }
            });

    /// <summary>A command that accepts values at or above a threshold and records each one it runs.</summary>
    /// <param name="threshold">The smallest value the command accepts.</param>
    private sealed class ThresholdCommand(int threshold) : ICommand
    {
        /// <inheritdoc/>
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        /// <summary>Gets the smallest value the command accepts.</summary>
        public int Threshold => threshold;

        /// <summary>Gets the values the command ran with, in order.</summary>
        public List<int> Executed { get; } = [];

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CanExecute(object? parameter) => (int)parameter! >= threshold;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Execute(object? parameter) => Executed.Add((int)parameter!);
    }
}
