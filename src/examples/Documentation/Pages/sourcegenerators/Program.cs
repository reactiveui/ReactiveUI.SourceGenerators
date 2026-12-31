// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.Documentation.SourceGenerators;
using ReactiveUI.Builder;
using ReactiveUI.Primitives.Concurrency;

// A console app has no dispatcher. Install the save subscription before applying the first edit.
_ = RxAppBuilder.CreateReactiveUIBuilder().WithMainThreadScheduler(Sequencer.Immediate).WithCoreServices().BuildApp();

SourceGeneratorsExamples.ObserveAPropertyWrittenFromAField();

SourceGeneratorsExamples.ObserveAClassMarkedIReactiveObject();

SourceGeneratorsExamples.BindAPropertyWrittenFromAField();

SourceGeneratorsExamples.BindAButtonToAGeneratedCommand();

SourceGeneratorsExamples.ObserveFromGeneratedCode();

SourceGeneratorsExamples.TrackReviewCollections();

RegisterViewExamples.FindRegisteredViews();

ProfileEditingExamples.RoundTripContact();

ProfileEditingExamples.ReviewDraft();

using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));

await ProfileEditingExamples.SaveProfileEditsAsync(timeout.Token);

await ProfileEditingExamples.PublishReviewedDraftAsync(timeout.Token);
