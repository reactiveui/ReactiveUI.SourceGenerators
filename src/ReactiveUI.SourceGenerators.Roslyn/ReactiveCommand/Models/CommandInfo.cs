// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators.Helpers;

namespace ReactiveUI.SourceGenerators.Models;

/// <summary>Contains the metadata needed to generate a reactive command.</summary>
/// <param name="TargetInfo">The enclosing type metadata.</param>
/// <param name="MethodName">The source method name.</param>
/// <param name="NeedsLambda">Whether a method group would leave the factory overload ambiguous or require boxing.</param>
/// <param name="Signature">The public command name, types and execution mode.</param>
/// <param name="FieldName">The private field that stores the command.</param>
/// <param name="CanExecuteObservableName">The optional can-execute member name.</param>
/// <param name="CanExecuteTypeInfo">The kind of can-execute member.</param>
/// <param name="OutputScheduler">The optional output scheduler expression.</param>
/// <param name="RunInBackground">Whether the method runs off the calling thread.</param>
/// <param name="BackgroundScheduler">The optional scheduler a synchronous background command runs on.</param>
/// <param name="ForwardedPropertyAttributes">Attributes copied to the generated property.</param>
/// <param name="AccessModifier">The generated property access modifier.</param>
/// <param name="XmlComment">XML documentation copied to the generated property.</param>
internal sealed record CommandInfo(
    TargetInfo TargetInfo,
    string MethodName,
    bool NeedsLambda,
    ReactiveCommandSignature Signature,
    string FieldName,
    string? CanExecuteObservableName,
    CanExecuteTypeInfo? CanExecuteTypeInfo,
    string? OutputScheduler,
    bool RunInBackground,
    string? BackgroundScheduler,
    EquatableArray<string> ForwardedPropertyAttributes,
    string AccessModifier,
    string? XmlComment);
