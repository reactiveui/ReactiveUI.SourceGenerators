// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.SourceGenerators.CodeGeneration;
using ReactiveUI.SourceGenerators.Extensions;
using ReactiveUI.SourceGenerators.Helpers;
using ReactiveUI.SourceGenerators.Models;

namespace ReactiveUI.SourceGenerators;

/// <summary>Generates reactive commands from attributed methods.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class ReactiveCommandGenerator : IIncrementalGenerator
{
    /// <summary>Gets the fully-qualified name emitted in generated-code attributes.</summary>
    internal static readonly string GeneratorName = typeof(ReactiveCommandGenerator).FullName!;

    /// <summary>Gets the generator assembly version emitted in generated-code attributes.</summary>
    internal static readonly string GeneratorVersion = typeof(ReactiveCommandGenerator).Assembly.GetName().Version.ToString();

    /// <summary>The ReactiveUI command type name.</summary>
    private const string ReactiveCommand = "ReactiveCommand";

    /// <summary>The factory method used for synchronous commands.</summary>
    private const string Create = ".Create";

    /// <summary>The factory method used for observable commands.</summary>
    private const string CreateO = ".CreateFromObservable";

    /// <summary>The factory method used for task-backed commands.</summary>
    private const string CreateT = ".CreateFromTask";

    /// <summary>The factory method used for synchronous commands that execute on a background scheduler.</summary>
    private const string CreateB = ".CreateRunInBackground";

    /// <summary>The attribute property used to request background execution.</summary>
    private const string RunInBackground = "RunInBackground";

    /// <summary>The method that starts a task-returning command on the thread pool.</summary>
    private const string TaskRun = "global::System.Threading.Tasks.Task.Run";

    /// <summary>The cancellation token type a task-returning command method may take last.</summary>
    private const string CancellationTokenType = "global::System.Threading.CancellationToken";

    /// <summary>The access-modifier value for internal generated commands.</summary>
    private const int InternalAccessibility = 2;

    /// <summary>The access-modifier value for private generated commands.</summary>
    private const int PrivateAccessibility = 3;

    /// <summary>The access-modifier value for protected-internal generated commands.</summary>
    private const int ProtectedInternalAccessibility = 4;

    /// <summary>The access-modifier value for private-protected generated commands.</summary>
    private const int PrivateProtectedAccessibility = 5;

    /// <summary>The <c>GeneratedCode</c> attribute stamped on every generated command, built once.</summary>
    private static readonly string GeneratedCodeAttribute = SourceWriterExtensions.GeneratedCodeAttribute(GeneratorName, GeneratorVersion);

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Gather info for all annotated command methods, then group them per type: each type's file is written from
        // its own group, so an edit to one type's commands leaves every other type's file cached. The predicate passes
        // method declarations only, so the transform's symbol is always a method.
        var types =
            context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeDefinitions.ReactiveCommandAttributeType,
                static (node, _) => node is MethodDeclarationSyntax { Parent: ClassDeclarationSyntax or RecordDeclarationSyntax },
                static (context, token) => CreateCommandInfo(context, (IMethodSymbol)context.TargetSymbol, context.Attributes[0], token))
            .Where(static x => x is not null)
            .Select(static (x, _) => x!)
            .WithTrackingName(TrackingNames.ReactiveCommands)
            .GroupByTarget(static command => command.TargetInfo)
            .WithTrackingName(TrackingNames.ReactiveCommandTypes);

        context.RegisterSourceOutput(types.Combine(context.ReactiveUiIntegration()), static (context, input) =>
            context.AddSource($"{input.Left[0].TargetInfo.FileHintName}.ReactiveCommands.g.cs", GenerateSource(input.Left, input.Right)));
    }

    /// <summary>Creates the metadata for a supported command method.</summary>
    /// <param name="context">The generator attribute context.</param>
    /// <param name="methodSymbol">The attributed method symbol.</param>
    /// <param name="attributeData">The command attribute.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The command metadata, or <see langword="null"/> when the method has unsupported parameters.</returns>
    private static CommandInfo? CreateCommandInfo(
        in GeneratorAttributeSyntaxContext context,
        IMethodSymbol methodSymbol,
        AttributeData attributeData,
        CancellationToken token)
    {
        if (ReactiveCommandSignature.Read(methodSymbol, attributeData, Extensions.ISymbolExtensions.FullyQualifiedWithNullabilityFormat)
            is not { IsValidName: true } signature)
        {
            return default;
        }

        token.ThrowIfCancellationRequested();
        var fieldName = GeneratedMemberNames.BackingField(signature.Name);
        var owner = methodSymbol.ContainingType;
        if (HasMember(owner, signature.Name) || HasMember(owner, fieldName))
        {
            return null;
        }

        var canExecute = attributeData.GetNamedArgument<string>(ReactiveCommandRules.CanExecuteArgument);
        CanExecuteTypeInfo? condition = null;
        if (canExecute is not null)
        {
            condition = ReactiveCommandRules.ResolveCondition(context.SemanticModel.Compilation, owner, canExecute);
            if (condition is null)
            {
                return null;
            }

            canExecute = GeneratedMemberNames.Escape(canExecute);
        }

        token.ThrowIfCancellationRequested();
        var outputScheduler = GetScheduler(context, methodSymbol, attributeData, ReactiveCommandRules.OutputSchedulerArgument);
        token.ThrowIfCancellationRequested();
        var backgroundScheduler = GetScheduler(context, methodSymbol, attributeData, ReactiveCommandRules.BackgroundSchedulerArgument);
        var runInBackground = backgroundScheduler is not null || attributeData.GetNamedArgument<bool>(RunInBackground);
        token.ThrowIfCancellationRequested();
        var accessModifier = GetAccessModifier(attributeData);
        token.ThrowIfCancellationRequested();
        using var builder = ArrayBuilder<DiagnosticInfo>.Rent();
        var methodSyntax = (MethodDeclarationSyntax)context.TargetNode;
        context.GetForwardedAttributes(builder, methodSymbol, methodSyntax.AttributeLists, token, out var forwardedPropertyAttributes);
        token.ThrowIfCancellationRequested();
        return new(
            TargetInfo.From(owner),
            GeneratedMemberNames.Escape(methodSymbol.Name),
            owner.GetMembers(methodSymbol.Name).Length > 1 || (signature.IsObservable && methodSymbol.ReturnType.IsValueType),
            signature,
            fieldName,
            canExecute,
            condition,
            outputScheduler,
            runInBackground,
            backgroundScheduler,
            forwardedPropertyAttributes,
            accessModifier,
            context.TargetNode.HasDocumentationComment() ? GetXmlDocumentation(methodSymbol, token) : string.Empty);
    }

    /// <summary>Checks the names that a new member cannot reuse in a partial type.</summary>
    /// <param name="owner">The type that declares the command.</param>
    /// <param name="name">The property or field to introduce.</param>
    /// <returns>Whether the name is already taken.</returns>
    private static bool HasMember(INamedTypeSymbol owner, string name) =>
        owner.Name == name || !owner.GetMembers(name).IsEmpty;

    /// <summary>Gets the generated command property's access modifier.</summary>
    /// <param name="attributeData">The command attribute.</param>
    /// <returns>The C# access-modifier text.</returns>
    private static string GetAccessModifier(AttributeData attributeData) =>
        attributeData.GetNamedArgument<int>("AccessModifier") switch
        {
            1 => "protected",
            InternalAccessibility => "internal",
            PrivateAccessibility => "private",
            ProtectedInternalAccessibility => "protected internal",
            PrivateProtectedAccessibility => "private protected",
            _ => "public",
        };

    /// <summary>Formats a method's XML documentation for insertion into generated source.</summary>
    /// <param name="methodSymbol">The documented method.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The formatted documentation, or an empty string.</returns>
    private static string GetXmlDocumentation(IMethodSymbol methodSymbol, CancellationToken token)
    {
        // Concat turns a missing comment into an empty one, which has no lines between the envelope to write.
        var xmlDocumentation = string.Concat(methodSymbol.GetDocumentationCommentXml(cancellationToken: token));
        var lines = xmlDocumentation.Split('\n');

        // The first and the last two lines are the <member> envelope around the documentation.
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

    /// <summary>Generates the partial declaration holding one type's commands.</summary>
    /// <param name="commands">The commands the type declares, all sharing one <see cref="TargetInfo"/>.</param>
    /// <param name="integration">The selected ReactiveUI API surface.</param>
    /// <returns>The file's text.</returns>
    private static string GenerateSource(EquatableArray<CommandInfo> commands, ReactiveUiIntegration integration)
    {
        var target = commands[0].TargetInfo;
        var writer = SourceWriter.Rent()
            .AutoGenerated()
            .BlankLine()
            .DisableWarningsEnableNullable()
            .BlankLine();

        var depth = writer.OpenNamespace(target.TargetNamespace) + writer.OpenContainingTypes(target.ParentInfo);
        _ = writer.OpenPartialType(target);
        var duplicates = FindDuplicateNames(commands.AsSpan());
        var first = true;
        foreach (var command in commands.AsSpan())
        {
            if (duplicates is not null && (duplicates.Contains(command.Signature.Name) || duplicates.Contains(command.FieldName)))
            {
                continue;
            }

            if (!first)
            {
                _ = writer.BlankLine();
            }

            first = false;
            WriteCommand(writer, command, integration);
        }

        return writer.CloseBlock()
            .CloseBlocks(depth)
            .RestoreNullableAndWarnings()
            .ToStringAndReturn();
    }

    /// <summary>Checks names after grouping so an unrelated edit never rescans the declaring type's symbols.</summary>
    /// <param name="commands">All commands on one type, including its partial declarations.</param>
    /// <returns>Only names claimed by multiple commands, or null if all are distinct.</returns>
    private static HashSet<string>? FindDuplicateNames(ReadOnlySpan<CommandInfo> commands)
    {
        if (commands.Length == 1)
        {
            return null;
        }

        HashSet<string>? duplicates = null;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var command in commands)
        {
            if (!names.Add(command.Signature.Name))
            {
                _ = (duplicates ??= [with(StringComparer.Ordinal)]).Add(command.Signature.Name);
            }

            if (!names.Add(command.FieldName))
            {
                _ = (duplicates ??= [with(StringComparer.Ordinal)]).Add(command.FieldName);
            }
        }

        return duplicates;
    }

    /// <summary>Writes the lazy backing field and command property.</summary>
    /// <param name="writer">The writer, at the level of the type's members.</param>
    /// <param name="commandInfo">The command.</param>
    /// <param name="integration">The selected ReactiveUI API surface.</param>
    private static void WriteCommand(SourceWriter writer, CommandInfo commandInfo, ReactiveUiIntegration integration)
    {
        var outputType = commandInfo.Signature.Output ?? integration.VoidTypeName;
        var inputType = commandInfo.Signature.Input ?? integration.VoidTypeName;

        _ = writer.Append("private ");
        WriteCommandType(writer, integration, inputType, outputType);
        _ = writer.Append("? ").Append(commandInfo.FieldName).EndStatement().BlankLine();

        if (!string.IsNullOrEmpty(commandInfo.XmlComment))
        {
            _ = writer.Lines(commandInfo.XmlComment!);
        }

        _ = writer.Line(GeneratedCodeAttribute).ExcludeFromCodeCoverage();
        foreach (var attribute in commandInfo.ForwardedPropertyAttributes.AsSpan())
        {
            _ = writer.Line(attribute);
        }

        _ = writer.Append(commandInfo.AccessModifier).Append(' ');
        WriteCommandType(writer, integration, inputType, outputType);
        _ = writer.Append(' ').Append(commandInfo.Signature.Name)
            .Append(" { get => ").Append(commandInfo.FieldName)
            .Append(" ??= ").Append(integration.Namespace).Append('.').Append(ReactiveCommand).Append(GetCommandFactoryMethod(commandInfo));
        WriteGenericTypeArguments(writer, commandInfo, inputType, outputType);
        _ = writer.Append('(');
        WriteExecuteArgument(writer, commandInfo);
        WriteCanExecuteArgument(writer, commandInfo, integration);
        WriteSchedulerArguments(writer, commandInfo);
        _ = writer.Line("); }");
    }

    /// <summary>Writes a method group when possible, or a typed lambda to select or adapt the command method.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="commandInfo">The command.</param>
    /// <remarks>
    /// The lambda's parameters are typed, so it selects the same factory overload the method group would:
    /// <c>(T p, CancellationToken ct) =&gt; Task.Run(() =&gt; M(p, ct), ct)</c>.
    /// </remarks>
    private static void WriteExecuteArgument(SourceWriter writer, CommandInfo commandInfo)
    {
        var signature = commandInfo.Signature;
        var startTask = signature.IsTask && commandInfo.RunInBackground;
        if (!startTask && !signature.IsValueTask && !commandInfo.NeedsLambda)
        {
            _ = writer.Append(commandInfo.MethodName);
            return;
        }

        var parameters = LambdaParameters(commandInfo.MethodName);
        WriteArguments(writer, signature, parameters, declare: true);
        _ = writer.Append(" => ");
        if (startTask)
        {
            _ = writer.Append(TaskRun).Append("(() => ");
        }

        _ = writer.Append(commandInfo.MethodName);
        WriteArguments(writer, signature, parameters, declare: false);
        if (signature.IsValueTask)
        {
            _ = writer.Append(".AsTask()");
        }

        if (!startTask)
        {
            return;
        }

        if (signature.HasCancellationToken)
        {
            _ = writer.Append(", ").Append(parameters.Token);
        }

        _ = writer.Append(')');
    }

    /// <summary>Chooses lambda parameters that leave the command method visible inside the lambda.</summary>
    /// <param name="methodName">The method the lambda calls.</param>
    /// <returns>The names to use in the declaration, invocation and background task.</returns>
    private static (string Input, string Token) LambdaParameters(string methodName) =>
        (methodName == "p" ? "input" : "p", methodName == "ct" ? "token" : "ct");

    /// <summary>Writes the lambda parameters or the corresponding invocation arguments in the same order.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="signature">The command signature.</param>
    /// <param name="parameters">The names chosen for this lambda.</param>
    /// <param name="declare">Whether to declare the parameters with explicit types.</param>
    private static void WriteArguments(SourceWriter writer, in ReactiveCommandSignature signature, (string Input, string Token) parameters, bool declare)
    {
        _ = writer.Append('(');
        if (signature.Input is { } input)
        {
            if (declare)
            {
                _ = writer.Append(input).Append(' ');
            }

            _ = writer.Append(parameters.Input);
        }

        if (signature.HasCancellationToken)
        {
            if (signature.Input is not null)
            {
                _ = writer.Append(", ");
            }

            if (declare)
            {
                _ = writer.Append(CancellationTokenType).Append(' ');
            }

            _ = writer.Append(parameters.Token);
        }

        _ = writer.Append(')');
    }

    /// <summary>Writes the closed command type, <c>{namespace}.ReactiveCommand&lt;{input}, {output}&gt;</c>.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="integration">The selected ReactiveUI API surface.</param>
    /// <param name="inputType">The command input type.</param>
    /// <param name="outputType">The command output type.</param>
    private static void WriteCommandType(SourceWriter writer, ReactiveUiIntegration integration, string inputType, string outputType) =>
        _ = writer.Append(integration.Namespace).Append('.').Append(ReactiveCommand)
            .Append('<').Append(inputType).Append(", ").Append(outputType).Append('>');

    /// <summary>Writes the factory call's type arguments, which only a command taking a parameter needs.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="commandInfo">The command.</param>
    /// <param name="inputType">The command input type.</param>
    /// <param name="outputType">The command output type.</param>
    private static void WriteGenericTypeArguments(SourceWriter writer, CommandInfo commandInfo, string inputType, string outputType)
    {
        if (commandInfo.Signature.Input is null)
        {
            return;
        }

        _ = writer.Append('<').Append(inputType);
        if (commandInfo.Signature.Output is not null)
        {
            _ = writer.Append(", ").Append(outputType);
        }

        _ = writer.Append('>');
    }

    /// <summary>Writes the optional background- and output-scheduler arguments of a command factory call.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="commandInfo">The command.</param>
    /// <remarks>
    /// <c>CreateRunInBackground</c> takes the background scheduler before the output scheduler, so a synchronous
    /// background command names it, as <see langword="null"/> for ReactiveUI's default, whenever either is set.
    /// ReactiveUI has no overload taking only the execute delegate and a background scheduler, so that call also
    /// names a <see langword="null"/> can-execute.
    /// </remarks>
    private static void WriteSchedulerArguments(SourceWriter writer, CommandInfo commandInfo)
    {
        var hasOutputScheduler = !string.IsNullOrEmpty(commandInfo.OutputScheduler);
        if (commandInfo.RunInBackground && !commandInfo.Signature.IsTask && !commandInfo.Signature.IsObservable
            && (hasOutputScheduler || !string.IsNullOrEmpty(commandInfo.BackgroundScheduler)))
        {
            if (!hasOutputScheduler && string.IsNullOrEmpty(commandInfo.CanExecuteObservableName))
            {
                _ = writer.Append(", canExecute: null");
            }

            _ = writer.Append(", backgroundScheduler: ").Append(commandInfo.BackgroundScheduler ?? "null");
        }

        if (!hasOutputScheduler)
        {
            return;
        }

        _ = writer.Append(", outputScheduler: ").Append(commandInfo.OutputScheduler);
    }

    /// <summary>Gets the ReactiveCommand factory method for the command shape.</summary>
    /// <param name="commandInfo">The command metadata.</param>
    /// <returns>The factory method name.</returns>
    private static string GetCommandFactoryMethod(CommandInfo commandInfo)
    {
        if (commandInfo.Signature.IsObservable)
        {
            return CreateO;
        }

        if (commandInfo.Signature.IsTask)
        {
            return CreateT;
        }

        return commandInfo.RunInBackground ? CreateB : Create;
    }

    /// <summary>Writes the optional can-execute argument of a command factory call.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="commandInfo">The command.</param>
    /// <param name="integration">The runtime providing property observation.</param>
    private static void WriteCanExecuteArgument(SourceWriter writer, CommandInfo commandInfo, ReactiveUiIntegration integration)
    {
        if (string.IsNullOrEmpty(commandInfo.CanExecuteObservableName))
        {
            return;
        }

        _ = writer.Append(", ");
        if (commandInfo.CanExecuteTypeInfo == CanExecuteTypeInfo.BooleanProperty)
        {
            _ = writer.Append(integration.ObservedProperty).Append(".Create(this, static vm => vm.").Append(commandInfo.CanExecuteObservableName)
                .Append(", static vm => vm.").Append(commandInfo.CanExecuteObservableName).Append(')');
            return;
        }

        _ = writer.Append(commandInfo.CanExecuteObservableName)
            .Append(commandInfo.CanExecuteTypeInfo == CanExecuteTypeInfo.MethodObservable ? "()" : null);
    }

    /// <summary>Gets the scheduler an attribute property names, as an expression generated code can use.</summary>
    /// <param name="context">The generator attribute context.</param>
    /// <param name="methodSymbol">The attributed command method.</param>
    /// <param name="attributeData">The command attribute.</param>
    /// <param name="argumentName">The attribute property naming the scheduler.</param>
    /// <returns>The scheduler expression, or <see langword="null"/> when none is named or the name does not resolve.</returns>
    /// <remarks>A name that does not resolve is reported by the command analyzer, which applies the same rules.</remarks>
    private static string? GetScheduler(
        in GeneratorAttributeSyntaxContext context,
        IMethodSymbol methodSymbol,
        AttributeData attributeData,
        string argumentName) =>
        attributeData.TryGetNamedArgument(argumentName, out string? name)
        && name is not null
        && ReactiveCommandRules.TryResolveScheduler(
            context.SemanticModel,
            context.TargetNode.SpanStart,
            methodSymbol.ContainingType,
            name,
            out var expression)
            ? expression
            : null;
}
