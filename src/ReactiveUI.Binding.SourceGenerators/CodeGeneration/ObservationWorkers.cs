// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.CodeGeneration;

/// <summary>Shares observation bodies within one source, result and selector signature during emission.</summary>
/// <typeparam name="TGroup">The overload's group of calls.</typeparam>
/// <typeparam name="TInvocation">The call-site model for this API.</typeparam>
/// <param name="group">The invocations sharing the overload.</param>
/// <param name="includeLocation">Whether the API names its workers using the first call's location.</param>
internal sealed class ObservationWorkers<TGroup, TInvocation>(TGroup group, bool includeLocation = false)
    where TInvocation : IObservationCallSite
{
    /// <summary>Resolved paths include nullability, member kinds, casts and notification mechanisms.</summary>
    private readonly Dictionary<(EquatableArray<EquatableArray<PropertyPathSegment>> Paths, GenericResult Result, bool Before), string> _suffixes = [];

    /// <summary>Gets the invocations sharing this overload.</summary>
    internal TGroup Group { get; } = group;

    /// <summary>Gets the observations reached by dispatch, in first-use order.</summary>
    internal List<(TInvocation Invocation, string Suffix)> Bodies { get; } = [];

    /// <summary>Names each implementation from its first use, independently of later parameter names and locations.</summary>
    /// <param name="invocation">The call being dispatched.</param>
    /// <returns>The suffix of the shared implementation.</returns>
    internal string WorkerSuffix(TInvocation invocation)
    {
        var key = (invocation.PropertyPaths, invocation.GenericResult, invocation.IsBeforeChange);
        if (!_suffixes.TryGetValue(key, out var suffix))
        {
            suffix = CodeGeneratorHelpers.ComputeStableMethodSuffix(
                invocation.SourceTypeFullName,
                includeLocation ? invocation.CallerFilePath : string.Empty,
                includeLocation ? invocation.CallerLineNumber : 0,
                invocation.ExpressionTexts);
            _suffixes.Add(key, suffix);
            Bodies.Add((invocation, suffix));
        }

        return suffix;
    }
}
