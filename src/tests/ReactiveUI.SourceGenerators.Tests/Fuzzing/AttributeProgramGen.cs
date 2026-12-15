// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using CultureInfo = System.Globalization.CultureInfo;
using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.SourceGenerator.Tests.Fuzzing;

/// <summary>CsCheck generators for programs that use every attribute this package's generators read.</summary>
/// <remarks>
/// A program is a set of snippets, each a complete set of top-level types that compiles on its own. <c>#</c> in a
/// snippet is replaced by a number unique within the program, so any two snippets can share a namespace.
/// </remarks>
internal static class AttributeProgramGen
{
    /// <summary>The placeholder a snippet uses for its unique number.</summary>
    private const string UniqueHole = "#";

    /// <summary>The most snippets a program holds.</summary>
    private const int MaxSnippets = 8;

    /// <summary>The using directives every program starts with.</summary>
    private const string Usings = """
        using System;
        using System.Collections.ObjectModel;
        using System.ComponentModel;
        using System.ComponentModel.DataAnnotations;
        using System.Runtime.Serialization;
        using System.Threading.Tasks;
        using ReactiveUI;
        using ReactiveUI.Binding;
        using ReactiveUI.SourceGenerators;
        using ReactiveUI.SourceGenerators.Android;
        using ReactiveUI.SourceGenerators.WinForms;
        """;

    /// <summary>The namespaces a program's types are declared in; the empty one is the global namespace.</summary>
    private static readonly string[] Namespaces = [string.Empty, "Fuzz", "Fuzz.Inner", "@class.@event", "Ünï.Code"];

    /// <summary>Assembly names, including ones that are not identifiers and ones that start with a digit.</summary>
    private static readonly string[] AssemblyNames = ["Fuzz", "My-App.1st", "Contoso.Views", "a", "class", "Ünï.App", "x..y"];

    /// <summary>Snippets for <c>[Reactive]</c>, <c>[IReactiveObject]</c>, commands and collections.</summary>
    private static readonly string[] ViewModelSnippets =
    [
        "public partial class Rx# : ReactiveObject { [Reactive] private int _count#; [Reactive] private string? _name#; }",
        "[IReactiveObject] public partial class Obj# { [Reactive] private int _value#; }",
        """
        public partial class Cmd# : ReactiveObject
        {
            [ReactiveCommand] private int Compute#() => 1;
            [ReactiveCommand] private Task SaveAsync#() => Task.CompletedTask;
            [ReactiveCommand] private void Run#(string text) { }
        }
        """,
        "public partial class Coll# : ReactiveObject { [ReactiveCollection] private ObservableCollection<int>? _items#; }",
        "public partial class Der# : ReactiveObject { [BindableDerivedList] private ReadOnlyObservableCollection<int>? _derived#; }",
        "public partial class Outer# { public partial class Nested# : ReactiveObject { [Reactive] private int _depth#; } }",
        "public partial class Gen#<T> : ReactiveObject { [Reactive] private T? _item#; }",
    ];

    /// <summary>
    /// Snippets for <c>[RegisterView]</c>, each with the view model it registers. They parse at C# 7.3, so they carry
    /// no nullable annotations; the compilation turns nullable on from C# 8.
    /// </summary>
    private static readonly string[] RegisterViewSnippets =
    [
        """
        public sealed class RvVm# : ReactiveObject { }
        [RegisterView]
        public sealed class RvView# : IViewFor<RvVm#> { public RvVm# ViewModel { get; set; } object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (RvVm#)value; } }
        """,
        """
        public sealed class CtVm# : ReactiveObject { }
        [RegisterView(Contract = "Dialog#")]
        public sealed class CtView# : IViewFor<CtVm#> { public CtVm# ViewModel { get; set; } object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (CtVm#)value; } }
        """,
        """
        public sealed class SgVm# : ReactiveObject { }
        [RegisterView(IsSingleton = true)]
        public sealed class SgView# : IViewFor<SgVm#> { public SgVm# ViewModel { get; set; } object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (SgVm#)value; } }
        """,
        """
        public sealed class EsVm# : ReactiveObject { }
        [RegisterView(Contract = "\"quoted\\path\"", IsSingleton = true)]
        public sealed class EsView# : IViewFor<EsVm#> { public EsVm# ViewModel { get; set; } object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (EsVm#)value; } }
        """,
        """
        public sealed class NsVm# : ReactiveObject { }
        public static class Host#
        {
            [RegisterView]
            public sealed class NsView# : IViewFor<NsVm#> { public NsVm# ViewModel { get; set; } object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (NsVm#)value; } }
        }
        """,
        """
        public sealed class AbVm# : ReactiveObject { }
        [RegisterView]
        public abstract class AbView# : IViewFor<AbVm#> { public AbVm# ViewModel { get; set; } object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (AbVm#)value; } }
        """,
    ];

    /// <summary>The generic <c>[RegisterView&lt;T&gt;]</c> form, which needs C# 11 to parse.</summary>
    private static readonly string[] GenericRegisterViewSnippets =
    [
        """
        public sealed class GnVm# : ReactiveObject { }
        [RegisterView<GnVm#>(Contract = "Shell", IsSingleton = true)]
        public sealed class GnView# : IViewFor<GnVm#> { public GnVm# ViewModel { get; set; } object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (GnVm#)value; } }
        """,
    ];

    /// <summary>Snippets for the view, host, persistence, validation and wire-up generators.</summary>
    private static readonly string[] OtherSnippets =
    [
        "public sealed class IvfVm# : ReactiveObject { }\n[IViewFor<IvfVm#>] public partial class IvfView# : System.Windows.Controls.UserControl { }",
        "[RoutedControlHost(\"System.Windows.Forms.UserControl\")] public partial class RHost# { private IContainer? components; private void InitializeComponent() { } }",
        "[ViewModelControlHost(\"System.Windows.Forms.UserControl\")] public partial class VHost# { private IContainer? components; private void InitializeComponent() { } }",
        "[DataContract] [AutoPersist] public partial class State# : ReactiveObject { [DataMember] public string Title { get; set; } = string.Empty; public int Ephemeral { get; set; } }",
        """
        [ReactiveValidation]
        public partial class Valid#
        {
            public Valid#() => ConfigureValidation();

            [Required] [StringLength(50, MinimumLength = 3)] public ReactiveProperty<string> Name { get; } = new();
        }
        """,
        "[WireUpControls] public partial class Screen# { }",
    ];

    /// <summary>
    /// Snippets each rule of the analyzers reports, so code fixes run on them. Some do not compile: a partial
    /// property in a type that is not partial is the misuse RXUISG0020 reports.
    /// </summary>
    private static readonly string[] MisuseSnippets =
    [
        "public partial class Plain# : ReactiveObject { public string Title# { get; set; } = string.Empty; public int Count# { get; set; } }",
        "public class Whole# : ReactiveObject { [Reactive] public partial string Name# { get; set; } }",
        "public partial class Half# : ReactiveObject { [Reactive] public string Name# { get; set; } }",
        """
        public partial class Misfire# : ReactiveObject
        {
            [ReactiveCommand] private void Two#(int first, int second) { }
            [ReactiveCommand] private async void Fire#() => await Task.Yield();
            [ReactiveCommand(OutputScheduler = "Missing#")] private void Scheduled#() { }
            [ReactiveCommand(BackgroundScheduler = "not (valid")] private void Unparsed#() { }
        }
        """,
        "public partial class Unused# : ReactiveObject { [Reactive] private readonly int _never#; [ReactiveCommand] private void Instance#() { } }",
    ];

    /// <summary>Gets every snippet the program generators draw on.</summary>
    internal static string[] AllSnippets { get; } = [.. ViewModelSnippets, .. RegisterViewSnippets, .. GenericRegisterViewSnippets, .. OtherSnippets];

    /// <summary>Gets a generator of programs that mix correct use of every attribute with code the analyzers report.</summary>
    internal static Gen<AttributeProgram> AnalyzerPrograms { get; } = ProgramsFrom([.. AllSnippets, .. MisuseSnippets, .. MisuseSnippets]);

    /// <summary>Gets a generator of programs that use any of the attributes.</summary>
    internal static Gen<AttributeProgram> Programs { get; } = ProgramsFrom(AllSnippets);

    /// <summary>Gets a program holding every misuse snippet once.</summary>
    internal static AttributeProgram MisuseProgram { get; } = new("Fuzz", Render("Fuzz", MisuseSnippets));

    /// <summary>Gets a generator of programs that only register views.</summary>
    internal static Gen<AttributeProgram> RegisterViewPrograms { get; } = ProgramsFrom(RegisterViewSnippets);

    /// <summary>Gets a generator of programs drawn from the given snippets.</summary>
    /// <param name="snippets">The snippets to draw on.</param>
    /// <returns>The generator.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Gen<AttributeProgram> ProgramsFrom(string[] snippets) =>
        Gen.Select(
            Gen.OneOf(AssemblyNames),
            Gen.OneOf(Namespaces),
            Gen.OneOf(snippets).Array[1, MaxSnippets],
            static (assembly, ns, picked) => new AttributeProgram(assembly, Render(ns, picked)));

    /// <summary>Renders the picked snippets into one program, numbering each one.</summary>
    /// <param name="ns">The namespace, or empty for the global namespace.</param>
    /// <param name="snippets">The picked snippets, each still holding its <c>#</c> hole.</param>
    /// <returns>The program source.</returns>
    private static string Render(string ns, string[] snippets)
    {
        var source = new StringBuilder(Usings).Append('\n');
        if (ns.Length > 0)
        {
            _ = source.Append("namespace ").Append(ns).Append("\n{\n");
        }

        for (var i = 0; i < snippets.Length; i++)
        {
            _ = source.Append(snippets[i].Replace(UniqueHole, i.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)).Append('\n');
        }

        if (ns.Length > 0)
        {
            _ = source.Append("}\n");
        }

        return source.ToString();
    }
}
