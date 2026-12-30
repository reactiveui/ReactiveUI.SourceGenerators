// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.Binding.SourceGenerators.Helpers;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Snapshot tests for the bodies and helper fields written for <c>[ObservableAsProperty]</c> partial properties.</summary>
public partial class ObservableAsPropertyGeneratorTests
{
    /// <summary>Splitting text on something that appears once gives this many parts.</summary>
    private const int PartsForOneOccurrence = 2;

    /// <summary>A view model with an initial value on each property, and a source it pushes values through by hand.</summary>
    private const string GaugeScenario = """
                                         using System;
                                         using System.ComponentModel;
                                         using ReactiveUI.Binding;

                                         namespace TestApp
                                         {
                                             public sealed class Source<T> : IObservable<T>
                                             {
                                                 private IObserver<T>? _observer;

                                                 public IDisposable Subscribe(IObserver<T> observer)
                                                 {
                                                     _observer = observer;
                                                     return new Nothing();
                                                 }

                                                 public void Push(T value) => _observer!.OnNext(value);

                                                 private sealed class Nothing : IDisposable
                                                 {
                                                     public void Dispose()
                                                     {
                                                     }
                                                 }
                                             }

                                             public partial class GaugeViewModel : INotifyPropertyChanged
                                             {
                                                 public GaugeViewModel(Source<string>? names, Source<double?>? ratios, bool byName)
                                                 {
                                                     if (names != null)
                                                     {
                                                         _nameHelper = byName ? names.ToProperty(this, nameof(Name)) : names.ToProperty(this, x => x.Name);
                                                     }

                                                     if (ratios != null)
                                                     {
                                                         _ratioHelper = ratios.ToProperty(this, x => x.Ratio);
                                                     }
                                                 }

                                                 public event PropertyChangedEventHandler? PropertyChanged;

                                                 [ObservableAsProperty(InitialValue = "start")]
                                                 public partial string Name { get; }

                                                 [ObservableAsProperty(InitialValue = "1.5d", ReadOnly = true, UseProtected = true)]
                                                 public partial double? Ratio { get; }

                                                 [ObservableAsProperty]
                                                 public partial string Label { get; }
                                             }

                                             public static class Usage
                                             {
                                                 public static bool Run()
                                                 {
                                                     var idle = new GaugeViewModel(null, null, false);
                                                     if (idle.Name != "start" || idle.Ratio != 1.5d || idle.Label != string.Empty)
                                                     {
                                                         return false;
                                                     }

                                                     foreach (var byName in new[] { false, true })
                                                     {
                                                         var names = new Source<string>();
                                                         var ratios = new Source<double?>();
                                                         var model = new GaugeViewModel(names, ratios, byName);
                                                         var raised = 0;
                                                         model.PropertyChanged += (sender, args) => raised += args.PropertyName == "Name" ? 1 : 0;
                                                         names.Push("changed");
                                                         ratios.Push(2.5d);
                                                         if (model.Name != "changed" || model.Ratio != 2.5d || raised != 1)
                                                         {
                                                             return false;
                                                         }
                                                     }

                                                     return true;
                                                 }
                                             }
                                         }
                                         """;

    /// <summary>Reuses the unaffected type when an initial value changes.</summary>
    /// <param name="ct">Cancels parsing and generation.</param>
    /// <returns>The tracked-step assertions.</returns>
    [Test]
    public async Task InitialValueChangesOnlyInvalidateTheDeclaringType(CancellationToken ct)
    {
        const string source = """
            using ReactiveUI.Binding;
            public partial class First
            {
                [ObservableAsProperty(InitialValue = "1")] public partial int Count { get; }
            }
            public partial class Second
            {
                [ObservableAsProperty(InitialValueMember = nameof(Limit))] public partial int Total { get; }
                private const int Limit = 10;
            }
            """;
        const string step = "ObservableAsPropertyTypes";
        var options = TestHelper.ParseOptionsFor(LanguageVersion.CSharp13);
        var compilation = TestHelper.CreateCompilation(source, options, false, "CachedInitialValues", [], ct);
        var original = compilation.SyntaxTrees.Single();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new BindingGenerator().AsSourceGenerator()],
            parseOptions: options,
            driverOptions: new(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation, ct);
        var unrelated = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("class Other {}", options, cancellationToken: ct));
        driver = driver.RunGenerators(unrelated, ct);
        var reused = driver.GetRunResult().Results[0].TrackedSteps[step].Single().Outputs;
        await Assert.That(reused.Select(static output => output.Reason)).IsEquivalentTo([IncrementalStepRunReason.Cached, IncrementalStepRunReason.Cached]);

        var edited = original.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(source.Replace("\"1\"", "\"2\"", StringComparison.Ordinal)));
        driver = driver.RunGenerators(unrelated.ReplaceSyntaxTree(original, edited), ct);
        var changed = driver.GetRunResult().Results[0].TrackedSteps[step].Single().Outputs;
        await Assert.That(changed.Select(static output => output.Reason)).IsEquivalentTo([IncrementalStepRunReason.Modified, IncrementalStepRunReason.Unchanged]);
    }

    /// <summary>Member-based initial values are evaluated once and work for both runtime flavours.</summary>
    /// <param name="useReactiveRuntime">Whether the consumer uses the System.Reactive runtime.</param>
    /// <returns>The generated property assertions.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ReadsStaticInitialValuesOnce(bool useReactiveRuntime)
    {
        var source = $$"""
            using ReactiveUI.Binding{{(useReactiveRuntime ? ".Reactive" : string.Empty)}};
            namespace TestApp;
            public class Defaults
            {
                protected const int Size = 2;
            }
            public partial class Usage : Defaults
            {
                private static int calls;
                private static string Caption => "start";
                private static int Next(int offset) => throw new System.InvalidOperationException();
                private static int Next() => ++calls;
                private static int @class => 3;
                private static int GetCount() => 3;
                private static readonly System.Func<int> Factory = static () => 4;
                private static readonly int DefaultLength = 4;

                [ObservableAsProperty(InitialValueMember = nameof(Size))] public partial long Count { get; }
                [ObservableAsProperty(InitialValueMember = nameof(Size))] public partial byte BatchSize { get; }
                [ObservableAsProperty(InitialValueMember = nameof(DefaultLength))] public partial int Minimum { get; }
                [ObservableAsProperty(InitialValueMember = nameof(Caption))] public partial string Label { get; }
                [ObservableAsProperty(InitialValueMember = nameof(Next))] public partial int Index { get; }
                [ObservableAsProperty(InitialValueMember = nameof(@class))] public partial int Kind { get; }
                [ObservableAsProperty(InitialValue = "")] public partial string Empty { get; }
                [ObservableAsProperty(InitialValue = "new()")] public partial System.Collections.Generic.List<int> Items { get; }
                [ObservableAsProperty(InitialValue = "nameof(Count)")] public partial object Name { get; }
                [ObservableAsProperty(InitialValue = "nameof(Count).Length")] public partial int Length { get; }
                [ObservableAsProperty(InitialValue = "i => nameof(Count).Length + i")] public partial System.Func<int, int> Offset { get; }
                [ObservableAsProperty(InitialValue = "12 // comment")] public partial int Age { get; }
                [ObservableAsProperty(InitialValue = "static i => i + 1")] public partial System.Func<int, int> Increment { get; }
                [ObservableAsProperty(InitialValue = "GetCount() + Factory()")] public partial int Sum { get; }
                [ObservableAsProperty(InitialValue = "System.Math.Max(2, 4)")] public partial int Largest { get; }
                public static bool Run()
                {
                    var first = new Usage();
                    var second = new Usage();
                    return first.Count == 2 && first.BatchSize == 2 && first.Label == "start" && first.Empty == "" && first.Kind == 3
                        && first.Minimum == 4 && first.Index == 1 && first.Index == 1 && second.Index == 2 && first.Items.Count == 0
                        && (string)first.Name == "Count" && first.Length == 5 && first.Offset(2) == 7
                        && first.Age == 12 && first.Increment(2) == 3 && first.Sum == 7 && first.Largest == 4;
                }
            }
            """;
        await AssertInitialValuesAsync(source, useReactiveRuntime);
    }

    /// <summary>An incomplete design-time compilation can be missing framework references.</summary>
    /// <param name="ct">Cancels parsing and binding.</param>
    /// <returns>The initializer resolution assertions.</returns>
    [Test]
    public async Task MissingFrameworkDoesNotCrashInitializerChecks(CancellationToken ct)
    {
        const string source = "partial class Model { public partial object Value { get; } }";
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: ct);
        var model = CSharpCompilation.Create("Incomplete", [tree]).GetSemanticModel(tree);
        var syntax = (await tree.GetRootAsync(ct)).DescendantNodes().OfType<PropertyDeclarationSyntax>().Single();
        var options = new ObservableAsPropertyOptions(false, false, "new()", null);
        await Assert.That(options.TryResolve(model.GetDeclaredSymbol(syntax, ct)!, model, syntax.SpanStart, ct, out _)).IsFalse();
    }

    /// <summary>Only the binding attribute on a supported property contributes an initial value.</summary>
    /// <param name="ct">Cancels analysis.</param>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task IgnoresUnrelatedInitialValues(CancellationToken ct)
    {
        const string source = """
            using ReactiveUI.Binding;
            public class SampleAttribute : System.Attribute
            {
                public string InitialValue { get; set; }
            }
            public partial class Usage
            {
                [Sample(InitialValue = "missing")] public int Count { get; }
                [Sample(InitialValue = "missing")] public int Read() => Count;
                [Sample(InitialValue = "missing"), ObservableAsProperty(InitialValue = "42")] public partial int Limit { get; }
                [ObservableAsProperty(InitialValue = "missing")] public int BadShape { get; set; }
            }
            """;
        var diagnostics = await CodeFixRunner.AnalyzeAsync(source, LanguageVersion.CSharp13, CodeFixRunner.Runtime.Lean, ct);
        await Assert.That(diagnostics.Select(static diagnostic => diagnostic.Id)).IsEquivalentTo(["RXUIBIND018"]);
    }

    /// <summary>Expressions with a known result type can still be invalid in a field initializer.</summary>
    /// <param name="expression">The proposed initializer.</param>
    /// <param name="ct">Cancels analysis.</param>
    /// <returns>The diagnostic and compilation assertions.</returns>
    [Test]
    [Arguments("nameof(Missing)")]
    [Arguments("nameof(Missing).Length")]
    [Arguments("HiddenGetter")]
    [Arguments("Read()")]
    [Arguments("1 + Read()")]
    [Arguments("this.Read()")]
    [Arguments("base.GetHashCode()")]
    [Arguments("new System.Collections.Generic.List<int> { Missing }")]
    public async Task RejectsInvalidInitializerContents(string expression, CancellationToken ct)
    {
        var source = $$"""
            using ReactiveUI.Binding;
            public class Defaults
            {
                public static int HiddenGetter { private get; set; }
            }
            public partial class Model : Defaults
            {
                private int Read() => 1;
                [ObservableAsProperty(InitialValue = "{{expression}}")] public partial object Value { get; }
            }
            """;
        var diagnostics = await CodeFixRunner.AnalyzeAsync(source, LanguageVersion.CSharp13, CodeFixRunner.Runtime.Lean, ct);
        await Assert.That(diagnostics.Select(static diagnostic => diagnostic.Id)).IsEquivalentTo(["RXUIBIND025"]);
        await TestHelper.RunGenerator(source, LanguageVersion.CSharp13).CompilationSucceeds();
    }

    /// <summary>Invalid expressions and members are reported in the user's attribute and never copied to generated code.</summary>
    /// <param name="ct">Cancels analysis.</param>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task InvalidInitialValuesAreReportedAtTheArgument(CancellationToken ct)
    {
        const string source = """
            using ReactiveUI.Binding;
            public class Base
            {
                private static int Hidden => 10;
                public static int WriteOnly { private get; set; }
            }
            public partial class Model : Base
            {
                private static int Limit => 10;
                private static string Text => "wrong";
                private const int TooLarge = 256;
                private static int Read(int index) => index;
                private int Instance => 12;
                [ObservableAsProperty(InitialValue = "Ten")] public partial int Missing { get; }
                [ObservableAsProperty(InitialValue = "1; broken")] public partial int Broken { get; }
                [ObservableAsProperty(InitialValue = "false")] public partial int Wrong { get; }
                [ObservableAsProperty(InitialValue = "Instance")] public partial int NonStatic { get; }
                [ObservableAsProperty(InitialValue = "1 + Instance")] public partial int UsesInstance { get; }
                [ObservableAsProperty(InitialValue = "Base.Hidden")] public partial int HiddenExpression { get; }
                [ObservableAsProperty(InitialValue = "1 + MissingMember")] public partial int InvalidSum { get; }
                [ObservableAsProperty(InitialValueMember = "not a name")] public partial int InvalidName { get; }
                [ObservableAsProperty(InitialValueMember = "Hidden")] public partial int Invisible { get; }
                [ObservableAsProperty(InitialValueMember = "WriteOnly")] public partial int NoGetter { get; }
                [ObservableAsProperty(InitialValueMember = nameof(Instance))] public partial int Local { get; }
                [ObservableAsProperty(InitialValueMember = nameof(Text))] public partial int Number { get; }
                [ObservableAsProperty(InitialValueMember = nameof(TooLarge))] public partial byte Size { get; }
                [ObservableAsProperty(InitialValueMember = nameof(Read))] public partial int Method { get; }
                [ObservableAsProperty(InitialValueMember = "get_Limit")] public partial int Accessor { get; }
                [ObservableAsProperty(InitialValueMember = "NoSuchMember")] public partial int Absent { get; }
                [ObservableAsProperty(InitialValue = "1", InitialValueMember = nameof(Limit))] public partial int Both { get; }
                [ObservableAsProperty(InitialValue = "Ten")] public partial string Literal { get; }
                [ObservableAsProperty(InitialValue = "Limit + 1")] public partial int Valid { get; }
                [ObservableAsProperty(InitialValueMember = nameof(Limit))] public partial long Count { get; }
            }
            """;
        var diagnostics = await CodeFixRunner.AnalyzeAsync(source, LanguageVersion.CSharp13, CodeFixRunner.Runtime.Lean, ct);
        await Assert.That(diagnostics.Select(static d => d.Id).Distinct()).IsEquivalentTo(["RXUIBIND025"]);
        await Assert.That(diagnostics.Select(static d => source[d.Location.SourceSpan.Start..d.Location.SourceSpan.End])).IsEquivalentTo(
            ["\"Ten\"", "\"1; broken\"", "\"false\"", "\"Instance\"", "\"1 + Instance\"", "\"Base.Hidden\"", "\"1 + MissingMember\"",
             "\"not a name\"", "\"Hidden\"", "\"WriteOnly\"", "nameof(Instance)", "nameof(Text)", "nameof(TooLarge)", "nameof(Read)", "\"get_Limit\"", "\"NoSuchMember\"", "nameof(Limit)"]);
        await TestHelper.RunGenerator(source, LanguageVersion.CSharp13).CompilationSucceeds();
    }

    /// <summary>A partial property gets a helper field and a body, and ToProperty assigns the helper.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task PartialProperty_WithToProperty()
    {
        const string source = """
                              using System;
                              using System.ComponentModel;
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public partial class PersonViewModel : INotifyPropertyChanged
                                  {
                                      public PersonViewModel(IObservable<string> names, IObservable<int?> ages)
                                      {
                                          _fullNameHelper = names.ToProperty(this, x => x.FullName);
                                          _ageHelper = ages.ToProperty(this, x => x.Age);
                                      }

                                      public event PropertyChangedEventHandler? PropertyChanged;

                                      [ObservableAsProperty]
                                      public partial string FullName { get; }

                                      [ObservableAsProperty]
                                      internal partial int? Age { get; }
                                  }
                              }
                              """;

        var result = await TestHelper.TestPassWithResult(source, typeof(ObservableAsPropertyGeneratorTests), LanguageVersion.CSharp13);
        await result.CompilationSucceeds();
        await result.HasNoGeneratorDiagnostics();
    }

    /// <summary>A generic type nested in a partial type repeats both declarations around the members.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NestedGenericType()
    {
        const string source = """
                              using System;
                              using System.ComponentModel;
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public partial class Outer
                                  {
                                      public partial class Holder<T> : INotifyPropertyChanged
                                      {
                                          public Holder(IObservable<T> values) => _currentHelper = values.ToProperty(this, x => x.Current);

                                          public event PropertyChangedEventHandler? PropertyChanged;

                                          [ObservableAsProperty]
                                          public partial T Current { get; }
                                      }
                                  }
                              }
                              """;

        var result = await TestHelper.TestPassWithResult(source, typeof(ObservableAsPropertyGeneratorTests), LanguageVersion.CSharp13);
        await result.CompilationSucceeds();
        await result.HasNoGeneratorDiagnostics();
    }

    /// <summary>Two types of the same name in different namespaces get separate files (ReactiveUI.SourceGenerators #131).</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SameNameDifferentNamespaces()
    {
        const string source = """
                              using System.ComponentModel;
                              using ReactiveUI.Binding;

                              namespace First
                              {
                                  public partial class Widget : INotifyPropertyChanged
                                  {
                                      public event PropertyChangedEventHandler? PropertyChanged;

                                      [ObservableAsProperty]
                                      public partial int Count { get; }
                                  }
                              }

                              namespace Second
                              {
                                  public partial class Widget : INotifyPropertyChanged
                                  {
                                      public event PropertyChangedEventHandler? PropertyChanged;

                                      [ObservableAsProperty]
                                      public partial string? Label { get; }
                                  }
                              }
                              """;

        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
        await result.HasGeneratedSource("First.Widget.ObservableAsProperties.g.cs");
        await result.HasGeneratedSource("Second.Widget.ObservableAsProperties.g.cs");
        await result.CompilationSucceeds();
    }

    /// <summary>A property three types deep is wrapped in every containing declaration (ReactiveUI.SourceGenerators #133).</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ThreeLevelsNested()
    {
        const string source = """
                              using System.ComponentModel;
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public partial class A
                                  {
                                      public partial class B
                                      {
                                          public partial class C : INotifyPropertyChanged
                                          {
                                              public event PropertyChangedEventHandler? PropertyChanged;

                                              [ObservableAsProperty]
                                              public partial int Depth { get; }
                                          }
                                      }
                                  }
                              }
                              """;

        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
        await result.HasGeneratedSource("TestApp.A.B.C.ObservableAsProperties.g.cs");
        await result.CompilationSucceeds();
    }

    /// <summary>
    /// A type with more than one type parameter names its file without the space its display name puts between
    /// them, so the hint name stays a plain file name.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task TwoTypeParameters_NamesTheFileWithoutSpaces()
    {
        const string source = """
                              using System.ComponentModel;
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public partial class Pair<TKey, TValue> : INotifyPropertyChanged
                                  {
                                      public event PropertyChangedEventHandler? PropertyChanged;

                                      [ObservableAsProperty]
                                      public partial int Count { get; }
                                  }
                              }
                              """;

        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
        await result.HasGeneratedSource("TestApp.Pair[TKey,TValue].ObservableAsProperties.g.cs");
        await result.CompilationSucceeds();
    }

    /// <summary>A property that is not a partial get-only declaration is left alone.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NonPartialOrSettable_GeneratesNothing()
    {
        const string source = """
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public partial class PersonViewModel
                                  {
                                      [ObservableAsProperty]
                                      public string Name { get; } = "";

                                      [ObservableAsProperty]
                                      public string Title { get; set; } = "";
                                  }
                              }
                              """;

        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
        await result.DoesNotHaveGeneratedSource("TestApp.PersonViewModel.ObservableAsProperties.g.cs");
    }

    /// <summary>
    /// The attribute's options shape the helper and the value returned before it is assigned: a readonly or protected
    /// helper, an expression held in a backing field, a string value written as a literal, and an empty string for a
    /// non-nullable string with no initial value.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Options()
    {
        const string source = """
                              using System.ComponentModel;
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public partial class GaugeViewModel : INotifyPropertyChanged
                                  {
                                      public event PropertyChangedEventHandler? PropertyChanged;

                                      [ObservableAsProperty(InitialValue = "x", ReadOnly = false, UseProtected = true)]
                                      public partial string Code { get; }

                                      [ObservableAsProperty(InitialValue = "1.1d", ReadOnly = true)]
                                      public partial double? Ratio { get; }

                                      [ObservableAsProperty]
                                      public partial string Label { get; }

                                      [ObservableAsProperty]
                                      public partial string? Note { get; }
                                  }
                              }
                              """;

        var result = await TestHelper.TestPassWithResult(source, typeof(ObservableAsPropertyGeneratorTests), LanguageVersion.CSharp13);
        await result.CompilationSucceeds();
        await result.HasNoGeneratorDiagnostics();
    }

    /// <summary>
    /// Before its helper is assigned the property returns its initial value, and once <c>ToProperty</c> assigns it in the
    /// constructor, by lambda or by name, each value updates the property and raises <c>PropertyChanged</c>.
    /// </summary>
    /// <param name="useReactiveRuntime">Whether to build against the System.Reactive flavour.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Options_InitialValueUntilAssignedThenToPropertyValues(bool useReactiveRuntime)
    {
        var source = GaugeScenario;
        if (useReactiveRuntime)
        {
            source = source.Replace("using ReactiveUI.Binding;", "using ReactiveUI.Binding.Reactive;", StringComparison.Ordinal);
        }

        await AssertInitialValuesAsync(source, useReactiveRuntime);
    }

    /// <summary>
    /// An initial value expression binds as it was written: the generated file repeats the declaring file's extern alias,
    /// its usings and its namespace's usings, each once however many properties need them.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task InitialValue_BindsWithTheDeclaringFilesDirectives()
    {
        const string Source = """
                              extern alias lib;
                              using System.ComponentModel;
                              using ReactiveUI.Binding;
                              using lib::Lib;

                              namespace TestApp
                              {
                                  using System.Collections.Generic;

                                  public partial class Holder : INotifyPropertyChanged
                                  {
                                      public event PropertyChangedEventHandler? PropertyChanged;

                                      [ObservableAsProperty(InitialValue = "Defaults.Size")]
                                      public partial int Size { get; }

                                      [ObservableAsProperty(InitialValue = "new List<int>()")]
                                      public partial List<int> Items { get; }
                                  }
                              }
                              """;

        var library = TestHelper.CompileToReference("namespace Lib { public static class Defaults { public const int Size = 4; } }", "Lib", LanguageVersion.CSharp13);
        var result = TestHelper.RunGenerator(Source, LanguageVersion.CSharp13, null, false, [library.WithAliases(["lib"])]);
        await result.CompilationSucceeds();
        var generated = result.GeneratedSources["TestApp.Holder.ObservableAsProperties.g.cs"];
        await Assert.That(generated).Contains("extern alias lib;\nusing System.ComponentModel;\nusing ReactiveUI.Binding;\nusing lib::Lib;\nusing System.Collections.Generic;\n");
        await Assert.That(generated.Split("using lib::Lib;").Length).IsEqualTo(PartsForOneOccurrence);
    }

    /// <summary>A static partial property has no instance to hold a helper, so nothing is generated for it.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task StaticPartialProperty_GeneratesNothing()
    {
        const string source = """
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public partial class Settings
                                  {
                                      [ObservableAsProperty]
                                      public static partial int Count { get; }
                                  }
                              }
                              """;

        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
        await result.DoesNotHaveGeneratedSource("TestApp.Settings.ObservableAsProperties.g.cs");
    }

    /// <summary>A record is reopened as a record, and one file holds every marked property it declares.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Record_WithSeveralProperties()
    {
        const string source = """
                              using System;
                              using System.ComponentModel;
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public partial record Reading : INotifyPropertyChanged
                                  {
                                      public Reading(IObservable<int> values, IObservable<string> units)
                                      {
                                          _valueHelper = values.ToProperty(this, x => x.Value);
                                          _unitHelper = units.ToProperty(this, x => x.Unit);
                                      }

                                      public event PropertyChangedEventHandler? PropertyChanged;

                                      [ObservableAsProperty]
                                      public partial int Value { get; }

                                      [ObservableAsProperty(InitialValue = "kg")]
                                      public partial string Unit { get; }
                                  }
                              }
                              """;

        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
        await result.HasGeneratedSource("TestApp.Reading.ObservableAsProperties.g.cs");
        await result.CompilationSucceeds();
    }

    /// <summary>A partial property in a type nested inside a type that is not partial cannot be implemented.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task NonPartialContainer_GeneratesNothing()
    {
        const string source = """
                              using ReactiveUI.Binding;

                              namespace TestApp
                              {
                                  public class Outer
                                  {
                                      public partial class PersonViewModel
                                      {
                                          [ObservableAsProperty]
                                          public partial string Name { get; }
                                      }
                                  }
                              }
                              """;

        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13);
        await result.DoesNotHaveGeneratedSource("TestApp.Outer.PersonViewModel.ObservableAsProperties.g.cs");
    }

    /// <summary>Compiles and runs a consumer that checks its own initial values.</summary>
    /// <param name="source">A program with a Boolean entry point on <c>TestApp.Usage</c>.</param>
    /// <param name="useReactiveRuntime">Whether to use the System.Reactive runtime.</param>
    /// <returns>The compilation and execution assertions.</returns>
    private static async Task AssertInitialValuesAsync(string source, bool useReactiveRuntime)
    {
        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp13, null, useReactiveRuntime);
        await result.HasNoGeneratorDiagnostics();
        await result.CompilationSucceeds();
        var (assembly, context) = TestHelper.EmitAndLoad(result);
        try
        {
            var run = assembly.GetType("TestApp.Usage")!.GetMethod("Run", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
            await Assert.That((bool)run.Invoke(null, null)!).IsTrue();
        }
        finally
        {
            context.Unload();
        }
    }
}
