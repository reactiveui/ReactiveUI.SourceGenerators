// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Unit tests for <see cref="ViewRegistrationAnalyzer" />.</summary>
public sealed class ViewRegistrationAnalyzerTests
{
    /// <summary>The diagnostic for view attributes that disagree.</summary>
    private const string Disagree = "RXUISG0029";

    /// <summary>The diagnostic for an ambiguous view model.</summary>
    private const string AmbiguousViewModel = "RXUISG0030";

    /// <summary>Stand-ins for the attributes and interface the rules read by name.</summary>
    private const string Prelude = """
        using System;
        using ReactiveUI.Binding;
        using ReactiveUI.SourceGenerators;

        namespace ReactiveUI.SourceGenerators
        {
            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            public sealed class RegisterViewAttribute : Attribute
            {
                public string Contract { get; set; }

                public bool IsSingleton { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            public sealed class RegisterViewAttribute<T> : Attribute
            {
                public string Contract { get; set; }

                public bool IsSingleton { get; set; }
            }

            public sealed class IViewForAttribute<T> : Attribute { }
        }

        namespace ReactiveUI.Binding
        {
            public interface IViewFor<T> { }

            public sealed class ViewContractAttribute : Attribute { public ViewContractAttribute(string contract) { } }

            public sealed class SingleInstanceViewAttribute : Attribute { }

            public sealed class ExcludeFromViewRegistrationAttribute : Attribute { }
        }

        namespace Unrelated
        {
            public sealed class ViewContractAttribute : Attribute { public ViewContractAttribute(string contract) { } }

            public sealed class RegisterViewAttribute : Attribute { }
        }

        public class First { }
        public class Second { }

        """;

    /// <summary>Each disagreement is reported once, with the view, the view model and the contract.</summary>
    /// <param name="view">The view declaration.</param>
    /// <param name="expected">Text the message holds.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(
        "[RegisterView(Contract = \"a\"), ViewContract(\"b\")] class V : IViewFor<First> { }",
        "'V' is registered for 'First' under the contract 'a' by [RegisterView] and under the contract 'b' by [ViewContract]")]
    [Arguments(
        "[RegisterView, ViewContract(\"b\")] class V : IViewFor<First> { }",
        "'V' is registered for 'First' with no contract by [RegisterView] and under the contract 'b' by [ViewContract]")]
    [Arguments(
        "[RegisterView, SingleInstanceView] class V : IViewFor<First> { }",
        "'V' has [SingleInstanceView], but [RegisterView] for 'First' with no contract creates a new view")]
    [Arguments(
        "[RegisterView<Second>, ExcludeFromViewRegistration] class V : IViewFor<First> { }",
        "'V' is still registered for 'Second' with no contract")]
    [Arguments(
        "[RegisterView(Contract = \"a\", IsSingleton = true), RegisterView(Contract = \"a\")] class V : IViewFor<First> { }",
        "'V' is registered for 'First' under the contract 'a' both as a singleton and as a new view")]
    public async Task ReportsAttributesThatDisagree(string view, string expected)
    {
        var reported = await AnalyzeAsync(view);

        await Assert.That(reported.Count).IsEqualTo(1);
        await Assert.That(reported[0].Id).IsEqualTo(Disagree);
        await Assert.That(reported[0].GetMessage(CultureInfo.InvariantCulture)).Contains(expected);
    }

    /// <summary>A plain <c>[RegisterView]</c> on a view of two view models is reported.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ReportsAnAmbiguousViewModel()
    {
        var reported = await AnalyzeAsync("[RegisterView] class V : IViewFor<First>, IViewFor<Second> { }");

        await Assert.That(reported.Count).IsEqualTo(1);
        await Assert.That(reported[0].Id).IsEqualTo(AmbiguousViewModel);
        await Assert.That(reported[0].GetMessage(CultureInfo.InvariantCulture))
            .Contains("'V' is a view for both 'First' and 'Second', and [RegisterView] registers it for 'First' only.");
    }

    /// <summary>Attributes that agree, unmarked views and views that get no registration are not reported.</summary>
    /// <param name="view">The view declaration.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("[RegisterView] class V : IViewFor<First> { }")]
    [Arguments("[RegisterView(Contract = \"a\"), ViewContract(\"a\")] class V : IViewFor<First> { }")]
    [Arguments("[RegisterView(IsSingleton = true), SingleInstanceView] class V : IViewFor<First> { }")]
    [Arguments("[RegisterView(Contract = \"a\"), ExcludeFromViewRegistration] class V : IViewFor<First> { }")]
    [Arguments("[RegisterView(Contract = \"a\", IsSingleton = true), RegisterView(Contract = \"b\")] class V : IViewFor<First> { }")]
    [Arguments("[RegisterView, RegisterView<Second>] class V : IViewFor<First>, IViewFor<Second> { }")]
    [Arguments("[RegisterView, IViewFor<First>] class V { }")]
    [Arguments("[RegisterView] class V { }")]
    [Arguments("[RegisterView, ViewContract(\"b\"), SingleInstanceView] class V { }")]
    [Arguments("[RegisterView(IsSingleton = false)] class V : IViewFor<First> { }")]
    [Arguments("[RegisterView(IsSingleton = null)] class V : IViewFor<First> { }")]
    [Arguments("[RegisterView, Unrelated.ViewContract(\"b\")] class V : IViewFor<First> { }")]
    [Arguments("[Unrelated.RegisterView, ViewContract(\"b\")] class V : IViewFor<First> { }")]
    [Arguments("[ViewContract(\"b\"), SingleInstanceView] class V : IViewFor<First> { }")]
    [Arguments("[RegisterView, ViewContract(\"b\")] abstract class V : IViewFor<First> { }")]
    [Arguments("[RegisterView, ViewContract(\"b\")] class V<T> : IViewFor<First> { }")]
    public async Task DoesNotReportAttributesThatAgree(string view) =>
        await Assert.That(await AnalyzeAsync(view)).IsEmpty();

    /// <summary>A null analysis context is rejected.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task InitializeRejectsANullViewContext() =>
        await Assert.That(static () => new ViewRegistrationAnalyzer().Initialize(null!)).Throws<ArgumentNullException>();

    /// <summary>Analyzes one view declaration.</summary>
    /// <param name="view">The declaration.</param>
    /// <returns>The diagnostics.</returns>
    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string view)
    {
        var compilation = CSharpCompilation.Create(
            nameof(ViewRegistrationAnalyzerTests),
            [CSharpSyntaxTree.ParseText(Prelude + view, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13))],
            TestCompilationReferences.CreateForAssemblies(typeof(object).Assembly),
            new(OutputKind.DynamicallyLinkedLibrary));
        return await compilation.WithAnalyzers([new ViewRegistrationAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}
