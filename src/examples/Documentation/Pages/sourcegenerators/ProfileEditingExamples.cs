// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows.Input;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace ReactiveUI.Binding.Documentation.SourceGenerators;

/// <summary>Exercises edits that cross the boundary between generators.</summary>
public static class ProfileEditingExamples
{
    /// <summary>Serializes a partial property observed in the same project as the JSON context.</summary>
    public static void RoundTripContact()
    {
        Contact contact = new();
        List<string?> names = [];
        using IDisposable observed = contact.WhenChanged(static person => person.Name).Subscribe(names.Add);
        contact.Name = "Ada";
        contact.Name = "Ada";

        string json = JsonSerializer.Serialize(contact, ContactJsonContext.Default.Contact);
        Contact? restored = JsonSerializer.Deserialize(json, ContactJsonContext.Default.Contact);
        if (names is not [null, "Ada"] || restored?.Name != contact.Name || !json.Contains("\"display_name\"", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The reactive property and JSON did not agree on the contact's name.");
        }

        Console.WriteLine(json);
    }

    /// <summary>Changes each persisted field independently and observes the derived name twice.</summary>
    /// <param name="cancellationToken">Cancels the wait for a save.</param>
    /// <returns>A task that completes after both saves.</returns>
    public static async Task SaveProfileEditsAsync(CancellationToken cancellationToken)
    {
        ProfileDraft draft = new();
        List<string> preview = [];
        List<string> heading = [];
        using IDisposable first = draft.WhenChanged(static model => model.FullName).Subscribe(preview.Add);
        using IDisposable second = draft.WhenChanged(static profile => profile.FullName).Subscribe(heading.Add);

        await SaveEditAsync(draft, static profile => profile.FirstName = "Ada", cancellationToken);
        draft.FirstName = "Ada";
        await SaveEditAsync(draft, static profile => profile.LastName = "Lovelace", cancellationToken);

        if (preview is not ["", "Ada", "Ada Lovelace"] || !heading.SequenceEqual(preview))
        {
            throw new InvalidOperationException("Both subscriptions should see each change to the full name once.");
        }

        Console.WriteLine(draft.FullName);
    }

    /// <summary>Publishes a reviewed draft using the command's explicit name and awaited result.</summary>
    /// <param name="cancellationToken">Cancels the wait for a publication.</param>
    /// <returns>A task that completes when the command publishes the reviewed name.</returns>
    public static async Task PublishReviewedDraftAsync(CancellationToken cancellationToken)
    {
        ProfileDraft draft = new() { FirstName = "Grace", LastName = "Hopper" };
        using ReactiveCommand<RxVoid, string> command = draft.Publish;
        ICommand publish = command;
        if (draft.Status != "Pending review" || publish.CanExecute(null))
        {
            throw new InvalidOperationException("An unreviewed draft must stay pending.");
        }

        using IDisposable approved = draft.WhenChanged(static model => model.Reviewed)
            .Subscribe(static value => Console.WriteLine($"Reviewed = {value}"));
        draft.Reviewed = true;
        if (!publish.CanExecute(null))
        {
            throw new InvalidOperationException("The reviewed draft should be ready to publish.");
        }

        TaskCompletionSource<string> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable publishing = command.Execute().Subscribe(result.SetResult);
        string published = await result.Task.WaitAsync(cancellationToken);
        if (published != draft.FullName)
        {
            throw new InvalidOperationException("The command should produce the published name.");
        }

        Console.WriteLine(published);
    }

    /// <summary>Checks the initial collection and the more specific view for a draft held as an object.</summary>
    public static void ReviewDraft()
    {
        ProfileDraft draft = new();
        DefaultViewLocator locator = new();
        if (locator.ResolveView((object)draft, null) is not DraftView || locator.ResolveView((object)new ProfileViewModel(), null) is not ProfileView)
        {
            throw new InvalidOperationException("The draft and the profile need their own views.");
        }

        List<int> sizes = [];

        // The collection reference stays the same during an edit. Observe each notification on the draft.
        using IDisposable subscription = draft.Changed.Subscribe(change =>
        {
            if (change.PropertyName == nameof(ProfileDraft.Reviewers))
            {
                sizes.Add(draft.Reviewers.Count);
            }
        });
        ObservableCollection<string> initial = draft.Reviewers;
        initial.Add("Ada");
        draft.Reviewers = initial;
        draft.Reviewers = [];
        initial.Clear();
        draft.Reviewers.Add("Grace");
        if (sizes is not [1, 0, 1])
        {
            throw new InvalidOperationException("Only the active reviewers should notify the view.");
        }

        Console.WriteLine(draft.Reviewers[0]);
    }

    /// <summary>Waits for a save triggered by a single edit to a data member.</summary>
    /// <param name="draft">The profile being edited.</param>
    /// <param name="edit">The change to persist.</param>
    /// <param name="cancellationToken">Cancels the wait for persistence.</param>
    /// <returns>A task that completes when the updated draft is saved.</returns>
    private static async Task SaveEditAsync(ProfileDraft draft, Action<ProfileDraft> edit, CancellationToken cancellationToken)
    {
        TaskCompletionSource saved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable persistence = draft.AutoPersist(
            _ =>
            {
                saved.SetResult();
                return Signal.Emit(RxVoid.Default);
            },
            ProfileDraft.AutoPersistMetadata,
            TimeSpan.Zero);

        edit(draft);
        await saved.Task.WaitAsync(cancellationToken);
    }
}
