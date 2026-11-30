// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.Interactions;

/// <summary>Model checks for the interaction context's single output slot.</summary>
public partial class InteractionContextTests
{
    /// <summary>Only the first write is accepted, even when its value is null or the next write supplies the same value.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_SetOutput_AcceptsOnlyTheFirstWrite() =>
        Gen.Select(Gen.Int, Gen.OneOf(null, string.Empty, "value"), Gen.OneOf(null, string.Empty, "value"))
            .SampleAsync(static async (input, first, second) =>
            {
                var context = new InteractionContext<int, string?>(input);
                await Assert.That(context.Input).IsEqualTo(input);
                await Assert.That(context.IsHandled).IsFalse();
                await Assert.That(context.GetOutput).Throws<InvalidOperationException>();

                context.SetOutput(first);
                await Assert.That(context.IsHandled).IsTrue();
                await Assert.That(() => context.SetOutput(second)).Throws<InvalidOperationException>();
                await Assert.That(context.GetOutput()).IsEqualTo(first);
            });
}
