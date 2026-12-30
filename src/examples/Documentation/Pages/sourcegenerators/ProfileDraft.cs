// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.Serialization;
using ReactiveUI.SourceGenerators;

namespace ReactiveUI.Binding.Documentation.SourceGenerators;

/// <summary>Edits a profile and publishes the reviewed name.</summary>
[DataContract]
[AutoPersist]
[System.Diagnostics.DebuggerDisplay("Draft = {FullName}, Reviewed = {Reviewed}")]
public partial class ProfileDraft : ProfileViewModel
{
    /// <summary>The given name saved with the draft.</summary>
    [Reactive(nameof(FullName))]
    [DataMember]
    private string _firstName = string.Empty;

    /// <summary>The family name saved with the draft.</summary>
    [Reactive(nameof(FullName))]
    [property: DataMember]
    private string _lastName = string.Empty;

    /// <summary>Reviewers assigned when editing starts.</summary>
    [ReactiveCollection]
    private ObservableCollection<string> _reviewers = [];

    /// <summary>Gets the status before a publishing service supplies updates.</summary>
    [ObservableAsProperty(InitialValueMember = nameof(DraftStatus))]
    public partial string Status { get; }

    /// <summary>Gets the name shown in the draft preview.</summary>
    public string FullName => $"{FirstName} {LastName}".Trim();

    /// <summary>Gets or sets a value indicating whether a reviewer approved the draft.</summary>
    [Reactive]
    public partial bool Reviewed { get; set; }

    /// <summary>Gets the initial publishing status.</summary>
    private static string DraftStatus => "Pending review";

    /// <summary>Returns the name the reviewer approved.</summary>
    /// <param name="cancellationToken">Cancels publication.</param>
    /// <returns>The published name.</returns>
    [ReactiveCommand(Name = "Publish", CanExecute = nameof(Reviewed), AwaitValueTask = true)]
    private ValueTask<string> PublishAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(FullName);
    }
}
