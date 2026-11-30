// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Tests.TestExecutors;
using TUnit.Core.Executors;

namespace ReactiveUI.Binding.Tests.Fallback;

/// <summary>Checks runtime observation against the values reachable through the source graph.</summary>
public partial class RuntimeObservationFallbackTests
{
    /// <summary>The maximum number of members in a path.</summary>
    private const int MaxPathLength = 5;

    /// <summary>The length of a path through one child.</summary>
    private const int PathWithOneChild = 2;

    /// <summary>The length of a path through two children.</summary>
    private const int PathWithTwoChildren = 3;

    /// <summary>The length of a path through three children.</summary>
    private const int PathWithThreeChildren = 4;

    /// <summary>A path with missing or replaced parents emits only distinct reachable values and unhooks on disposal.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [NotInParallel]
    [TestExecutor<BindingBuilderTestExecutor>]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task WhenAnyValueUnsafe_DeepGraphMutations_FollowReachableLeaf() =>
        Gen.Select(Gen.Int[1, MaxPathLength], Gen.Select(Gen.Int[0, MaxPathLength - 1], Gen.Bool, Gen.Int[-1, 1], Gen.Bool).Array[1, 32])
        .SampleAsync(static async (length, steps) =>
        {
            var levels = new ChainNode[length][];
            for (var level = length - 1; level >= 0; level--)
            {
                var child = level + 1 < length ? levels[level + 1][0] : null;
                levels[level] = [new() { Child = child }, new()];
            }

            var root = levels[0][0];
            var expected = new List<int>();
            var actual = new List<int>();
            using (root.WhenAnyValueUnsafe(Path(length)).Subscribe(actual.Add))
            {
                RecordReachableLeaf(root, length, expected);
                foreach (var (position, alternate, value, replaceChild) in steps)
                {
                    var depth = position % length;
                    var node = levels[depth][alternate ? 1 : 0];
                    if (replaceChild && depth + 1 < length)
                    {
                        node.Child = value < 0 ? null : levels[depth + 1][value];
                    }
                    else
                    {
                        node.Value = value;
                    }

                    RecordReachableLeaf(root, length, expected);
                }
            }

            foreach (var level in levels)
            {
                foreach (var node in level)
                {
                    node.Value++;
                    node.Child = null;
                    await Assert.That(node.HandlerCount).IsEqualTo(0);
                }
            }

            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Combining paths waits for both initial values and uses the last known leaf while its chain is broken.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [NotInParallel]
    [TestExecutor<BindingBuilderTestExecutor>]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task WhenAnyValueUnsafe_MissingChainInCombination_MatchesLatestKnownValues() =>
        Gen.Select(Gen.Bool, Gen.Int[-2, 2]).Array[1, 32].SampleAsync(static async steps =>
        {
            var root = new ChainNode();
            var child = new ChainNode();
            var expected = new List<(int, int)>();
            var actual = new List<(int, int)>();
            using var subscription = root.WhenAnyValueUnsafe(static node => node.Value, static node => node.Child!.Value)
                .Subscribe(values => actual.Add((values.Property1, values.Property2)));
            await Assert.That(actual).IsEmpty();

            root.Child = child;
            var lastChild = child.Value;
            expected.Add((root.Value, lastChild));

            foreach (var (mutateRoot, value) in steps)
            {
                if (mutateRoot)
                {
                    if (root.Value != value)
                    {
                        expected.Add((value, lastChild));
                    }

                    root.Value = value;
                }
                else
                {
                    root.Child = null;
                    child.Value = value;
                    if (value >= 0)
                    {
                        root.Child = child;
                        if (lastChild != value)
                        {
                            expected.Add((root.Value, value));
                            lastChild = value;
                        }
                    }
                }
            }

            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Selects the leaf expression for one of the supported path lengths.</summary>
    /// <param name="length">The number of members including the value.</param>
    /// <returns>The expression passed to runtime observation.</returns>
    private static Expression<Func<ChainNode, int>> Path(int length) => length switch
    {
        1 => static node => node.Value,
        PathWithOneChild => static node => node.Child!.Value,
        PathWithTwoChildren => static node => node.Child!.Child!.Value,
        PathWithThreeChildren => static node => node.Child!.Child!.Child!.Value,
        _ => static node => node.Child!.Child!.Child!.Child!.Value
    };

    /// <summary>Adds the current leaf if it is reachable and differs from the last recorded value.</summary>
    /// <param name="root">The node that owns the observed chain.</param>
    /// <param name="length">The number of members including the value.</param>
    /// <param name="expected">The expected ordered emission trace.</param>
    private static void RecordReachableLeaf(ChainNode root, int length, List<int> expected)
    {
        var node = (ChainNode?)root;
        for (var depth = 1; depth < length; depth++)
        {
            node = node?.Child;
        }

        if (node is not null && (expected.Count == 0 || expected[^1] != node.Value))
        {
            expected.Add(node.Value);
        }
    }

    /// <summary>A notifying node with separately mutable link and leaf members.</summary>
    private sealed class ChainNode : System.ComponentModel.INotifyPropertyChanged
    {
        /// <inheritdoc/>
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        /// <summary>Gets the number of active change handlers.</summary>
        public int HandlerCount => PropertyChanged?.GetInvocationList().Length ?? 0;

        /// <summary>Gets or sets the next node, which can be absent.</summary>
        public ChainNode? Child
        {
            get => field;
            set
            {
                if (field == value)
                {
                    return;
                }

                field = value;
                RaisePropertyChanged();
            }
        }

        /// <summary>Gets or sets the value at this level.</summary>
        public int Value
        {
            get => field;
            set
            {
                if (field == value)
                {
                    return;
                }

                field = value;
                RaisePropertyChanged();
            }
        }

        /// <summary>Notifies listeners after a property changes.</summary>
        /// <param name="name">The name of the changed property.</param>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private void RaisePropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string name = "") => PropertyChanged?.Invoke(this, new(name));
    }
}
