// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Tests.TestModels;

namespace ReactiveUI.Binding.Tests.Mixins;

/// <summary>Checks when explicitly triggered and one-way bindings propagate edits.</summary>
public partial class TriggerUpdateUnsafeBindingTests
{
    /// <summary>Identifies which side is edited, or when the view update signal fires.</summary>
    private enum Edit
    {
        /// <summary>An external model write.</summary>
        Model = 0,

        /// <summary>An external view write.</summary>
        View = 1,

        /// <summary>A view-to-model trigger.</summary>
        Signal = 2,
    }

    /// <summary>The model takes the latest view edit only on a trigger, while model edits update the view directly.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BindUnsafe_ViewEditsAndTriggers_FollowCurrentViewValue() =>
        Gen.Select(Gen.Enum<Edit>(), Gen.Bool).Array[1, 32].SampleAsync(static async steps =>
        {
            var model = new DispatchStubViewModel { Caption = ModelValue };
            var view = new DispatchStubView { Caption = ViewValue };
            using var signal = new System.Reactive.Subjects.Subject<int>();
            using var binding = view.BindUnsafe(model, static item => item.Caption, static item => item.Caption, signal);
            var expectedModel = ModelValue;
            var expectedView = ModelValue;
            await Assert.That(view.Caption).IsEqualTo(expectedView);

            foreach (var (edit, alternate) in steps)
            {
                var text = alternate ? EditedValue : ViewValue;
                switch (edit)
                {
                    case Edit.Model:
                    {
                        // Reassigning the same value produces no model notification.
                        if (expectedModel != text)
                        {
                            expectedView = text;
                        }

                        expectedModel = text;
                        model.Caption = text;
                        break;
                    }

                    case Edit.View:
                    {
                        expectedView = text;
                        view.Caption = text;
                        break;
                    }

                    default:
                    {
                        expectedModel = expectedView;
                        signal.OnNext(0);
                        break;
                    }
                }

                await Assert.That(view.Caption).IsEqualTo(expectedView);
                await Assert.That(model.Caption).IsEqualTo(expectedModel);
            }
        });

    /// <summary>One-way binding projects model changes without sending view edits back.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task OneWayBindUnsafe_InterleavedEdits_OnlyProjectModelChanges() =>
        Gen.Select(Gen.Bool, Gen.Bool).Array[1, 32].SampleAsync(static async steps =>
        {
            var model = new DispatchStubViewModel { Caption = ModelValue };
            var view = new DispatchStubView { Caption = ViewValue };
            using var binding = view.OneWayBindUnsafe(model, static item => item.Caption, static item => item.Caption, Quote);
            var expectedModel = ModelValue;
            var expectedView = Quote(ModelValue);
            await Assert.That(view.Caption).IsEqualTo(expectedView);

            foreach (var (fromModel, alternate) in steps)
            {
                var text = alternate ? EditedValue : ViewValue;
                if (fromModel)
                {
                    if (expectedModel != text)
                    {
                        expectedView = Quote(text);
                    }

                    expectedModel = text;
                    model.Caption = text;
                }
                else
                {
                    expectedView = text;
                    view.Caption = text;
                }

                await Assert.That(model.Caption).IsEqualTo(expectedModel);
                await Assert.That(view.Caption).IsEqualTo(expectedView);
            }
        });

    /// <summary>A rejected conversion leaves the other side unchanged and does not interrupt later updates.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BindUnsafe_ViewSignalWithInvalidInput_RecoversAtNextValidInput() =>
        Gen.Int[1, 100].Array[1, 16].SampleAsync(static async values =>
        {
            var model = new AmountViewModel();
            var view = new AmountView { ViewModel = model };
            using var signal = new System.Reactive.Subjects.Subject<int>();
            using var binding = view.BindUnsafe(model, static item => item.Amount, static item => item.Text, signal);

            foreach (var value in values)
            {
                var last = model.Amount;
                view.Text = "not an amount";
                signal.OnNext(0);
                await Assert.That(model.Amount).IsEqualTo(last);

                view.Text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                signal.OnNext(0);
                await Assert.That(model.Amount).IsEqualTo(value);
            }
        });

    /// <summary>Marks text projected from the model to the view.</summary>
    /// <param name="text">The model text.</param>
    /// <returns>The marked text.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static string Quote(string text) => $"[{text}]";
}
