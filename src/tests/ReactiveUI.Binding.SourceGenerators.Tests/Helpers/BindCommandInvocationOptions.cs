// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>The values <see cref="ModelFactory.CreateBindCommandInvocationInfo(BindCommandInvocationOptions)"/> builds a <c>BindCommand</c> call from.</summary>
internal sealed record BindCommandInvocationOptions
{
    /// <summary>Gets the caller file path.</summary>
    public string CallerFilePath { get; init; } = ModelFactory.MyViewFilePath;

    /// <summary>Gets the caller line number.</summary>
    public int CallerLineNumber { get; init; } = 50;

    /// <summary>Gets the fully qualified view type.</summary>
    public string ViewTypeFullName { get; init; } = ModelFactory.MyViewTypeName;

    /// <summary>Gets the fully qualified view model type.</summary>
    public string ViewModelTypeFullName { get; init; } = ModelFactory.MyViewModelTypeName;

    /// <summary>Gets the command property path, or null for a single <c>Save</c> path.</summary>
    public EquatableArray<PropertyPathSegment>? CommandPropertyPath { get; init; }

    /// <summary>Gets the control property path, or null for a single <c>SaveButton</c> path.</summary>
    public EquatableArray<PropertyPathSegment>? ControlPropertyPath { get; init; }

    /// <summary>Gets the command type.</summary>
    public string CommandTypeFullName { get; init; } = "global::System.Windows.Input.ICommand";

    /// <summary>Gets the control type.</summary>
    public string ControlTypeFullName { get; init; } = "global::TestApp.MyButton";

    /// <summary>Gets a value indicating whether the call passes an IObservable parameter.</summary>
    public bool HasObservableParameter { get; init; }

    /// <summary>Gets a value indicating whether the call passes an expression parameter.</summary>
    public bool HasExpressionParameter { get; init; }

    /// <summary>Gets the parameter type, or null.</summary>
    public string? ParameterTypeFullName { get; init; }

    /// <summary>Gets a value indicating whether the command parameter type is a reference type.</summary>
    public bool ParameterIsReferenceType { get; init; }

    /// <summary>Gets the parameter property path, or null.</summary>
    public EquatableArray<PropertyPathSegment>? ParameterPropertyPath { get; init; }

    /// <summary>Gets the resolved event name, or null.</summary>
    public string? ResolvedEventName { get; init; } = "Click";

    /// <summary>Gets the resolved event args type, or null.</summary>
    public string? ResolvedEventArgsTypeFullName { get; init; } = "global::System.EventArgs";

    /// <summary>Gets the command expression text.</summary>
    public string CommandExpressionText { get; init; } = "x => x.Save";

    /// <summary>Gets the control expression text.</summary>
    public string ControlExpressionText { get; init; } = "x => x.SaveButton";

    /// <summary>Gets the parameter expression text, or null.</summary>
    public string? ParameterExpressionText { get; init; }

    /// <summary>Gets a value indicating whether the control has a Command property.</summary>
    public bool HasCommandProperty { get; init; }

    /// <summary>Gets a value indicating whether the control has a CommandParameter property.</summary>
    public bool HasCommandParameterProperty { get; init; }

    /// <summary>Gets a value indicating whether the control has an Enabled property.</summary>
    public bool HasEnabledProperty { get; init; }
}
