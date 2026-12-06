// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>The values <see cref="ModelFactory.CreateLanguageFeatures(LanguageFeaturesOptions)"/> builds a compilation's language facts from.</summary>
internal sealed record LanguageFeaturesOptions
{
    /// <summary>Gets a value indicating whether dispatch matches on <c>CallerArgumentExpression</c> text.</summary>
    public bool SupportsCallerArgExpr { get; init; }

    /// <summary>Gets a value indicating whether generated code carries nullable annotations.</summary>
    public bool SupportsNullable { get; init; }

    /// <summary>Gets a value indicating whether generated code carries generated-code markers.</summary>
    public bool EmitGeneratedCodeMarkers { get; init; }

    /// <summary>Gets the namespace the dispatch overloads are declared in.</summary>
    public string GeneratedNamespace { get; init; } = Constants.SharedGeneratedNamespace;

    /// <summary>Gets a value indicating whether a <c>global using</c> of the generated namespace is emitted.</summary>
    public bool EmitGeneratedNamespaceImport { get; init; }

    /// <summary>Gets a value indicating whether the referenced stubs declare the expression parameters.</summary>
    public bool StubHasExpressionParameters { get; init; }

    /// <summary>Gets a value indicating whether the compilation references the System.Reactive runtime.</summary>
    public bool UsesReactiveRuntime { get; init; }

    /// <summary>Gets the type names the runtime namespace declares.</summary>
    public EquatableArray<string> RuntimeNamespaceMembers { get; init; }

    /// <summary>Gets the type names the Primitives namespace declares.</summary>
    public EquatableArray<string> PrimitivesNamespaceMembers { get; init; }

    /// <summary>Gets a value indicating whether call sites are intercepted.</summary>
    public bool SupportsInterceptors { get; init; }

    /// <summary>Gets a value indicating whether a module initializer registers the view dispatch.</summary>
    public bool SupportsModuleInitializer { get; init; }

    /// <summary>Gets a value indicating whether the generator declares <c>ModuleInitializerAttribute</c>.</summary>
    public bool DeclaresModuleInitializerAttribute { get; init; }

    /// <summary>Gets a value indicating whether generated overloads carry <c>OverloadResolutionPriority</c>.</summary>
    public bool SupportsOverloadResolutionPriority { get; init; }

    /// <summary>Gets the name of the class the dispatch overloads are declared in.</summary>
    public string GeneratedClassName { get; init; } = Constants.GeneratedExtensionClassName;
}
