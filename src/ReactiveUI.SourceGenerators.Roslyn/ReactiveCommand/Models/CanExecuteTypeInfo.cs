// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.SourceGenerators.Models;

/// <summary>Describes the supported kinds of can-execute members.</summary>
internal enum CanExecuteTypeInfo
{
    /// <summary>A property that provides an observable Boolean value.</summary>
    PropertyObservable = 0,

    /// <summary>A method that returns an observable Boolean value.</summary>
    MethodObservable = 1,

    /// <summary>A field that provides an observable Boolean value.</summary>
    FieldObservable = 2,

    /// <summary>An instance property followed through ReactiveUI.Binding notifications.</summary>
    BooleanProperty = 3,
}
