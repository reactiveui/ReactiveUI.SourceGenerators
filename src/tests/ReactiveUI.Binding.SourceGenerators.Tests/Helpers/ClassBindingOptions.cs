// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>The values <see cref="ModelFactory.CreateClassBindingInfo(ClassBindingOptions)"/> builds a type's notification facts from.</summary>
internal sealed record ClassBindingOptions
{
    /// <summary>Gets the fully qualified type name.</summary>
    public string FullyQualifiedName { get; init; } = ModelFactory.MyViewModelTypeName;

    /// <summary>Gets the metadata name.</summary>
    public string MetadataName { get; init; } = "MyViewModel";

    /// <summary>Gets a value indicating whether IReactiveObject is implemented.</summary>
    public bool ImplementsIReactiveObject { get; init; }

    /// <summary>Gets a value indicating whether INotifyPropertyChanged is implemented.</summary>
    public bool ImplementsINPC { get; init; }

    /// <summary>Gets a value indicating whether INotifyPropertyChanging is implemented.</summary>
    public bool ImplementsINPChanging { get; init; }

    /// <summary>Gets a value indicating whether WPF DependencyObject is inherited.</summary>
    public bool InheritsWpfDependencyObject { get; init; }

    /// <summary>Gets a value indicating whether WinUI DependencyObject is inherited.</summary>
    public bool InheritsWinUIDependencyObject { get; init; }

    /// <summary>Gets a value indicating whether NSObject is inherited.</summary>
    public bool InheritsNSObject { get; init; }

    /// <summary>Gets a value indicating whether WinForms Component is inherited.</summary>
    public bool InheritsWinFormsComponent { get; init; }

    /// <summary>Gets a value indicating whether Android View is inherited.</summary>
    public bool InheritsAndroidView { get; init; }

    /// <summary>Gets the observable properties, or null for none.</summary>
    public EquatableArray<ObservablePropertyInfo>? Properties { get; init; }
}
