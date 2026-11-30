// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Binding.Tests.Mixins;

/// <summary>Checks that explicit converter bindings settle after edits from either side.</summary>
public partial class QueuedTwoWayBindingSettlingTests
{
    /// <summary>Valid edits converge with a bounded number of writes in each direction.</summary>
    /// <param name="kind">The receiver of the converter overload.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(NumericBindingKind.ModelFirstConverters)]
    [Arguments(NumericBindingKind.ViewFirstConverters)]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Bind_WithInterleavedEdits_SettlesWithBoundedWrites(NumericBindingKind kind) =>
        Gen.Select(Gen.Bool, Gen.Int[-10, 10]).Array[1, 32].SampleAsync(
        async steps =>
        {
            const int maximumWritesPerSide = 2;
            var (model, view, sequencer, connection) = ConnectAmounts(kind);
            using (connection)
            {
                await Assert.That(sequencer.RunUntilIdle(PassLimit)).IsNotEqualTo(-1);
                foreach (var (fromModel, value) in steps)
                {
                    var modelWrites = model.Writes;
                    var viewWrites = view.Writes;
                    if (fromModel)
                    {
                        model.Amount = value;
                    }
                    else
                    {
                        view.Text = FormatAmount(value);
                    }

                    await Assert.That(sequencer.RunUntilIdle(PassLimit)).IsNotEqualTo(-1);
                    await Assert.That(model.Amount).IsEqualTo(value);
                    await Assert.That(view.Text).IsEqualTo(FormatAmount(value));
                    await Assert.That(model.Writes - modelWrites).IsLessThanOrEqualTo(maximumWritesPerSide);
                    await Assert.That(view.Writes - viewWrites).IsLessThanOrEqualTo(maximumWritesPerSide);
                }
            }

            var lastView = view.Text;
            model.Amount++;
            _ = sequencer.RunUntilIdle(PassLimit);
            await Assert.That(view.Text).IsEqualTo(lastView);

            var lastModel = model.Amount;
            view.Text = FormatAmount(lastModel + 1);
            _ = sequencer.RunUntilIdle(PassLimit);
            await Assert.That(model.Amount).IsEqualTo(lastModel);
        },
        threads: 1);
}
