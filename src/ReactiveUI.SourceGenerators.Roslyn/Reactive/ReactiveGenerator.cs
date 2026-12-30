// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.SourceGenerators.CodeGeneration;
using ReactiveUI.SourceGenerators.Extensions;
using ReactiveUI.SourceGenerators.Helpers;
using ReactiveUI.SourceGenerators.Models;
using static ReactiveUI.SourceGenerators.Diagnostics.DiagnosticDescriptors;

namespace ReactiveUI.SourceGenerators;

/// <summary>A source generator for generating reactive properties.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class ReactiveGenerator : IIncrementalGenerator
{
    /// <summary>Gets the fully-qualified name emitted in generated-code attributes.</summary>
    internal static readonly string GeneratorName = typeof(ReactiveGenerator).FullName!;

    /// <summary>Gets the generator assembly version emitted in generated-code attributes.</summary>
    internal static readonly string GeneratorVersion = typeof(ReactiveGenerator).Assembly.GetName().Version.ToString();

#if ROSYLN_412 || ROSYLN_500
    /// <summary>The number of accessors required for a partial property.</summary>
    private const int RequiredAccessorCount = 2;

#endif

    /// <summary>The access-modifier value for an internal setter.</summary>
    private const int InternalSetModifier = 2;

    /// <summary>The access-modifier value for a private setter.</summary>
    private const int PrivateSetModifier = 3;

    /// <summary>The access-modifier value for a protected-internal setter.</summary>
    private const int ProtectedInternalSetModifier = 4;

    /// <summary>The access-modifier value for a private-protected setter.</summary>
    private const int PrivateProtectedSetModifier = 5;

    /// <summary>The access-modifier value for an init-only setter.</summary>
    private const int InitSetModifier = 6;

    /// <summary>The inheritance value for an override property.</summary>
    private const int OverrideInheritanceModifier = 2;

    /// <summary>The inheritance value for a new property.</summary>
    private const int NewInheritanceModifier = 3;

    /// <summary>The C# 14 keyword for compiler-owned property storage.</summary>
    private const string FieldKeyword = "field";

    /// <summary>The <c>GeneratedCode</c> attribute stamped on every generated property, built once.</summary>
    private static readonly string GeneratedCodeAttribute = SourceWriterExtensions.GeneratedCodeAttribute(GeneratorName, GeneratorVersion);

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        RunReactiveFromField(context);
#if ROSYLN_412 || ROSYLN_500
        RunReactiveFromProperty(context);
#endif
    }

    /// <summary>Registers generation for fields annotated with <c>ReactiveAttribute</c>.</summary>
    /// <param name="context">The incremental generator initialization context.</param>
    private static void RunReactiveFromField(in IncrementalGeneratorInitializationContext context)
    {
        // Gather info for all annotated variable with at least one attribute.
        var results =
            context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeDefinitions.ReactiveAttributeType,
                static (node, _) => node.IsFieldOfClassOrRecord(),
                static (context, token) => GetVariableInfo(context, token))
            .Where(static x => x is not null)
            .Select(static (x, _) => x!)
            .WithTrackingName(TrackingNames.ReactiveFields);

        RegisterOutputs(context, results, ".Properties.g.cs", TrackingNames.ReactiveFieldTypes);
    }

#if ROSYLN_412 || ROSYLN_500
    /// <summary>Registers generation for partial properties annotated with <c>ReactiveAttribute</c>.</summary>
    /// <param name="context">The incremental generator initialization context.</param>
    private static void RunReactiveFromProperty(in IncrementalGeneratorInitializationContext context)
    {
        // Gather info for all annotated variable with at least one attribute.
        var results =
            context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeDefinitions.ReactiveAttributeType,
                static (node, _) => node is PropertyDeclarationSyntax
                {
                    AccessorList.Accessors.Count: RequiredAccessorCount,
                    AttributeLists.Count: > 0,
                },
                static (context, token) => GetPropertyInfo(context, token))
            .Where(static x => x is not null)
            .Select(static (x, _) => x!)
            .WithTrackingName(TrackingNames.ReactivePartialProperties);

        RegisterOutputs(context, results, ".PartialProperties.g.cs", TrackingNames.ReactivePartialPropertyTypes);
    }
#endif

    /// <summary>Reports the extraction diagnostics and writes one file per type, each cached on its own.</summary>
    /// <param name="context">The incremental generator initialization context.</param>
    /// <param name="results">The extraction results.</param>
    /// <param name="hintSuffix">The suffix of each type's file name.</param>
    /// <param name="trackingName">The tracking name of the per-type step.</param>
    private static void RegisterOutputs(
        in IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<Result<PropertyInfo?>> results,
        string hintSuffix,
        string trackingName)
    {
        context.RegisterDiagnostics(results);

        var types = results
            .Where(static result => result.Value is not null)
            .Select(static (result, _) => result.Value!)
            .GroupByTarget(static property => property.TargetInfo)
            .WithTrackingName(trackingName);

        context.RegisterSourceOutput(types.Combine(context.ReactiveUiIntegration()), (context, input) =>
        {
            var properties = input.Left;
            context.AddSource(properties[0].TargetInfo.FileHintName + hintSuffix, GenerateSource(properties, input.Right));
        });
    }
#if ROSYLN_412 || ROSYLN_500
    /// <summary>Gets metadata for an attributed partial property.</summary>
    /// <param name="context">The generator attribute context.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The property metadata, or <see langword="null"/> when the property is unsupported.</returns>
    private static Result<PropertyInfo?>? GetPropertyInfo(in GeneratorAttributeSyntaxContext context, CancellationToken token)
    {
        using var builder = ArrayBuilder<DiagnosticInfo>.Rent();

        // The predicate passes only property declarations.
        var propertySymbol = (IPropertySymbol)context.TargetSymbol;
        var attributeData = context.Attributes[0];

        if (!propertySymbol.IsPartialDefinition || propertySymbol.IsStatic)
        {
            return default;
        }

        if (!propertySymbol.IsTargetTypeValid())
        {
            builder.Add(
                    InvalidReactiveObjectError,
                    propertySymbol,
                    propertySymbol.ContainingType.ToString(),
                    propertySymbol.Name);
            return new(default, builder.ToEquatableArray());
        }

        return new(CreatePartialPropertyInfo(context, propertySymbol, attributeData, builder, token), builder.ToEquatableArray());
    }

    /// <summary>Creates metadata for a valid attributed partial property.</summary>
    /// <param name="context">The generator attribute context.</param>
    /// <param name="propertySymbol">The attributed property symbol.</param>
    /// <param name="attributeData">The reactive attribute.</param>
    /// <param name="builder">The diagnostic builder.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The generated property metadata.</returns>
    private static PropertyInfo CreatePartialPropertyInfo(
        in GeneratorAttributeSyntaxContext context,
        IPropertySymbol propertySymbol,
        AttributeData attributeData,
        ArrayBuilder<DiagnosticInfo> builder,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var declaration = (PropertyDeclarationSyntax)context.TargetNode;
        var fieldName = GetPartialPropertyFieldName(context, propertySymbol);
        propertySymbol.GetNullabilityInfo(context.SemanticModel, out var isReferenceTypeOrUnconstraindTypeParameter, out var includeMemberNotNullOnSetAccessor);
        context.GetForwardedAttributes(builder, propertySymbol, declaration.AttributeLists, token, out var forwardedAttributesString);
        token.ThrowIfCancellationRequested();
        return new(
            TargetInfo.From(propertySymbol.ContainingType),
            propertySymbol.Type.GetFullyQualifiedNameWithNullabilityAnnotations(),
            fieldName,
            propertySymbol.Name,
            isReferenceTypeOrUnconstraindTypeParameter,
            includeMemberNotNullOnSetAccessor,
            forwardedAttributesString,
            Accessor(propertySymbol, propertySymbol.GetMethod, "get"),
            Accessor(propertySymbol, propertySymbol.SetMethod, propertySymbol.SetMethod?.IsInitOnly == true ? "init" : "set"),
            GetPropertyInheritance(declaration.Modifiers),
            propertySymbol.IsRequired ? "required " : string.Empty,
            true,
            propertySymbol.GetAccessibilityString(),
            GetAlsoNotifyValues(attributeData, propertySymbol.Name, context.SemanticModel, token),
            context.TargetNode.HasDocumentationComment() ? GetXmlDocumentation(propertySymbol, token) : string.Empty);
    }

    /// <summary>Preserves an accessor's narrower visibility on both parts of the declaration.</summary>
    /// <param name="property">The defining property.</param>
    /// <param name="accessor">The accessor whose visibility must match.</param>
    /// <param name="keyword">The get, set or init keyword.</param>
    /// <returns>The accessor declaration before its body.</returns>
    private static string Accessor(IPropertySymbol property, IMethodSymbol? accessor, string keyword) =>
        accessor is not null && accessor.DeclaredAccessibility != property.DeclaredAccessibility
            ? $"{accessor.GetAccessibilityString()} {keyword}"
            : keyword;

    /// <summary>Gets the inheritance modifier for a partial property.</summary>
    /// <param name="modifiers">The defining declaration's modifiers, including an explicit <c>new</c>.</param>
    /// <returns>The inheritance modifier text.</returns>
    private static string GetPropertyInheritance(in SyntaxTokenList modifiers)
    {
        if (modifiers.Any(SyntaxKind.OverrideKeyword))
        {
            return modifiers.Any(SyntaxKind.SealedKeyword) ? " sealed override" : " override";
        }

        var isVirtual = modifiers.Any(SyntaxKind.VirtualKeyword);
        if (modifiers.Any(SyntaxKind.NewKeyword))
        {
            return isVirtual ? " new virtual" : " new";
        }

        return isVirtual ? " virtual" : string.Empty;
    }

    /// <summary>Gets the backing-field name used for an attributed partial property.</summary>
    /// <param name="context">The generator attribute context.</param>
    /// <param name="propertySymbol">The property symbol.</param>
    /// <returns>The field name supported by the target language version.</returns>
    private static string GetPartialPropertyFieldName(in GeneratorAttributeSyntaxContext context, IPropertySymbol propertySymbol) =>
        context.SemanticModel.Compilation is CSharpCompilation { LanguageVersion: > LanguageVersion.CSharp13 }
            ? FieldKeyword
            : propertySymbol.GetGeneratedFieldName();

    /// <summary>Formats symbol XML documentation for insertion into generated source.</summary>
    /// <param name="symbol">The documented symbol.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The formatted documentation.</returns>
    private static string GetXmlDocumentation(ISymbol symbol, CancellationToken token)
    {
        // Only called for a declaration with a documentation comment, which exists only when the build parses them, so
        // the member's XML is always there.
        var xmlDocumentation = symbol.GetDocumentationCommentXml(cancellationToken: token)!;
        var lines = xmlDocumentation.Split('\n');

        // The first and the last two lines are the <member> envelope around the documentation, which is always written.
        const int XmlMemberEnvelopeLineCount = 2;
        var builder = PooledBuilder.Rent(xmlDocumentation.Length);
        for (var index = 1; index < lines.Length - XmlMemberEnvelopeLineCount; index++)
        {
            if (index > 1)
            {
                _ = builder.Append('\n');
            }

            _ = builder.Append("/// ").Append(lines[index].Trim());
        }

        return PooledBuilder.ToStringAndReturn(builder);
    }
#endif

    /// <summary>Gets the observable method information.</summary>
    /// <param name="context">The context.</param>
    /// <param name="token">The token.</param>
    /// <returns>
    /// The value.
    /// </returns>
    private static Result<PropertyInfo?>? GetVariableInfo(in GeneratorAttributeSyntaxContext context, CancellationToken token)
    {
        using var builder = ArrayBuilder<DiagnosticInfo>.Rent();
        var attributeData = context.Attributes[0];

        // The predicate passes only a field's variable, whose symbol is the field.
        var fieldSymbol = (IFieldSymbol)context.TargetSymbol;
        if (!fieldSymbol.IsTargetTypeValid())
        {
            builder.Add(
                    InvalidReactiveObjectError,
                    fieldSymbol,
                    fieldSymbol.ContainingType.ToString(),
                    fieldSymbol.Name);
            return new(default, builder.ToEquatableArray());
        }

        var propertyInfo = CreateFieldPropertyInfo(context, fieldSymbol, attributeData, builder, token);
        return propertyInfo is null ? new(default, builder.ToEquatableArray()) : new(propertyInfo, builder.ToEquatableArray());
    }

    /// <summary>Creates metadata for a valid attributed field.</summary>
    /// <param name="context">The generator attribute context.</param>
    /// <param name="fieldSymbol">The attributed field symbol.</param>
    /// <param name="attributeData">The reactive attribute.</param>
    /// <param name="builder">The diagnostic builder.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The generated property metadata, or <see langword="null"/> for a name collision.</returns>
    private static PropertyInfo? CreateFieldPropertyInfo(
        in GeneratorAttributeSyntaxContext context,
        IFieldSymbol fieldSymbol,
        AttributeData attributeData,
        ArrayBuilder<DiagnosticInfo> builder,
        CancellationToken token)
    {
        var propertyName = fieldSymbol.GetGeneratedPropertyName();
        if (fieldSymbol.Name == propertyName)
        {
            builder.Add(ReactivePropertyNameCollisionError, fieldSymbol, fieldSymbol.ContainingType.ToString(), fieldSymbol.Name);
            return null;
        }

        token.ThrowIfCancellationRequested();
        fieldSymbol.GetNullabilityInfo(context.SemanticModel, out var isReferenceTypeOrUnconstraindTypeParameter, out var includeMemberNotNullOnSetAccessor);
        context.GetForwardedAttributes(builder, fieldSymbol, ((FieldDeclarationSyntax)context.TargetNode.Parent!.Parent!).AttributeLists, token, out var forwardedAttributesString);
        token.ThrowIfCancellationRequested();
        return new(
            TargetInfo.From(fieldSymbol.ContainingType),
            fieldSymbol.Type.GetFullyQualifiedNameWithNullabilityAnnotations(),
            fieldSymbol.Name,
            propertyName,
            isReferenceTypeOrUnconstraindTypeParameter,
            includeMemberNotNullOnSetAccessor,
            forwardedAttributesString,
            "get",
            GetFieldSetAccessModifier(attributeData),
            GetFieldInheritance(attributeData),
            attributeData.GetNamedArgument<bool>("UseRequired") ? "required " : string.Empty,
            false,
            "public",
            GetAlsoNotifyValues(attributeData, propertyName, context.SemanticModel, token),
            string.Empty);
    }

    /// <summary>Gets the generated setter modifier for an attributed field.</summary>
    /// <param name="attributeData">The reactive attribute.</param>
    /// <returns>The setter modifier text.</returns>
    private static string GetFieldSetAccessModifier(AttributeData attributeData) =>
        attributeData.GetNamedArgument<int>("SetModifier") switch
        {
            1 => "protected set",
            InternalSetModifier => "internal set",
            PrivateSetModifier => "private set",
            ProtectedInternalSetModifier => "protected internal set",
            PrivateProtectedSetModifier => "private protected set",
            InitSetModifier => "init",
            _ => "set",
        };

    /// <summary>Gets the generated inheritance modifier for an attributed field.</summary>
    /// <param name="attributeData">The reactive attribute.</param>
    /// <returns>The inheritance modifier text.</returns>
    private static string GetFieldInheritance(AttributeData attributeData) =>
        attributeData.GetNamedArgument<int>("Inheritance") switch
        {
            1 => " virtual",
            OverrideInheritanceModifier => " override",
            NewInheritanceModifier => " new",
            _ => string.Empty,
        };

    /// <summary>Generates the partial declaration holding one type's reactive properties.</summary>
    /// <param name="properties">The properties the type declares, all sharing one <see cref="TargetInfo"/>.</param>
    /// <param name="integration">The selected ReactiveUI API surface.</param>
    /// <returns>The file's text.</returns>
    private static string GenerateSource(EquatableArray<PropertyInfo> properties, ReactiveUiIntegration integration)
    {
        var target = properties[0].TargetInfo;
        var writer = SourceWriter.Rent()
            .AutoGenerated()
            .Lines(integration.UsingDirectives)
            .BlankLine()
            .DisableWarningsEnableNullable()
            .BlankLine();

        var depth = writer.OpenNamespace(target.TargetNamespace) + writer.OpenContainingTypes(target.ParentInfo);
        _ = writer.OpenPartialType(target);
        for (var i = 0; i < properties.Length; i++)
        {
            if (i > 0)
            {
                _ = writer.BlankLine();
            }

            WriteProperty(writer, properties[i]);
        }

        return writer.CloseBlock()
            .CloseBlocks(depth)
            .RestoreNullableAndWarnings()
            .ToStringAndReturn();
    }

    /// <summary>Writes one reactive property, and the backing field a partial property needs below C# 14.</summary>
    /// <param name="writer">The writer, at the level of the type's members.</param>
    /// <param name="propertyInfo">The property.</param>
    private static void WriteProperty(SourceWriter writer, PropertyInfo propertyInfo)
    {
        // Only a partial property can use the C# 14 field keyword for compiler-owned storage.
        var getFieldName = propertyInfo.IsProperty ? propertyInfo.FieldName : GeneratedMemberNames.Escape(propertyInfo.FieldName);
        if (propertyInfo.IsProperty && getFieldName != FieldKeyword)
        {
            WriteLines(writer, propertyInfo.ForwardedAttributes);
            _ = writer.Append("private ").Append(propertyInfo.TypeNameWithNullabilityAnnotations).Append(' ').Append(getFieldName).EndStatement();
        }

        WriteDocumentation(writer, propertyInfo, getFieldName);
        _ = writer.Line(GeneratedCodeAttribute).ExcludeFromCodeCoverage();
        if (!propertyInfo.IsProperty)
        {
            WriteLines(writer, propertyInfo.ForwardedAttributes);
        }

        _ = writer.Append(propertyInfo.PropertyAccessModifier).Append(propertyInfo.Inheritance).Append(' ').Append(propertyInfo.UseRequired);
        if (propertyInfo.IsProperty)
        {
            _ = writer.Append("partial ");
        }

        _ = writer.Append(propertyInfo.TypeNameWithNullabilityAnnotations).Append(' ').Line(GeneratedMemberNames.Escape(propertyInfo.PropertyName))
            .OpenBlock()
            .Append(propertyInfo.GetAccessModifier).Append(" => ").Append(getFieldName).EndStatement();

        if (getFieldName != FieldKeyword && (propertyInfo.IncludeMemberNotNullOnSetAccessor || propertyInfo.IsReferenceTypeOrUnconstrainedTypeParameter))
        {
            _ = writer.Append("[global::System.Diagnostics.CodeAnalysis.MemberNotNull(\"").Append(propertyInfo.FieldName).Line("\")]");
        }

        WriteSetter(writer, propertyInfo, getFieldName == "value" ? "this.value" : getFieldName);
        _ = writer.CloseBlock();
    }

    /// <summary>Keeps the primary and dependent notifications under one equality check.</summary>
    /// <param name="writer">The writer inside the property.</param>
    /// <param name="propertyInfo">The property and its dependencies.</param>
    /// <param name="setFieldName">The backing storage unambiguous within a setter.</param>
    private static void WriteSetter(SourceWriter writer, PropertyInfo propertyInfo, string setFieldName)
    {
        _ = writer.Line(propertyInfo.SetAccessModifier).OpenBlock();
        if (propertyInfo.AlsoNotify.IsEmpty)
        {
            _ = writer.Append("this.RaiseAndSetIfChanged(ref ").Append(setFieldName).Line(", value);");
        }
        else
        {
            // RaiseAndSetIfChanged returns the incoming value even on equality. Use one comparison for all notifications.
            _ = writer.Append("if (!global::System.Collections.Generic.EqualityComparer<")
                .Append(propertyInfo.TypeNameWithNullabilityAnnotations).Append(">.Default.Equals(").Append(setFieldName).Line(", value))")
                .OpenBlock()
                .Line("this.RaisePropertyChanging();")
                .Append(setFieldName).Line(" = value;")
                .Line("this.RaisePropertyChanged();");
            foreach (var propertyName in propertyInfo.AlsoNotify.AsSpan())
            {
                // A misspelt dependency is diagnosed at the attribute. Keep it out of generated identifiers.
                _ = writer.Append("this.RaisePropertyChanged(").AppendQuoted(propertyName).Line(");");
            }

            _ = writer.CloseBlock();
        }

        _ = writer.CloseBlock();
    }

    /// <summary>Writes a property's documentation: the partial property's own, or an <c>inheritdoc</c> of its source member.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="propertyInfo">The property.</param>
    /// <param name="getFieldName">The field the getter reads.</param>
    private static void WriteDocumentation(SourceWriter writer, PropertyInfo propertyInfo, string getFieldName)
    {
        if (!propertyInfo.IsProperty)
        {
            _ = writer.InheritDoc(getFieldName);
            return;
        }

        _ = string.IsNullOrWhiteSpace(propertyInfo.XmlComment)
            ? writer.InheritDoc(GeneratedMemberNames.Escape(propertyInfo.PropertyName))
            : writer.Lines(propertyInfo.XmlComment!);
    }

    /// <summary>Writes each line on its own line at the writer's level.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="lines">The lines, such as forwarded attributes.</param>
    private static void WriteLines(SourceWriter writer, EquatableArray<string> lines)
    {
        foreach (var line in lines.AsSpan())
        {
            _ = writer.Line(line);
        }
    }

    /// <summary>Gets the additional property names notified by a reactive property update.</summary>
    /// <param name="attributeData">The reactive attribute.</param>
    /// <param name="propertyName">The generated property name.</param>
    /// <param name="semanticModel">The semantic model for syntax fallback.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The additional property names.</returns>
    private static EquatableArray<string> GetAlsoNotifyValues(AttributeData attributeData, string propertyName, SemanticModel semanticModel, CancellationToken token)
    {
        using var builder = ArrayBuilder<string>.Rent();

        // The attribute's one constructor takes a params array, which arrives as a single array constant. An attribute
        // whose arguments do not bind has no constructor arguments.
        foreach (var argument in attributeData.ConstructorArguments)
        {
            foreach (var item in argument.Values)
            {
                AddAlsoNotifyValue(builder, item.Value as string, propertyName);
            }
        }

        // The attribute was written in source, so it has attribute syntax to read the names from instead.
        if (builder.Count == 0)
        {
            AddAlsoNotifySyntaxArguments(builder, (AttributeSyntax)attributeData.ApplicationSyntaxReference!.GetSyntax(token), propertyName, semanticModel, token);
        }

        return builder.ToEquatableArray();
    }

    /// <summary>Adds valid notification values represented in attribute syntax.</summary>
    /// <param name="builder">The destination builder.</param>
    /// <param name="attributeSyntax">The attribute syntax.</param>
    /// <param name="propertyName">The generated property name.</param>
    /// <param name="semanticModel">The semantic model for constant lookup.</param>
    /// <param name="token">The cancellation token.</param>
    private static void AddAlsoNotifySyntaxArguments(
        ArrayBuilder<string> builder,
        AttributeSyntax attributeSyntax,
        string propertyName,
        SemanticModel semanticModel,
        CancellationToken token)
    {
        if (attributeSyntax.ArgumentList is not { Arguments: var arguments })
        {
            return;
        }

        foreach (var argument in arguments)
        {
            // Named arguments such as SetModifier are settings, never notified property names; evaluating them
            // would make the compiler bind and flow-analyse each one.
            if (argument.NameEquals is not null)
            {
                continue;
            }

            var constantValue = semanticModel.GetConstantValue(argument.Expression, token);
            AddAlsoNotifyValue(builder, constantValue.HasValue ? constantValue.Value as string : null, propertyName);
        }
    }

    /// <summary>Adds one valid additional-notification value.</summary>
    /// <param name="builder">The destination builder.</param>
    /// <param name="value">The candidate property name.</param>
    /// <param name="propertyName">The generated property name.</param>
    private static void AddAlsoNotifyValue(ArrayBuilder<string> builder, string? value, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(value) || string.Equals(value, propertyName, StringComparison.Ordinal)
            || builder.WrittenSpan.IndexOf(value!) >= 0)
        {
            return;
        }

        builder.Add(value!);
    }
}
