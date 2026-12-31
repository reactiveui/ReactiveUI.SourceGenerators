// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Helpers;

/// <summary>Decides which view answers each view model and contract of one assembly.</summary>
/// <remarks>
/// A view marked <c>[RegisterView]</c> is also registered by ReactiveUI.SourceGenerators, so the choice here matches
/// that generator's: a marked view beats an unmarked one, and of two marked views the last by type name wins, as the
/// last registration does in Splat. Of two unmarked views the first declared wins.
/// </remarks>
internal static class ViewRegistrationPlan
{
    /// <summary>Expands the views found into one entry for each view model and contract that has a view.</summary>
    /// <param name="found">The views, interface registrations first.</param>
    /// <returns>The entries, in the order their views were found.</returns>
    internal static List<ViewRegistrationInfo> Create(ViewRegistrationInfo[] found)
    {
        var candidates = new List<ViewRegistrationInfo>(found.Length);
        var marked = new Dictionary<ViewRegistrationKey, int>();
        for (var i = 0; i < found.Length; i++)
        {
            AddClaims(found[i], candidates, marked);
        }

        var claimed = new HashSet<ViewRegistrationKey>();
        var result = new List<ViewRegistrationInfo>(candidates.Count);
        for (var i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            var key = new ViewRegistrationKey(candidate.ViewModelFullyQualifiedName, candidate.Contract);
            var wins = marked.TryGetValue(key, out var winner) ? winner == i : !claimed.Contains(key);
            if (wins && claimed.Add(key))
            {
                result.Add(candidate);
            }
        }

        // A marked view that names only contracts still answers its own view model when no view claims it.
        for (var i = 0; i < found.Length; i++)
        {
            var view = found[i];
            if (!view.Marked.IsEmpty && !view.IsExcluded && claimed.Add(new(view.ViewModelFullyQualifiedName, view.Contract)))
            {
                result.Add(view);
            }
        }

        return result;
    }

    /// <summary>Lists what this assembly registers, for a project that references it to check its own views against.</summary>
    /// <param name="found">The views, interface registrations first.</param>
    /// <returns>Each view model, contract and view once, in a stable order.</returns>
    /// <remarks>
    /// A view marked <c>[RegisterView]</c> is listed under what that attribute names. <c>[RegisterView]</c> is not kept in
    /// the compiled assembly, so this list is the only record of its contract.
    /// </remarks>
    internal static List<string> Describe(ViewRegistrationInfo[] found)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>(found.Length);
        for (var i = 0; i < found.Length; i++)
        {
            var view = found[i];
            var declared = view.Marked.AsSpan();
            for (var j = 0; j < declared.Length; j++)
            {
                Add(declared[j].ViewModelFullyQualifiedName, view.ViewFullyQualifiedName, declared[j].Contract);
            }

            if (declared.IsEmpty || AnswersOwnContract(view))
            {
                Add(view.ViewModelFullyQualifiedName, view.ViewFullyQualifiedName, view.Contract);
            }
        }

        return result;

        void Add(string viewModel, string viewName, string? contract)
        {
            var entry = ViewRegistrationRecord.Format(viewModel, viewName, contract);
            if (seen.Add(entry))
            {
                result.Add(entry);
            }
        }
    }

    /// <summary>Checks whether a marked view also answers its <c>[ViewContract]</c>, which is this generator's own attribute.</summary>
    /// <param name="view">The view.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static bool AnswersOwnContract(ViewRegistrationInfo view) => !view.IsExcluded && view.Contract is not null;

    /// <summary>Adds what one view claims.</summary>
    /// <param name="view">The view.</param>
    /// <param name="candidates">The claims so far.</param>
    /// <param name="marked">For each key a marked view claims, the index of the winning claim.</param>
    private static void AddClaims(ViewRegistrationInfo view, List<ViewRegistrationInfo> candidates, Dictionary<ViewRegistrationKey, int> marked)
    {
        if (view.Marked.IsEmpty)
        {
            candidates.Add(view);
            return;
        }

        // [ExcludeFromViewRegistration] does not stop [RegisterView], whose own lookup answers with the view.
        var declared = view.Marked.AsSpan();
        var repeatsViewContract = !AnswersOwnContract(view);
        for (var i = 0; i < declared.Length; i++)
        {
            var registration = declared[i];
            repeatsViewContract |= registration.ViewModelFullyQualifiedName == view.ViewModelFullyQualifiedName
                && registration.Contract == view.Contract;
            AddMarked(
                view with
                {
                    ViewModelFullyQualifiedName = registration.ViewModelFullyQualifiedName,
                    Contract = registration.Contract,
                    IsSingleInstance = view.IsSingleInstance || registration.IsSingleton,
                    IsDeclaredByAttribute = view.IsDeclaredByAttribute || !registration.ViewImplementsInterface,
                    Specificity = registration.Specificity,
                },
                candidates,
                marked);
        }

        if (!repeatsViewContract)
        {
            AddMarked(view, candidates, marked);
        }
    }

    /// <summary>Adds a marked view's claim and makes it the winner when its type name sorts last.</summary>
    /// <param name="claim">The claim.</param>
    /// <param name="candidates">The claims so far.</param>
    /// <param name="marked">For each key a marked view claims, the index of the winning claim.</param>
    private static void AddMarked(ViewRegistrationInfo claim, List<ViewRegistrationInfo> candidates, Dictionary<ViewRegistrationKey, int> marked)
    {
        var key = new ViewRegistrationKey(claim.ViewModelFullyQualifiedName, claim.Contract);
        if (!marked.TryGetValue(key, out var current)
            || string.CompareOrdinal(candidates[current].ViewFullyQualifiedName, claim.ViewFullyQualifiedName) <= 0)
        {
            marked[key] = candidates.Count;
        }

        candidates.Add(claim);
    }
}
