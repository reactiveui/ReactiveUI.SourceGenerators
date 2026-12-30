// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Binding.SourceGenerators.Models;

/// <summary>The resolved path and original spelling of an observation, available without a semantic model.</summary>
internal interface IObservationCallSite : IClaimableCallSite
{
    /// <summary>Gets the observed type.</summary>
    string SourceTypeFullName { get; }

    /// <summary>Gets the paths, including the notification mechanism and null handling at each step.</summary>
    EquatableArray<EquatableArray<PropertyPathSegment>> PropertyPaths { get; }

    /// <summary>Gets whether to subscribe before the property changes.</summary>
    bool IsBeforeChange { get; }

    /// <summary>Gets the original selector spellings used for caller-expression dispatch.</summary>
    EquatableArray<string> ExpressionTexts { get; }

    /// <summary>Gets the generic result shape of the projection.</summary>
    GenericResult GenericResult { get; }
}
