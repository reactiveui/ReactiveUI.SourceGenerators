// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>
/// Factory methods for creating test model POCOs. Each takes an options record whose properties hold the defaults, so
/// a test sets only what it varies.
/// </summary>
internal static class ModelFactory
{
    /// <summary>The fully qualified name of the <c>String</c> type used by these tests.</summary>
    internal const string StringTypeName = "global::System.String";

    /// <summary>The fully qualified name of the <c>MyViewModel</c> type used by these tests.</summary>
    internal const string MyViewModelTypeName = "global::TestApp.MyViewModel";

    /// <summary>The fully qualified name of the <c>MyView</c> type used by these tests.</summary>
    internal const string MyViewTypeName = "global::TestApp.MyView";

    /// <summary>The file a view's binding call sits in.</summary>
    internal const string MyViewFilePath = "/src/Views/MyView.cs";

    /// <summary>The line of the first of two call sites that differ only by line.</summary>
    internal const int FirstCallerLine = 10;

    /// <summary>The line of the second of two call sites that differ only by line.</summary>
    internal const int SecondCallerLine = 20;

    /// <summary>Creates a <c>Name</c> segment declared by <c>MyViewModel</c>.</summary>
    /// <returns>A new property path segment.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PropertyPathSegment CreatePropertyPathSegment() => CreatePropertyPathSegment(new());

    /// <summary>Creates a <see cref="PropertyPathSegment"/>.</summary>
    /// <param name="options">The segment's values.</param>
    /// <returns>A new property path segment.</returns>
    internal static PropertyPathSegment CreatePropertyPathSegment(PathSegmentOptions options) =>
        new(options.Name, options.Type, options.DeclaringType, options.IsReferenceType, options.DeclaringTypeInfo, false, false);

    /// <summary>Creates a single-property <c>WhenChanged</c> invocation.</summary>
    /// <returns>A new invocation info.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static InvocationInfo CreateInvocationInfo() => CreateInvocationInfo(new());

    /// <summary>Creates an <see cref="InvocationInfo"/>.</summary>
    /// <param name="options">The invocation's values.</param>
    /// <returns>A new invocation info.</returns>
    internal static InvocationInfo CreateInvocationInfo(InvocationOptions options)
    {
        var paths = options.PropertyPaths ?? new EquatableArray<EquatableArray<PropertyPathSegment>>([new([CreatePropertyPathSegment()])]);
        var texts = options.ExpressionTexts ?? new EquatableArray<string>(["x => x.Name"]);

        return new(
            options.CallerFilePath,
            options.CallerLineNumber,
            options.SourceTypeFullName,
            paths,
            options.ReturnTypeFullName,
            options.IsBeforeChange,
            options.HasSelector,
            options.MethodName,
            texts,
            default,
            default);
    }

    /// <summary>Creates a one-way binding of <c>Name</c> to <c>Text</c>.</summary>
    /// <returns>A new binding invocation info.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static BindingInvocationInfo CreateBindingInvocationInfo() => CreateBindingInvocationInfo(new());

    /// <summary>Creates a <see cref="BindingInvocationInfo"/>.</summary>
    /// <param name="options">The binding's values.</param>
    /// <returns>A new binding invocation info.</returns>
    internal static BindingInvocationInfo CreateBindingInvocationInfo(BindingInvocationOptions options)
    {
        var sourcePath = options.SourcePropertyPath ?? new EquatableArray<PropertyPathSegment>(
            [CreatePropertyPathSegment(new PathSegmentOptions { DeclaringType = options.SourceTypeFullName })]);
        var targetPath = options.TargetPropertyPath ?? new EquatableArray<PropertyPathSegment>(
            [CreatePropertyPathSegment(new PathSegmentOptions { Name = "Text", DeclaringType = options.TargetTypeFullName })]);

        return new(
            options.CallerFilePath,
            options.CallerLineNumber,
            options.SourceTypeFullName,
            sourcePath,
            options.TargetTypeFullName,
            targetPath,
            options.SourcePropertyTypeFullName,
            options.TargetPropertyTypeFullName,
            options.HasConversion,
            options.HasScheduler,
            options.IsTwoWay,
            options.MethodName,
            options.SourceExpressionText,
            options.TargetExpressionText,
            options.HasConverterOverride,
            default);
    }

    /// <summary>Creates the facts of a <c>MyViewModel</c> that raises no notification.</summary>
    /// <returns>A new class binding info.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ClassBindingInfo CreateClassBindingInfo() => CreateClassBindingInfo(new());

    /// <summary>Creates a <see cref="ClassBindingInfo"/>.</summary>
    /// <param name="options">The type's values.</param>
    /// <returns>A new class binding info.</returns>
    internal static ClassBindingInfo CreateClassBindingInfo(ClassBindingOptions options) =>
        new(
            options.FullyQualifiedName,
            options.MetadataName,
            options.ImplementsIReactiveObject,
            options.ImplementsINPC,
            options.ImplementsINPChanging,
            options.InheritsWpfDependencyObject,
            options.InheritsWinUIDependencyObject,
            options.InheritsNSObject,
            options.InheritsWinFormsComponent,
            options.InheritsAndroidView,
            options.Properties ?? new EquatableArray<ObservablePropertyInfo>([]));

    /// <summary>Creates a <c>BindCommand</c> of <c>Save</c> to <c>SaveButton</c>.</summary>
    /// <returns>A new BindCommand invocation info.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static BindCommandInvocationInfo CreateBindCommandInvocationInfo() => CreateBindCommandInvocationInfo(new());

    /// <summary>Creates a <see cref="BindCommandInvocationInfo"/>.</summary>
    /// <param name="options">The command binding's values.</param>
    /// <returns>A new BindCommand invocation info.</returns>
    internal static BindCommandInvocationInfo CreateBindCommandInvocationInfo(BindCommandInvocationOptions options)
    {
        var commandPath = options.CommandPropertyPath ?? new EquatableArray<PropertyPathSegment>(
            [CreatePropertyPathSegment(new PathSegmentOptions { Name = "Save", Type = options.CommandTypeFullName, DeclaringType = options.ViewModelTypeFullName })]);
        var controlPath = options.ControlPropertyPath ?? new EquatableArray<PropertyPathSegment>(
            [CreatePropertyPathSegment(new PathSegmentOptions { Name = "SaveButton", Type = options.ControlTypeFullName, DeclaringType = options.ViewTypeFullName })]);

        return new(
            options.CallerFilePath,
            options.CallerLineNumber,
            options.ViewTypeFullName,
            options.ViewModelTypeFullName,
            commandPath,
            controlPath,
            options.CommandTypeFullName,
            options.ControlTypeFullName,
            options.HasObservableParameter,
            options.HasExpressionParameter,
            options.ParameterTypeFullName,
            options.ParameterIsReferenceType,
            options.ParameterPropertyPath,
            options.ResolvedEventName,
            options.ResolvedEventArgsTypeFullName,
            "BindCommand",
            options.CommandExpressionText,
            options.ControlExpressionText,
            options.ParameterExpressionText,
            options.HasCommandProperty,
            options.HasCommandParameterProperty,
            options.HasEnabledProperty,
            default);
    }

    /// <summary>Creates the language facts of a compilation that differs from the defaults only in its three main flags.</summary>
    /// <param name="supportsCallerArgExpr">Whether dispatch matches on <c>CallerArgumentExpression</c> text.</param>
    /// <param name="supportsNullable">Whether generated code carries nullable annotations.</param>
    /// <param name="emitGeneratedCodeMarkers">Whether generated code carries generated-code markers.</param>
    /// <returns>The language features.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static LanguageFeatures CreateLanguageFeatures(bool supportsCallerArgExpr, bool supportsNullable, bool emitGeneratedCodeMarkers) =>
        CreateLanguageFeatures(new LanguageFeaturesOptions { SupportsCallerArgExpr = supportsCallerArgExpr, SupportsNullable = supportsNullable, EmitGeneratedCodeMarkers = emitGeneratedCodeMarkers });

    /// <summary>Creates a <see cref="LanguageFeatures"/>.</summary>
    /// <param name="options">The compilation's language facts.</param>
    /// <returns>The language features.</returns>
    internal static LanguageFeatures CreateLanguageFeatures(LanguageFeaturesOptions options) =>
        new(
            options.SupportsCallerArgExpr,
            options.SupportsNullable,
            options.EmitGeneratedCodeMarkers,
            options.GeneratedNamespace,
            options.EmitGeneratedNamespaceImport,
            options.StubHasExpressionParameters,
            options.UsesReactiveRuntime,
            options.RuntimeNamespaceMembers,
            options.PrimitivesNamespaceMembers,
            options.SupportsInterceptors,
            options.SupportsModuleInitializer,
            options.DeclaresModuleInitializerAttribute,
            options.SupportsOverloadResolutionPriority,
            options.GeneratedClassName);

    /// <summary>Creates the facts of a public <c>Name</c> string property.</summary>
    /// <returns>A new observable property info.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ObservablePropertyInfo CreateObservablePropertyInfo() => CreateObservablePropertyInfo(new());

    /// <summary>Creates an <see cref="ObservablePropertyInfo"/>.</summary>
    /// <param name="options">The property's values.</param>
    /// <returns>A new observable property info.</returns>
    internal static ObservablePropertyInfo CreateObservablePropertyInfo(ObservablePropertyOptions options) =>
        new(
            options.PropertyName,
            options.PropertyTypeFullName,
            options.HasPublicGetter,
            options.IsIndexer,
            options.IsDependencyProperty,
            options.HasChangeEvent,
            true,
            default,
            false);
}
