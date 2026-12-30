// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.Loader;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Runs a generated <c>[ReactiveCollection]</c> property to check what its setter subscribes.</summary>
public class ReactiveCollectionBehaviourTests
{
    /// <summary>A view model with one generated collection property.</summary>
    private const string Source = """
        using System.Collections.ObjectModel;
        using ReactiveUI;
        using ReactiveUI.SourceGenerators;

        namespace Behaviour;

        public partial class ViewModel : ReactiveObject
        {
            [ReactiveCollection]
            private ObservableCollection<int>? _items;

            [ReactiveCollection]
            private ObservableCollection<int> _choices = new();

            [Reactive(nameof(Display), nameof(Display))]
            private string _name = "Ada";

            [Reactive(nameof(Display))]
            public partial int Age { get; set; }

            public string Display => Name + Age;
        }
        """;

    /// <summary>Reading the initial collection and assigning it to itself keep exactly one subscription.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task InitialCollectionIsObservedOnce()
    {
        var (viewModel, _, _) = CreateViewModel();
        var property = viewModel.GetType().GetProperty("Choices")!;
        var names = new List<string?>();
        ((INotifyPropertyChanged)viewModel).PropertyChanged += (_, args) => names.Add(args.PropertyName);
        var choices = (IList)property.GetValue(viewModel)!;
        _ = property.GetValue(viewModel);
        _ = choices.Add(1);
        await Assert.That(names).HasSingleItem();
        property.SetValue(viewModel, choices);
        await Assert.That(names).HasSingleItem();
        _ = choices.Add(1);
        await Assert.That(string.Join(",", names)).IsEqualTo("Choices,Choices");
    }

    /// <summary>A subscriber can replace the collection before the outer assignment returns.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OnlyTheLastReentrantAssignmentStaysSubscribed()
    {
        var (viewModel, property, collectionType) = CreateViewModel();
        var interim = (IList)Activator.CreateInstance(collectionType)!;
        var current = (IList)Activator.CreateInstance(collectionType)!;
        var notifications = 0;
        ((INotifyPropertyChanged)viewModel).PropertyChanged += (_, _) =>
        {
            notifications++;
            if (notifications == 1)
            {
                property.SetValue(viewModel, current);
            }
        };

        property.SetValue(viewModel, interim);
        _ = interim.Add(1);
        const int replacements = 2;
        await Assert.That(notifications).IsEqualTo(replacements);
        const int replacementsAndAdd = 3;
        _ = current.Add(1);
        await Assert.That(notifications).IsEqualTo(replacementsAndAdd);
    }

    /// <summary>Equal assignments are silent and a repeated dependency only notifies once.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DependenciesFollowThePrimaryProperty()
    {
        var (viewModel, _, _) = CreateViewModel();
        var name = viewModel.GetType().GetProperty("Name")!;
        var age = viewModel.GetType().GetProperty("Age")!;
        var names = new List<string?>();
        ((INotifyPropertyChanged)viewModel).PropertyChanged += (_, args) => names.Add(args.PropertyName);
        name.SetValue(viewModel, "Ada");
        age.SetValue(viewModel, 0);
        await Assert.That(names).IsEmpty();
        name.SetValue(viewModel, "Grace");
        age.SetValue(viewModel, 1);
        await Assert.That(string.Join(",", names)).IsEqualTo("Name,Display,Age,Display");
    }

    /// <summary>Replacing the collection unsubscribes the one it replaced, so only the current collection notifies.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public async Task ReplacingTheCollectionUnsubscribesTheOldOne()
    {
        var (viewModel, property, collectionType) = CreateViewModel();
        var first = (IList)Activator.CreateInstance(collectionType)!;
        var second = (IList)Activator.CreateInstance(collectionType)!;
        var notifications = 0;
        ((INotifyPropertyChanged)viewModel).PropertyChanged += (_, _) => notifications++;

        property.SetValue(viewModel, first);
        property.SetValue(viewModel, second);
        property.SetValue(viewModel, first);
        property.SetValue(viewModel, second);
        notifications = 0;

        _ = first.Add(1);
        await Assert.That(notifications).IsEqualTo(0);

        _ = second.Add(1);
        await Assert.That(notifications).IsEqualTo(1);
    }

    /// <summary>Clearing a collection property that holds nothing does not throw.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public async Task SettingNullWhenEmptyDoesNotThrow()
    {
        var (viewModel, property, _) = CreateViewModel();

        await Assert.That(() => property.SetValue(viewModel, null)).ThrowsNothing();
    }

    /// <summary>Generates, compiles and loads the view model.</summary>
    /// <returns>An instance, its generated collection property, and the collection type.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>!emit.Success</c>.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "SES1402", Justification = "The test loads the assembly it has just compiled from its own source.")]
    private static (object ViewModel, PropertyInfo Property, Type CollectionType) CreateViewModel()
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var compilation = CSharpCompilation.Create(
            "ReactiveCollectionBehaviour",
            [CSharpSyntaxTree.ParseText(Source, parseOptions)],
            TestCompilationReferences.CreatePortableDefault(),
            new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        _ = CSharpGeneratorDriver
            .Create([new ReactiveGenerator().AsSourceGenerator(), new ReactiveCollectionGenerator().AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);

        using var image = new MemoryStream();
        var emit = output.Emit(image);
        if (!emit.Success)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, emit.Diagnostics));
        }

        image.Position = 0;
        var assembly = new AssemblyLoadContext(nameof(ReactiveCollectionBehaviourTests), isCollectible: true).LoadFromStream(image);
        var type = assembly.GetType("Behaviour.ViewModel", throwOnError: true)!;
        var property = type.GetProperty("Items") ?? throw new InvalidOperationException("The Items property was not generated.");
        return (Activator.CreateInstance(type)!, property, property.PropertyType);
    }
}
