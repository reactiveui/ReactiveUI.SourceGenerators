// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Expressions;
using Expr = System.Linq.Expressions.Expression;

namespace ReactiveUI.Binding.Tests.Expression;

/// <summary>Checks the agreement between reflected paths and compiled member accesses.</summary>
public partial class ReflectionTests
{
    /// <summary>A constant index at the end of a variable-depth path reads and writes only the requested leaf.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ReflectionPath_IndexedLeaf_MatchesCompiledAccess() =>
        Gen.Select(Gen.Int[1, 5], Gen.Int[-10, 10], Gen.Int[-10, 10], Gen.Int).SampleAsync(static async (length, row, column, value) =>
        {
            var root = new IndexedPathNode();
            var parameter = Expr.Parameter(typeof(IndexedPathNode), nameof(root));
            var owners = new List<IndexedPathNode> { root };
            Expr body = parameter;
            var names = new List<string>();
            for (var depth = 1; depth < length; depth++)
            {
                var child = new IndexedPathNode();
                owners[^1].Child = child;
                owners.Add(child);
                body = Expr.Property(body, nameof(IndexedPathNode.Child));
                names.Add(nameof(IndexedPathNode.Child));
            }

            var leaf = owners[^1];
            leaf[row, column] = value;
            var indexer = typeof(IndexedPathNode).GetProperty("Item");
            body = Expr.MakeIndex(body, indexer, [Expr.Constant(row), Expr.Constant(column)]);
            var read = Expr.Lambda<Func<IndexedPathNode, int>>(body, parameter).Compile();
            var rewritten = Reflection.Rewrite(Expr.Convert(body, typeof(object)));
            names.Add($"Item[{row},{column}]");
            var chain = rewritten.GetExpressionChain().ToArray();
            await Assert.That(chain.Length).IsEqualTo(length);
            await Assert.That(chain.Select(static member => member.GetMemberInfo()?.Name)
                .SequenceEqual(names.Take(length - 1).Append("Item"))).IsTrue();
            await Assert.That(Reflection.ExpressionToPropertyNames(rewritten)).IsEqualTo(string.Join('.', names));

            await AssertRootToLeaf(rewritten, chain, parameter);
            await Assert.That(Reflection.TryGetValueForPropertyChain<int>(out var actual, root, chain)).IsTrue();
            await Assert.That(actual).IsEqualTo(read(root));
            await Assert.That(Reflection.TryGetAllValuesForPropertyChain(out var changes, root, chain)).IsTrue();
            for (var index = 0; index < length - 1; index++)
            {
                await Assert.That(changes[index].Sender).IsSameReferenceAs(owners[index]);
                await Assert.That(changes[index].Value).IsSameReferenceAs(owners[index + 1]);
            }

            await Assert.That(changes[^1].Sender).IsSameReferenceAs(leaf);
            await Assert.That(changes[^1].Value).IsEqualTo(value);
            var replacement = ~value;
            await Assert.That(Reflection.TrySetValueToPropertyChain(root, chain, replacement)).IsTrue();
            await Assert.That(read(root)).IsEqualTo(replacement);
            await Assert.That(leaf[row, column + 1]).IsEqualTo(0);
            if (length > 1)
            {
                const int parentOffset = 2;
                var parent = owners[^parentOffset];
                await Assert.That(parent.Child).IsSameReferenceAs(leaf);
                parent.Child = null;
                await Assert.That(Reflection.TryGetValueForPropertyChain<int>(out _, root, chain)).IsFalse();
                await Assert.That(Reflection.TrySetValueToPropertyChain(root, chain, value, false)).IsFalse();
                await Assert.That(leaf[row, column]).IsEqualTo(replacement);
            }
        });

    /// <summary>Rewriting constant array reads and lengths preserves their compiled values.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Rewrite_ArrayReadsAndLengths_PreserveValues() =>
        Gen.Select(Gen.Int.Array[1, 16], Gen.Int[0, 15], Gen.Bool).SampleAsync(static async (values, position, readLength) =>
        {
            var parameter = Expr.Parameter(typeof(int[]), nameof(values));
            var body = readLength
                ? Expr.ArrayLength(parameter)
                : (Expr)Expr.ArrayIndex(parameter, Expr.Constant(position % values.Length));
            var original = Expr.Lambda<Func<int[], int>>(body, parameter).Compile();
            var rewritten = Reflection.Rewrite(body);
            var replacement = Expr.Lambda<Func<int[], int>>(rewritten, parameter).Compile();

            await Assert.That(replacement(values)).IsEqualTo(original(values));
            await Assert.That(rewritten.GetExpressionChain().Count()).IsEqualTo(1);
        });

    /// <summary>Walks the original tree from the leaf and compares its members to the rebased chain.</summary>
    /// <param name="body">The expression whose links still point to their parent expressions.</param>
    /// <param name="chain">The root-to-leaf chain with rebased links.</param>
    /// <param name="parameter">The graph's root parameter.</param>
    /// <returns>A task representing the asynchronous assertions.</returns>
    private static async Task AssertRootToLeaf(Expr body, Expr[] chain, Expr parameter)
    {
        var current = body;
        for (var index = chain.Length - 1; index >= 0; index--)
        {
            await Assert.That(current.GetMemberInfo()).IsEqualTo(chain[index].GetMemberInfo());
            current = await Assert.That(current.GetParent()).IsNotNull();
        }

        await Assert.That(current).IsSameReferenceAs(parameter);
    }

    /// <summary>A path node has a nullable next link and a grid of independent indexed leaf values.</summary>
    private sealed class IndexedPathNode
    {
        /// <summary>Stores the cells that have been written.</summary>
        private readonly Dictionary<(int Row, int Column), int> _cells = [];

        /// <summary>Gets or sets the next link.</summary>
        public IndexedPathNode? Child { get; set; }

        /// <summary>Reads or writes one grid cell without changing its neighbors.</summary>
        /// <param name="row">The index of the cell's row.</param>
        /// <param name="column">The index of the cell's column.</param>
        /// <returns>The stored value, or zero for an unwritten cell.</returns>
        public int this[int row, int column]
        {
            get => _cells.GetValueOrDefault((row, column));
            set => _cells[(row, column)] = value;
        }
    }
}
