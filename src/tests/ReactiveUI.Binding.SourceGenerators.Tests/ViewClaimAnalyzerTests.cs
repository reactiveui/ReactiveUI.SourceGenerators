// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

extern alias analyzer;

using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Covers RXUIBIND024, two views for one view model and contract, within a project and across assemblies.</summary>
public class ViewClaimAnalyzerTests
{
    /// <summary>The diagnostic for competing views.</summary>
    private const string CompetingViews = "RXUIBIND024";

    /// <summary>How many views claim one request in the clash of three.</summary>
    private const int ThreeViews = 3;

    /// <summary>How many diagnostics two clashing views give.</summary>
    private const int TwoViews = 2;

    /// <summary>The attributes and view base every source here uses.</summary>
    private const string Prelude = """
        using System;
        using ReactiveUI.Binding;
        using ReactiveUI.SourceGenerators;

        namespace ReactiveUI.SourceGenerators
        {
            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            internal sealed class RegisterViewAttribute : Attribute
            {
                public string Contract { get; set; }

                public bool IsSingleton { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            internal sealed class RegisterViewAttribute<T> : Attribute
            {
                public string Contract { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class)]
            internal sealed class IViewForAttribute<T> : Attribute
            {
            }
        }

        """;

    /// <summary>A view base, declared once in each compilation that needs it.</summary>
    private const string ViewBase = """
        namespace TestApp
        {
            public class ViewBase<T> : IViewFor<T>
                where T : class
            {
                public T ViewModel { get; set; }

                object IViewFor.ViewModel
                {
                    get => ViewModel;
                    set => ViewModel = (T)value;
                }
            }
        }

        """;

    /// <summary>A library with one view under no contract and one under a contract.</summary>
    private const string Library = """
        using ReactiveUI.Binding;

        namespace Lib
        {
            public class SharedViewModel { }

            public class LibraryViewModel : SharedViewModel { }

            public class LibraryView : IViewFor<SharedViewModel>
            {
                public SharedViewModel ViewModel { get; set; }

                object IViewFor.ViewModel
                {
                    get => ViewModel;
                    set => ViewModel = (SharedViewModel)value;
                }
            }

            [ViewContract("print")]
            public class LibraryPrintView : IViewFor<SharedViewModel>
            {
                public SharedViewModel ViewModel { get; set; }

                object IViewFor.ViewModel
                {
                    get => ViewModel;
                    set => ViewModel = (SharedViewModel)value;
                }
            }
        }
        """;

    /// <summary>Marked with marked, marked with unmarked and unmarked with unmarked are each reported, naming the winner.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task EachKindOfClash_NamesBothViewsAndTheWinner()
    {
        const string Source = """
            namespace TestApp
            {
                public class Both { }
                public class Mixed { }
                public class Plain { }

                [RegisterView] public class BZ : ViewBase<Both> { }
                [RegisterView] public class BA : ViewBase<Both> { }

                public class MA : ViewBase<Mixed> { }
                [RegisterView] public class MZ : ViewBase<Mixed> { }

                [IViewFor<Plain>] public partial class PAttribute { }
                public class PFirst : ViewBase<Plain> { }
                public class PSecond : ViewBase<Plain> { }
            }
            """;

        var messages = await MessagesAsync(Prelude + ViewBase + Source);

        await Assert.That(messages).Contains(
            "'TestApp.BA' and 'TestApp.BZ' are both views for 'TestApp.Both' with no contract, and 'TestApp.BZ' wins. Give one of them its own contract, or remove its registration.");
        await Assert.That(messages).Contains(
            "'TestApp.MA' and 'TestApp.MZ' are both views for 'TestApp.Mixed' with no contract, and 'TestApp.MZ' wins. Give one of them its own contract, or remove its registration.");
        await Assert.That(messages).Contains(
            "'TestApp.PAttribute' and 'TestApp.PFirst' are both views for 'TestApp.Plain' with no contract, and 'TestApp.PFirst' wins. Give one of them its own contract, or remove its registration.");
        await Assert.That(messages.Count(static m => m.Contains("'TestApp.Plain'", StringComparison.Ordinal))).IsEqualTo(ThreeViews);
    }

    /// <summary>A contract on <c>[RegisterView]</c> keeps views apart, and one shared by two views does not.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RegisterViewContract_DecidesWhetherViewsClash()
    {
        const string Source = """
            namespace TestApp
            {
                public class Home { }
                public class Base { }
                public class Derived : Base { }

                public class HomeView : ViewBase<Home> { }
                [RegisterView<Home>(Contract = "compact")] public class CompactHomeView : ViewBase<Home> { }
                [ViewContract("print"), RegisterView<Home>(Contract = "print")] public class PrintView : ViewBase<Home> { }
                [ExcludeFromViewRegistration, RegisterView(Contract = "print")] public class OtherPrintView : ViewBase<Home> { }
                [RegisterView(Contract = "twice"), RegisterView(Contract = "twice")] public class TwiceView : ViewBase<Home> { }
                [ExcludeFromViewRegistration] public class HiddenView : ViewBase<Home> { }
                [RegisterView] public abstract class AbstractView : ViewBase<Home> { }
                [RegisterView] public class OpenView<T> : ViewBase<Home> { }

                [RegisterView] public class BaseView : ViewBase<Base> { }
                [RegisterView] public class DerivedView : ViewBase<Derived> { }
            }
            """;

        var messages = await MessagesAsync(Prelude + ViewBase + Source);

        await Assert.That(messages.Length).IsEqualTo(TwoViews);
        await Assert.That(messages[0]).Contains("under the contract 'print', and 'TestApp.PrintView' wins");
    }

    /// <summary>A marked view takes its view model from <c>[IViewFor]</c> when its source implements no interface.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MarkedViewDeclaredByAttribute_ClashesOnTheViewModelTheAttributeNames()
    {
        const string Source = """
            namespace TestApp
            {
                public class Named { }

                [RegisterView, IViewFor<Named>] public partial class AttributeView { }
                public class PlainView : ViewBase<Named> { }

                [RegisterView] public class NoViewModel { }
            }
            """;

        var messages = await MessagesAsync(Prelude + ViewBase + Source);

        await Assert.That(messages.Length).IsEqualTo(TwoViews);
        await Assert.That(messages[0]).Contains("'TestApp.AttributeView' and 'TestApp.PlainView' are both views for 'TestApp.Named'");
        await Assert.That(messages[0]).Contains("and 'TestApp.AttributeView' wins");
    }

    /// <summary>Of two unmarked views in different files, the one in the earlier file wins.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task UnmarkedViewsInTwoFiles_TheEarlierFileWins()
    {
        const string First = "namespace TestApp { public class Vm { } public class Earlier : ViewBase<Vm> { } }";
        const string Second = "using ReactiveUI.Binding; namespace TestApp { public class Later : ViewBase<Vm> { } }";
        var compilation = TestHelper.CreateCompilation(Prelude + ViewBase + First, LanguageVersion.CSharp12);
        compilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(Second, TestHelper.ParseOptionsFor(LanguageVersion.CSharp12)));

        var diagnostics = await AnalyzeAsync(compilation);

        await Assert.That(diagnostics.Length).IsEqualTo(TwoViews);
        foreach (var diagnostic in diagnostics)
        {
            await Assert.That(diagnostic.GetMessage(CultureInfo.InvariantCulture)).Contains("and 'TestApp.Earlier' wins");
        }
    }

    /// <summary>A view of this project that a referenced assembly also has is reported against that assembly.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SameViewModelAsAReferencedAssembly_IsReported()
    {
        const string Source = """
            namespace TestApp
            {
                public class OwnView : ViewBase<Lib.SharedViewModel> { }
                [RegisterView(Contract = "own")] public class ContractView : ViewBase<Lib.SharedViewModel> { }
                [RegisterView(Contract = "print")] public class PrintView : ViewBase<Lib.SharedViewModel> { }
                public class DerivedView : ViewBase<Lib.LibraryViewModel> { }
            }
            """;

        var diagnostics = await AnalyzeAsync(Consumer(Source, LibraryReference(Library)));

        await Assert.That(diagnostics.Select(static d => d.GetMessage(CultureInfo.InvariantCulture))).IsEquivalentTo(
            [
                "'TestApp.OwnView' and 'Lib.LibraryView' from 'Lib' are both views for 'Lib.SharedViewModel' with no contract, "
                    + "and the assembly that loads last wins. Give one of them its own contract, or remove its registration.",
                "'TestApp.PrintView' and 'Lib.LibraryPrintView' from 'Lib' are both views for 'Lib.SharedViewModel' under the contract 'print', "
                    + "and the assembly that loads last wins. Give one of them its own contract, or remove its registration.",
            ]);
        await Assert.That(diagnostics[0].Id).IsEqualTo(CompetingViews);
    }

    /// <summary>Records are ignored when they are not views, and assemblies without ReactiveUI are not read.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ReferencedAssembliesWithoutUsableRecords_AreNotReported()
    {
        const string Unrelated = """
            [assembly: System.Reflection.AssemblyMetadata("ReactiveUI.Binding.View", "global::Lib.SharedViewModel|global::Lib.LibraryView|")]

            namespace Plain { public class Nothing { } }
            """;
        const string Malformed = """
            [assembly: System.Reflection.AssemblyMetadata("ReactiveUI.Binding.View", "not a record")]
            [assembly: System.Reflection.AssemblyMetadata("Other.Key", "value")]
            [assembly: System.CLSCompliant(false)]

            namespace Bad { public class Holder : ReactiveUI.Binding.IViewFor<string> { public string ViewModel { get; set; } object ReactiveUI.Binding.IViewFor.ViewModel { get; set; } } }
            """;
        const string Source = """
            namespace TestApp
            {
                public class OwnViewModel { }
                public class OwnView : ViewBase<OwnViewModel> { }
            }
            """;

        var diagnostics = await AnalyzeAsync(Consumer(Source, Emit(Unrelated, nameof(Unrelated)), Emit(Malformed, nameof(Malformed))));

        await Assert.That(diagnostics).IsEmpty();
    }

    /// <summary>Creates the project being analysed.</summary>
    /// <param name="source">The project's own views.</param>
    /// <param name="references">The assemblies it references beside the default ones.</param>
    /// <returns>The compilation.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static Compilation Consumer(string source, params MetadataReference[] references) =>
        TestHelper.CreateCompilation(Prelude + ViewBase + source, LanguageVersion.CSharp12).AddReferences(references);

    /// <summary>Compiles a library with the binding generator, as a referenced project is built.</summary>
    /// <param name="source">The library's source.</param>
    /// <returns>A reference to the emitted assembly.</returns>
    private static PortableExecutableReference LibraryReference(string source)
    {
        var compilation = TestHelper.CreateCompilation(source, TestHelper.ParseOptionsFor(LanguageVersion.CSharp12), false, "Lib", []);
        return EmitImage(TestHelper.RunGenerator(compilation, LanguageVersion.CSharp12, "Lib", false).OutputCompilation);
    }

    /// <summary>Compiles a library without the generator.</summary>
    /// <param name="source">The library's source.</param>
    /// <param name="assemblyName">The assembly name.</param>
    /// <returns>A reference to the emitted assembly.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static PortableExecutableReference Emit(string source, string assemblyName) =>
        EmitImage(TestHelper.CreateCompilation(source, TestHelper.ParseOptionsFor(LanguageVersion.CSharp12), false, assemblyName, []));

    /// <summary>Emits a library and references the emitted image.</summary>
    /// <param name="compilation">The library.</param>
    /// <returns>A reference to the emitted assembly.</returns>
    /// <exception cref="InvalidOperationException">The library does not compile.</exception>
    private static PortableExecutableReference EmitImage(Compilation compilation)
    {
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        return emitted.Success
            ? MetadataReference.CreateFromImage(stream.ToArray())
            : throw new InvalidOperationException(string.Join(Environment.NewLine, emitted.Diagnostics));
    }

    /// <summary>Runs the analyzer over a compilation.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <returns>The competing view diagnostics, in source order.</returns>
    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(Compilation compilation)
    {
        var diagnostics = await compilation
            .WithAnalyzers([new analyzer::ReactiveUI.Binding.Analyzer.Analyzers.ServiceLocatorViewAnalyzer()])
            .GetAnalyzerDiagnosticsAsync();
        return [.. diagnostics.Where(static d => d.Id == CompetingViews).OrderBy(static d => d.Location.SourceSpan.Start)];
    }

    /// <summary>Runs the analyzer over one source and reads the messages.</summary>
    /// <param name="source">The source.</param>
    /// <returns>The messages, in source order.</returns>
    private static async Task<ImmutableArray<string>> MessagesAsync(string source)
    {
        var diagnostics = await AnalyzeAsync(TestHelper.CreateCompilation(source, LanguageVersion.CSharp12));
        return [.. diagnostics.Select(static d => d.GetMessage(CultureInfo.InvariantCulture))];
    }
}
