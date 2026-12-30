// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators.Android;
using ReactiveUI.SourceGenerators.Helpers;
using ReactiveUI.SourceGenerators.WinForms;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Verifies that an edit reruns only the per-type steps whose models it changed.</summary>
/// <remarks>
/// Each generator groups its models per type and writes each type's file from its own output, so the driver can compare a
/// type's models with the last run's and skip the type when they are equal. The tests run a driver with step tracking,
/// edit one tree, and read the reason each tracked output was produced.
/// </remarks>
public class IncrementalCachingTests
{
    /// <summary>A file no generator reads, edited to show unrelated edits cache every step.</summary>
    private const string UnrelatedSource = "namespace Other { public class Unrelated { public int Value => 1; } }";

    /// <summary>The number of types each test source declares for the generator.</summary>
    private const int TypeCount = 2;

    /// <summary>An unrelated edit leaves every <c>[Reactive]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ReactiveCachesPerType() => AssertCachesPerType(
        new ReactiveGenerator(),
        TrackingNames.ReactiveFieldTypes,
        """
        using ReactiveUI;
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        public partial class First : ReactiveObject { [Reactive] private int _alpha; }
        public partial class Second : ReactiveObject { [Reactive] private int _beta; }
        """,
        "_alpha;",
        "_gamma;");

    /// <summary>An unrelated edit leaves every <c>[ReactiveCommand]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ReactiveCommandCachesPerType() => AssertCachesPerType(
        new ReactiveCommandGenerator(),
        TrackingNames.ReactiveCommandTypes,
        """
        using ReactiveUI;
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        public partial class First : ReactiveObject { [ReactiveCommand] private void Save() { } }
        public partial class Second : ReactiveObject { [ReactiveCommand] private void Load() { } }
        """,
        "Save()",
        "Store()");

    /// <summary>A command name override invalidates only its owner's guarded command output.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task GuardedCommandsCacheByName() => AssertCachesPerType(
        new ReactiveCommandGenerator(),
        TrackingNames.ReactiveCommandTypes,
        """
        using ReactiveUI;
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        public partial class First : ReactiveObject
        {
            public System.IObservable<bool> Ready => null!;
            [ReactiveCommand(Name = "Persist", CanExecute = nameof(Ready), AwaitValueTask = true)]
            private System.Threading.Tasks.ValueTask SaveAsync() => default;
        }
        public partial class Second : ReactiveObject { [ReactiveCommand] private void Load() { } }
        """,
        "Persist",
        "Store");

    /// <summary>An unrelated edit leaves every <c>[ReactiveCollection]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ReactiveCollectionCachesPerType() => AssertCachesPerType(
        new ReactiveCollectionGenerator(),
        TrackingNames.ReactiveCollectionTypes,
        """
        using System.Collections.ObjectModel;
        using ReactiveUI;
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        public partial class First : ReactiveObject { [ReactiveCollection] private ObservableCollection<int> _alpha = []; }
        public partial class Second : ReactiveObject { [ReactiveCollection] private ObservableCollection<int> _beta = []; }
        """,
        "_alpha",
        "_gamma");

    /// <summary>Changing an initializer affects user storage only. Both generated collection types remain cached.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ReactiveCollectionIgnoresInitializerEdits() => AssertCachesPerType(
        new ReactiveCollectionGenerator(),
        TrackingNames.ReactiveCollectionTypes,
        """
        using System.Collections.ObjectModel;
        using ReactiveUI;
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        public partial class First : ReactiveObject { [ReactiveCollection] private ObservableCollection<int> _alpha = [1]; }
        public partial class Second : ReactiveObject { [ReactiveCollection] private ObservableCollection<int> _beta = []; }
        """,
        "[1]",
        "[2]",
        TypeCount);

    /// <summary>An unrelated edit leaves every <c>[BindableDerivedList]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task BindableDerivedListCachesPerType() => AssertCachesPerType(
        new BindableDerivedListGenerator(),
        TrackingNames.BindableDerivedListTypes,
        """
        using System.Collections.ObjectModel;
        using ReactiveUI;
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        public partial class First : ReactiveObject { [BindableDerivedList] private ReadOnlyObservableCollection<int>? _alpha; }
        public partial class Second : ReactiveObject { [BindableDerivedList] private ReadOnlyObservableCollection<int>? _beta; }
        """,
        "_alpha",
        "_gamma");

    /// <summary>An unrelated edit leaves every <c>[IReactiveObject]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ReactiveObjectCachesPerType() => AssertCachesPerType(
        new ReactiveObjectGenerator(),
        TrackingNames.ReactiveObjectTypes,
        """
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        [IReactiveObject] public partial class First { }
        [IReactiveObject] public partial class Second { }
        """,
        "partial class First",
        "partial class Third");

    /// <summary>An unrelated edit leaves every <c>[IViewFor]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ViewForCachesPerType() => AssertCachesPerType(
        new IViewForGenerator(),
        TrackingNames.ViewForTypes,
        """
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        public sealed class FirstViewModel { }
        public sealed class SecondViewModel { }
        [IViewFor<FirstViewModel>] public partial class FirstView : System.Windows.Window { }
        [IViewFor<SecondViewModel>] public partial class SecondView : System.Windows.Window { }
        """,
        "partial class FirstView",
        "partial class ThirdView");

    /// <summary>An unrelated edit leaves every <c>[RoutedControlHost]</c> host cached.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task RoutedControlHostCachesPerType() => AssertCachesPerType(
        new RoutedControlHostGenerator(),
        TrackingNames.RoutedControlHosts,
        """
        using ReactiveUI.SourceGenerators.WinForms;
        namespace TestNs;
        [RoutedControlHost("System.Windows.Forms.UserControl")] public partial class FirstHost { }
        [RoutedControlHost("System.Windows.Forms.UserControl")] public partial class SecondHost { }
        """,
        "partial class FirstHost",
        "partial class ThirdHost");

    /// <summary>An unrelated edit leaves every <c>[AutoPersist]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task AutoPersistCachesPerType() => AssertCachesPerType(
        new AutoPersistGenerator(),
        TrackingNames.AutoPersistTypes,
        """
        using System.Runtime.Serialization;
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        [DataContract, AutoPersist] public partial class FirstState { [DataMember] public int Alpha { get; set; } }
        [DataContract, AutoPersist] public partial class SecondState { [DataMember] public int Beta { get; set; } }
        """,
        "Alpha",
        "Gamma");

    /// <summary>An unrelated edit leaves every <c>[ReactiveValidation]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ReactiveValidationCachesPerType() => AssertCachesPerType(
        new ReactiveValidationGenerator(),
        TrackingNames.ReactiveValidationTypes,
        """
        using ReactiveUI.SourceGenerators;
        namespace TestNs;
        [ReactiveValidation] public partial class FirstValidated { }
        [ReactiveValidation] public partial class SecondValidated { }
        """,
        "partial class FirstValidated",
        "partial class ThirdValidated");

    /// <summary>An unrelated edit leaves every <c>[WireUpControls]</c> type cached; editing one type reruns only that type.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task WireUpControlsCachesPerType() => AssertCachesPerType(
        new WireUpControlsGenerator(),
        TrackingNames.WireUpControlsTypes,
        """
        using ReactiveUI.SourceGenerators.Android;
        namespace Android.Views { public class View { } }
        namespace TestNs;
        [WireUpControls] public partial class FirstScreen { }
        [WireUpControls] public partial class SecondScreen { }
        """,
        "partial class FirstScreen",
        "partial class ThirdScreen");

    /// <summary>Runs a generator, then reruns it after an unrelated edit and after an edit to one of two types.</summary>
    /// <param name="generator">The generator.</param>
    /// <param name="stepName">The tracking name of the generator's per-type step.</param>
    /// <param name="source">Source declaring two types the generator writes for, the first of which is edited.</param>
    /// <param name="find">Text in the first type to change.</param>
    /// <param name="replace">Its replacement, which changes the first type's model.</param>
    /// <param name="expectedReused">The number of unchanged models after the edit.</param>
    /// <returns>A task to monitor the async.</returns>
    private static async Task AssertCachesPerType(IIncrementalGenerator generator, string stepName, string source, string find, string replace, int expectedReused = TypeCount - 1)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var generated = CSharpSyntaxTree.ParseText(source, parseOptions, path: "Types.cs");
        var unrelated = CSharpSyntaxTree.ParseText(UnrelatedSource, parseOptions, path: "Unrelated.cs");
        var stubs = CSharpSyntaxTree.ParseText(TestCompilationReferences.WindowsDesktopStubs, parseOptions, path: "Stubs.cs");
        Compilation compilation = CSharpCompilation.Create(
            "IncrementalCaching",
            [generated, unrelated, stubs],
            TestCompilationReferences.CreatePortableDefault(),
            new(OutputKind.DynamicallyLinkedLibrary));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [generator.AsSourceGenerator()],
            parseOptions: parseOptions,
            driverOptions: new(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation);
        await Assert.That(Reasons(driver, stepName).Count).IsEqualTo(TypeCount);

        // An edit to a tree no generator reads: every per-type output is reused as it was.
        var editedUnrelated = Microsoft.CodeAnalysis.Text.SourceText.From(UnrelatedSource.Replace("=> 1", "=> 2", StringComparison.Ordinal));
        var unrelatedEdit = compilation.ReplaceSyntaxTree(unrelated, unrelated.WithChangedText(editedUnrelated));
        var afterUnrelated = Reasons(driver.RunGenerators(unrelatedEdit), stepName);
        await Assert.That(CountReused(afterUnrelated)).IsEqualTo(TypeCount);

        // The edit affects the first type only when it changes a value the emitter needs.
        var relatedEdit = compilation.ReplaceSyntaxTree(generated, generated.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(source.Replace(find, replace, StringComparison.Ordinal))));
        var afterRelated = Reasons(driver.RunGenerators(relatedEdit), stepName);
        await Assert.That(CountReused(afterRelated)).IsEqualTo(expectedReused);
    }

    /// <summary>Counts the outputs the driver reused rather than produced again.</summary>
    /// <param name="reasons">The reasons each output was produced.</param>
    /// <returns>The number that were cached or unchanged.</returns>
    private static int CountReused(List<IncrementalStepRunReason> reasons)
    {
        var reused = 0;
        foreach (var reason in reasons)
        {
            if (reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)
            {
                reused++;
            }
        }

        return reused;
    }

    /// <summary>Reads the reason each output of a tracked step was produced in the driver's last run.</summary>
    /// <param name="driver">The driver.</param>
    /// <param name="stepName">The step's tracking name.</param>
    /// <returns>One reason per output.</returns>
    private static List<IncrementalStepRunReason> Reasons(GeneratorDriver driver, string stepName)
    {
        var reasons = new List<IncrementalStepRunReason>();
        foreach (var step in driver.GetRunResult().Results[0].TrackedSteps[stepName])
        {
            foreach (var (_, reason) in step.Outputs)
            {
                reasons.Add(reason);
            }
        }

        return reasons;
    }
}
