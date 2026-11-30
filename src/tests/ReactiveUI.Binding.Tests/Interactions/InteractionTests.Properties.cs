// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using TUnit.Assertions.Enums;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.Interactions;

/// <summary>Model checks for interaction handler lifetimes and ordering.</summary>
public partial class InteractionTests
{
    /// <summary>The reusable handlers in a generated script.</summary>
    private const int HandlerCount = 4;

    /// <summary>The longest generated script.</summary>
    private const int MaxOperations = 24;

    /// <summary>Disposing a registration removes the earliest matching delegate once. Handle walks the remaining handlers newest first.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Handle_MatchesHandlerRegistrationModel() =>
        Gen.Select(Gen.Bool, Gen.Int[0, MaxOperations - 1]).Array[1, MaxOperations]
            .SampleAsync(CheckRegistrationScriptAsync);

    /// <summary>A handler can edit the next call's registrations without changing the current call's snapshot.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Handle_HandlerEditsApplyToTheNextCall() =>
        Gen.Select(Gen.Int, Gen.Int, Gen.Int).SampleAsync(static async (input, initial, replacement) =>
        {
            var interaction = new Interaction<int, int>();
            var calls = new List<string>();
            var removed = interaction.RegisterHandler(context =>
            {
                calls.Add("initial");
                context.SetOutput(initial);
            });
            IDisposable? added = null;
            using var edit = interaction.RegisterHandler(_ =>
            {
                calls.Add("edit");
                removed.Dispose();
                added = interaction.RegisterHandler(context =>
                {
                    calls.Add("replacement");
                    context.SetOutput(replacement);
                });
            });

            try
            {
                await Assert.That(await interaction.Handle(input)).IsEqualTo(initial);
                await Assert.That(await interaction.Handle(input)).IsEqualTo(replacement);
                await Assert.That(calls).IsEquivalentTo(["edit", "initial", "replacement"], CollectionOrdering.Matching);
            }
            finally
            {
                added?.Dispose();
            }
        });

    /// <summary>Every subscription runs the handlers once and no handler runs before the first subscription.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_WhenHandled_IsCold() =>
        Gen.Select(Gen.Int, Gen.Int[1, MaxOperations]).SampleAsync(static async (input, subscriptions) =>
        {
            var interaction = new Interaction<int, int>();
            var calls = 0;
            using var registration = interaction.RegisterHandler(context =>
            {
                calls++;
                context.SetOutput(context.Input ^ calls);
            });
            var question = interaction.WhenHandled(input);
            await Assert.That(calls).IsEqualTo(0);

            for (var i = 1; i <= subscriptions; i++)
            {
                var observer = new CompletionObserver<int>();
                using var subscription = question.Subscribe(observer);
                await Assert.That(await observer.Completion).IsEqualTo(input ^ i);
                await Assert.That(calls).IsEqualTo(i);
            }
        });

    /// <summary>Replays registrations and disposals, checking the output and observed handler order after each operation.</summary>
    /// <param name="operations">The registration and disposal script.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    private static async Task CheckRegistrationScriptAsync((bool Register, int Index)[] operations)
    {
        var interaction = new Interaction<int, int>();
        var actualCalls = new List<int>();
        var handlers = Enumerable.Range(0, HandlerCount).Select(id => MakeHandler(id, actualCalls)).ToArray();
        var tokens = new List<(IDisposable Token, int Id, bool Disposed)>();
        var active = new List<int>();
        try
        {
            for (var i = 0; i < operations.Length; i++)
            {
                var (register, index) = operations[i];
                if (register || tokens.Count == 0)
                {
                    var id = index % handlers.Length;
                    tokens.Add((interaction.RegisterHandler(handlers[id]), id, false));
                    active.Add(id);
                }
                else
                {
                    var tokenIndex = index % tokens.Count;
                    var (token, id, disposed) = tokens[tokenIndex];
                    token.Dispose();
                    if (!disposed)
                    {
                        _ = active.Remove(id);
                        tokens[tokenIndex] = (token, id, true);
                    }
                }

                await CheckHandleAsync(interaction, i % HandlerCount, active, actualCalls);
            }
        }
        finally
        {
            foreach (var (token, _, _) in tokens)
            {
                token.Dispose();
            }
        }
    }

    /// <summary>Compares the real call with the reverse of the active list, stopping if a handler accepts the input.</summary>
    /// <param name="interaction">The interaction with the scripted handlers.</param>
    /// <param name="input">The only handler ID that accepts this call.</param>
    /// <param name="active">Handler IDs in registration order.</param>
    /// <param name="actualCalls">The shared log the handlers write to.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    private static async Task CheckHandleAsync(Interaction<int, int> interaction, int input, List<int> active, List<int> actualCalls)
    {
        var expectedCalls = new List<int>();
        foreach (var handlerId in Enumerable.Reverse(active))
        {
            expectedCalls.Add(handlerId);
            if (handlerId == input)
            {
                break;
            }
        }

        actualCalls.Clear();
        if (active.Contains(input))
        {
            await Assert.That(await interaction.Handle(input)).IsEqualTo(~input);
        }
        else
        {
            var error = await Assert.That(() => interaction.Handle(input)).Throws<UnhandledInteractionException<int, int>>();
            await Assert.That(error?.Input).IsEqualTo(input);
            await Assert.That(error?.Interaction).IsSameReferenceAs(interaction);
        }

        await Assert.That(actualCalls).IsEquivalentTo(expectedCalls, CollectionOrdering.Matching);
    }

    /// <summary>Returns a handler that logs its call and accepts only its own ID as input.</summary>
    /// <param name="id">The handler's ID.</param>
    /// <param name="calls">The log to append to when invoked.</param>
    /// <returns>The handler to register.</returns>
    private static Func<IInteractionContext<int, int>, Task> MakeHandler(int id, List<int> calls) =>
        context =>
        {
            calls.Add(id);
            if (context.Input == id)
            {
                context.SetOutput(~id);
            }

            return Task.CompletedTask;
        };
}
