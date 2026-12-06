// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using Microsoft.CodeAnalysis.Text;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Tests view-for source generation.</summary>
public class IViewForGeneratorTests : TestBase<IViewForGenerator>
{
    /// <summary>The generated source count for four supported platform targets: one file per view.</summary>
    private const int SupportedPlatformGeneratedSourceCount = 4;

    /// <summary>The generated source count when no target can produce a view implementation.</summary>
    private const int NoViewImplementationGeneratedSourceCount = 0;

    /// <summary>Tests that the source generator correctly generates reactive properties.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task Basic()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System.Collections.ObjectModel;
                using System.Windows;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;

                namespace TestNs;

                [IViewFor<TestViewModel>]
                public partial class TestViewWpf : Window
                {
                    /// <summary>
                    /// Initializes a new instance of the <see cref="TestViewWpf"/> class.
                    /// </summary>
                    public TestViewWpf() => ViewModel = TestViewModel.Instance;
                }

                public partial class TestViewModel : ReactiveObject
                {
                    /// <summary>
                    /// Gets the instance of the test view model.
                    /// </summary>
                    public static TestViewModel Instance { get; } = new();

                    /// <summary>
                    /// Gets or sets the test property.
                    /// </summary>
                    public int TestProperty { get; set; }
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Verifies the platform-specific IViewFor source shapes without creating snapshots.</summary>
    /// <returns>A task representing the asynchronous assertion work.</returns>
    [Test]
    public async Task GeneratesPlatformSpecificSourcesForSupportedViewBases()
    {
        var generatedSources = RunIViewForGenerator(
            """
            using ReactiveUI.SourceGenerators;

            namespace System.Windows { public class Window { } }
            namespace System.Windows.Forms { public class UserControl { } }
            namespace Avalonia.Controls { public class UserControl { } }
            namespace Microsoft.Maui.Controls { public class ContentPage { } }

            namespace TestNs
            {
                public sealed class WpfViewModel { }
                public sealed class WinFormsViewModel { }
                public sealed class AvaloniaViewModel { }
                public sealed class MauiViewModel { }

                [IViewFor<WpfViewModel>]
                public partial class WpfView : System.Windows.Window { }

                [IViewFor<WinFormsViewModel>]
                public partial class WinFormsView : System.Windows.Forms.UserControl { }

                [IViewFor<AvaloniaViewModel>]
                public partial class AvaloniaView : Avalonia.Controls.UserControl { }

                [IViewFor<MauiViewModel>]
                public partial class MauiView : Microsoft.Maui.Controls.ContentPage { }
            }
            """);

        var wpfSource = GetGeneratedSource(generatedSources, "TestNs.WpfView.IViewFor.g.cs");
        var winFormsSource = GetGeneratedSource(generatedSources, "TestNs.WinFormsView.IViewFor.g.cs");
        var avaloniaSource = GetGeneratedSource(generatedSources, "TestNs.AvaloniaView.IViewFor.g.cs");
        var mauiSource = GetGeneratedSource(generatedSources, "TestNs.MauiView.IViewFor.g.cs");

        await Assert.That(generatedSources.Count).IsEqualTo(SupportedPlatformGeneratedSourceCount);
        await Assert.That(wpfSource.Contains("using System.Windows;", StringComparison.Ordinal)).IsTrue();
        await Assert.That(winFormsSource.Contains(
            "[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]",
            StringComparison.Ordinal)).IsTrue();
        await Assert.That(avaloniaSource.Contains(
            "AvaloniaProperty.Register<AvaloniaView, global::TestNs.AvaloniaViewModel>",
            StringComparison.Ordinal)).IsTrue();
        await Assert.That(mauiSource.Contains(
            "BindableProperty.Create(nameof(ViewModel), typeof(global::TestNs.MauiViewModel)",
            StringComparison.Ordinal)).IsTrue();
    }

    /// <summary>Verifies WinUI, Uno and string view models, and that no view registration is generated.</summary>
    /// <returns>A task representing the asynchronous assertion work.</returns>
    [Test]
    public async Task GeneratesWinUiAndUnoViewsWithoutRegistration()
    {
        var generatedSources = RunIViewForGenerator(
            """
            using ReactiveUI.SourceGenerators;

            namespace Microsoft.UI.Xaml.Controls { public class Page { } }
            namespace Windows.UI.Xaml.Controls { public class Page { } }

            namespace TestNs
            {
                public sealed class ViewModel { }

                [IViewFor<ViewModel>]
                public partial class WinUiView : Microsoft.UI.Xaml.Controls.Page { }

                [IViewFor("TestNs.ViewModel")]
                public partial class UnoView : Windows.UI.Xaml.Controls.Page { }

                [IViewFor("")]
                public partial class MissingViewModelView : Microsoft.UI.Xaml.Controls.Page { }
            }
            """);
        var winUiSource = GetGeneratedSource(generatedSources, "TestNs.WinUiView.IViewFor.g.cs");
        var unoSource = GetGeneratedSource(generatedSources, "TestNs.UnoView.IViewFor.g.cs");

        await Assert.That(winUiSource.Contains("using Microsoft.UI.Xaml;", StringComparison.Ordinal)).IsTrue();
        await Assert.That(unoSource.Contains("using Windows.UI.Xaml;", StringComparison.Ordinal)).IsTrue();
        await Assert.That(generatedSources.Any(static source => source.HintName.Contains("MissingViewModelView", StringComparison.Ordinal))).IsFalse();
        await Assert.That(generatedSources.Any(static source => source.SourceText.ToString().Contains("RegisterViewsForViewModelsSourceGenerated", StringComparison.Ordinal))).IsFalse();
    }

    /// <summary>Verifies unsupported and non-partial IViewFor targets do not emit view implementations.</summary>
    /// <returns>A task representing the asynchronous assertion work.</returns>
    [Test]
    public async Task DoesNotGenerateViewSourceForUnsupportedOrNonPartialTargets()
    {
        var generatedSources = RunIViewForGenerator(
            """
            using ReactiveUI.SourceGenerators;

            namespace TestNs
            {
                public sealed class ViewModel { }

                [IViewFor<ViewModel>]
                public partial class UnsupportedView { }

                [IViewFor<ViewModel>]
                public class NonPartialView { }
            }
            """);

        await Assert.That(generatedSources.Count).IsEqualTo(NoViewImplementationGeneratedSourceCount);
        await Assert.That(generatedSources.Any(static source => source.HintName.EndsWith(".IViewFor.g.cs", StringComparison.Ordinal))).IsFalse();
    }

    /// <summary>Verifies a view naming no view model, or a blank one, and a struct, get no implementation.</summary>
    /// <returns>A task representing the asynchronous assertion work.</returns>
    [Test]
    public async Task DoesNotGenerateViewSourceWhenNoViewModelIsNamed()
    {
        var generatedSources = RunIViewForGenerator(
            """
            using ReactiveUI.SourceGenerators;

            namespace System.Windows { public class Window { } }

            namespace TestNs
            {
                [IViewFor]
                public partial class MissingView : System.Windows.Window { }

                [IViewFor(null)]
                public partial class NullView : System.Windows.Window { }

                [IViewFor(" ")]
                public partial class BlankView : System.Windows.Window { }

                [IViewFor("TestNs.MissingView")]
                public partial struct StructView { }
            }
            """);

        await Assert.That(generatedSources.Count).IsEqualTo(NoViewImplementationGeneratedSourceCount);
    }

    /// <summary>Runs the IViewFor generator and returns its emitted sources for focused assertions.</summary>
    /// <param name="source">The consumer source text.</param>
    /// <returns>The generated source results.</returns>
    private static ImmutableArray<GeneratedSourceResult> RunIViewForGenerator(string source)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var compilation = CSharpCompilation.Create(
            "IViewForConsumer",
            [CSharpSyntaxTree.ParseText(SourceText.From(source, Encoding.UTF8), parseOptions)],
            TestCompilationReferences.CreatePortableDefault(),
            new(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create([new IViewForGenerator()]).WithUpdatedParseOptions(parseOptions);
        driver = driver.RunGenerators(compilation);

        return driver.GetRunResult().Results.Single().GeneratedSources;
    }

    /// <summary>Gets one generated source by its stable hint name.</summary>
    /// <param name="generatedSources">The sources emitted by the generator.</param>
    /// <param name="hintName">The source hint name to find.</param>
    /// <returns>The generated source text.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the input is not valid.</exception>
    private static string GetGeneratedSource(ImmutableArray<GeneratedSourceResult> generatedSources, string hintName)
    {
        foreach (var source in generatedSources)
        {
            if (source.HintName == hintName)
            {
                return source.SourceText.ToString();
            }
        }

        throw new InvalidOperationException($"The IViewFor generator did not produce '{hintName}'.");
    }
}
