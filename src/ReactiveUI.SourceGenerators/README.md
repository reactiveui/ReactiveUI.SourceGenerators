# ReactiveUI.SourceGenerators

ReactiveUI.SourceGenerators writes ReactiveUI boilerplate for you when you build: reactive properties, commands,
`IReactiveObject` implementations, `IViewFor<T>` views, derived lists, reactive collections and WinForms control hosts.
The generated code uses no reflection, so it works with trimming and Native AOT.

The same repository also builds [ReactiveUI.Binding](https://github.com/reactiveui/ReactiveUI.SourceGenerators#readme),
which generates the code behind `WhenAnyValue`, `Bind`, `BindCommand`, `ToProperty` and `[ObservableAsProperty]`.
The two packages work together and share their infrastructure.

- **Minimum requirements**
  - C# 12.0
  - Visual Studio 17.8 (Roslyn 4.8) or the .NET 8 SDK; partial properties need Visual Studio 17.14 or later
  - ReactiveUI 26 or later

## Table of contents

- [Installation](#installation)
- [Overview](#overview)
- [Roslyn and Visual Studio support](#roslyn-and-visual-studio-support)
- [Migration from ReactiveUI.Fody](#migration-from-reactiveuifody)
- [Reactive properties](#reactive-properties)
- [Reactive commands](#reactive-commands)
- [Views](#views)
- [Derived lists and collections](#derived-lists-and-collections)
- [WinForms control hosts](#winforms-control-hosts)
- [Working with ReactiveUI.Binding](#working-with-reactiveuibinding)
- [Credits](#credits)

## Installation

```bash
dotnet add package ReactiveUI.SourceGenerators
```

Load the package with `PrivateAssets="all"` so the generator does not flow to projects that reference yours:

```xml
<PackageReference Include="ReactiveUI.SourceGenerators" Version="..." PrivateAssets="all" />
```

The attributes (`[Reactive]`, `[ReactiveCommand]` and the rest) are public types in the package's
`ReactiveUI.SourceGenerators` assembly. The generators do not declare them in your project, so assemblies that share
internals through `InternalsVisibleTo` never see two copies. Your project compiles against that assembly but keeps no
reference to it. If an older install added an `<IncludeAssets>` line without `compile`, remove it.

You can reference either `ReactiveUI`, for the API without System.Reactive, or `ReactiveUI.Reactive`, for the
System.Reactive API. The generators detect the API you reference.

For .NET Framework 4.8 and older, add [Polyfill](https://github.com/SimonCropp/Polyfill) or
[PolySharp](https://github.com/Sergio0694/PolySharp) and set `LangVersion` to 12.0 or later.

## Overview

| Attribute | What it generates |
|-----------|-------------------|
| `[Reactive]` | A property with change notification, from a field or from a partial property |
| `[ReactiveCommand]` | A `ReactiveCommand` property for a method, with `CanExecute`, schedulers and background options |
| `[IReactiveObject]` | The `IReactiveObject` implementation, for classes that cannot derive from `ReactiveObject` |
| `[IViewFor]`, `[IViewFor<T>]` | The `ViewModel` property and the `IViewFor<T>` implementation of a view |
| `[BindableDerivedList]` | A derived list for a `ReadOnlyObservableCollection<T>` field |
| `[ReactiveCollection]` | Change notifications for an `ObservableCollection<T>` field |
| `[RoutedControlHost]`, `[ViewModelControlHost]` | WinForms hosts that show the view for a view model |
| `[RegisterView]`, `[RegisterView<T>]` | Reflection-free view registration with the view locator and with Splat, as `IViewFor<T>`. From C# 9 each assembly registers its views as it loads. Earlier versions get a `RegisterGeneratedViewsFrom{Assembly}(IReactiveUIBuilder)` extension method. |
| `[AutoPersist]` | A static `AutoPersistMetadata` property that lists the data members declared on the type, including generated reactive properties. |
| `[ReactiveValidation]` | A `ConfigureValidation()` method wiring DataAnnotations attributes onto `ReactiveProperty<T>` properties without reflection |
| `[WireUpControls]`, `[WireUpResource]`, `[IgnoreResource]` | A compile-time `WireUpControls()` / `WireUpControls(View)` method for Android using `FindViewById<T>(Resource.Id.*)`; nothing in a build without Android |

## View registration

`[RegisterView]` views are found by `IViewLocator` and by `AppLocator.Current.GetService<IViewFor<T>>()`, under their
contract. A singleton view is the same instance through both.

```csharp
[RegisterView]
public sealed class HomeView : IViewFor<HomeViewModel> { /* ... */ }

IViewFor<HomeViewModel>? view = AppLocator.Current.GetService<IViewFor<HomeViewModel>>();
```

From C# 9 there is nothing to call. Each assembly registers its views in the current Splat resolver as it loads, and in
each resolver set later with `AppLocator.SetLocator`.

The last registration for a view model and contract wins, as it does elsewhere in Splat:

- A view you register after the generated one replaces it, in Splat and in `IViewLocator`.
- When two assemblies register a view for the same view model and contract, the one that loads last wins.
- The views are registered into a new resolver when you set it. To replace one, register yours after `SetLocator`.
  This also applies to `UseMicrosoftDependencyResolver`, which sets the resolver.
- An assembly that loads late registers its views then, over any you registered earlier for the same view model and
  contract.

A container that is already built takes no more registrations. Set the resolver before you build the container to have
the views in it. `IViewLocator` finds them either way.

`IViewLocator` picks one view for each view model and contract in an assembly:

- The view of a derived view model comes before the view of its base.
- A view marked `[RegisterView]` comes before a view without it.
- Of two marked views, the one whose full type name sorts last wins.

Two warnings point out a `[RegisterView]` that does not do what the view's other attributes say:

| ID | Reported when |
|----|---------------|
| RXUISG0029 | `[RegisterView]` disagrees with `[ViewContract]`, `[SingleInstanceView]`, `[ExcludeFromViewRegistration]` or another `[RegisterView]` on the same view. |
| RXUISG0030 | A view of several view models has a plain `[RegisterView]`, which registers it for the first one only. Use `[RegisterView<TViewModel>]` for each. |

## Roslyn and Visual Studio support

The package ships three analyzer bands. Your compiler picks the highest band at or below its own Roslyn version.

| Band (`analyzers/dotnet/...`) | Roslyn | Minimum tooling | Covers |
| --- | --- | --- | --- |
| `roslyn4.8` | 4.8 | Visual Studio 2022 17.8, .NET 8 SDK | The whole .NET 8 SDK line (Roslyn 4.8 to 4.11) and Visual Studio 17.12 and 17.13 |
| `roslyn4.14` | 4.14 | Visual Studio 2022 17.14, .NET 9 SDK | Partial-property `[Reactive]` |
| `roslyn5.0` | 5.0 | Visual Studio 2026, .NET 10 SDK | Partial-property `[Reactive]` |

The `roslyn4.8` band compiles against the Roslyn 4.8 API only, so it loads on every .NET 8 SDK band without the
`CS9057` error. See the
[Roslyn package version mappings](https://learn.microsoft.com/en-us/visualstudio/extensibility/roslyn-version-support).

## Migration from ReactiveUI.Fody

1. Remove the ReactiveUI.Fody package, `FodyWeavers.xml` and `FodyWeavers.xsd`.
2. Add the ReactiveUI.SourceGenerators package.
3. Declare your classes and properties `partial`, put `[Reactive]` on them, and replace the
   `ReactiveUI.Fody.Helpers` using with `ReactiveUI.SourceGenerators`. `[Reactive]` also works on a backing field.
4. Replace Fody's `[ObservableAsProperty]` with [ReactiveUI.Binding's](#working-with-reactiveuibinding).
5. Rebuild and check the generated code.

## Reactive properties

```csharp
using ReactiveUI.SourceGenerators;

public partial class MyReactiveClass : ReactiveObject
{
    [Reactive]
    private string _myProperty;
}
```

Options:

```csharp
// Access modifier of the set accessor (not needed for a partial property: declare it on the property).
[Reactive(SetModifier = AccessModifier.Protected)]
private string _first;

// A virtual property.
[Reactive(Inheritance = InheritanceModifier.Virtual)]
private string _second;

// Also raise notifications for other properties.
[Reactive(nameof(Other1), nameof(Other2))]
private string _third;

// Pass an attribute to the generated property.
[Reactive]
[property: JsonIgnore]
private string _fourth;
```

Write through the generated property so observers receive changes. RXUISG0027 points to direct field writes and
offers to use the property when its setter is accessible. An equal assignment raises no notifications. On a change,
the setter reports its own name first and then each distinct dependent property in declaration order. RXUISG0023
identifies a dependency that does not name a readable instance property.

On a class marked `[AutoPersist]`, both `[DataMember]` and `[property: DataMember]` on a reactive field contribute
the generated property name. Pass the class's `AutoPersistMetadata` to `AutoPersist`. Inherited properties stay
outside that list. The [profile draft example](../examples/Documentation/Pages/sourcegenerators/ProfileDraft.cs)
uses both forms.

### From a partial property

Partial properties need C# 13 and Visual Studio 17.14 or later. Leave both accessors empty. Declare `required`,
`new`, `virtual` or `sealed override` on the property and specify the visibility of `get`, `set` or `init` on the
accessor itself. C# 14 also allows an initializer.

```csharp
public partial class MyReactiveClass : ReactiveObject
{
    [Reactive]
    public partial string MyProperty { get; set; }
}
```

### With other source generators

Each generator sees the source you declare. To use `System.Text.Json` source generation in the same project,
put the JSON attributes directly on a partial property.

```csharp
using System.Text.Json.Serialization;
using ReactiveUI.SourceGenerators;

[IReactiveObject]
public partial class Contact
{
    [Reactive]
    [JsonPropertyName("display_name")]
    public partial string? Name { get; set; }
}

[JsonSerializable(typeof(Contact))]
internal sealed partial class ContactJsonContext : JsonSerializerContext;
```

Use **Convert to a reactive partial property** on a private reactive field to make the declaration visible
to both generators. The code fix keeps the generated accessors and forwarded attributes. It leaves the field
alone when references to its storage remain, a field-only attribute would be lost or the language version
cannot represent its initializer. For field declarations, put the JSON context in a project that references
the compiled model.

## Reactive commands

```csharp
public partial class MyReactiveClass
{
    [ReactiveCommand]
    private void Execute() { }                                          // ExecuteCommand

    [ReactiveCommand]
    private string Echo(string parameter) => parameter;                  // parameter and result

    [ReactiveCommand]
    private async Task<string> LoadAsync(string id) => await Task.FromResult(id); // LoadCommand: Async is dropped

    [ReactiveCommand]
    private IObservable<string> Watch(string id) => Observable.Return(id);

    [ReactiveCommand]
    private async Task Delay(CancellationToken token) => await Task.Delay(1000, token);
}
```

### CanExecute

```csharp
private IObservable<bool> _canSearch;

[ReactiveCommand(CanExecute = nameof(_canSearch))]
private void Search() { }
```

The condition can be a field, readable property or parameterless method that supplies an `IObservable<bool>`.
Concrete implementations such as `ReactiveProperty<bool>` work too. With a binding runtime that provides
`ObservedProperty.Create`, a Boolean instance property supplies its current value and subsequent notifications.
RXUISG0024 identifies an unavailable, ambiguous or incompatible condition. The generator skips that command.

### Naming and asynchronous results

The default name adds `Command` and drops a trailing `Async` for methods the command awaits. Set `Name` to supply
the entire property name, including any suffix you want. Bindings use that name too. RXUISG0025 points to
conflicting declarations and RXUISG0026 flags an invalid identifier.

```csharp
[ReactiveCommand(Name = "Publish", CanExecute = nameof(Reviewed), AwaitValueTask = true)]
private ValueTask<string> PublishAsync(CancellationToken cancellationToken)
{
    cancellationToken.ThrowIfCancellationRequested();
    return ValueTask.FromResult(FullName);
}
```

By default a method returning `ValueTask<T>` publishes the value task itself. `AwaitValueTask = true` makes the
command publish `T` and route exceptions through `ThrownExceptions`. A method returning a stream publishes its
elements. A collection of streams remains a single result.

### Schedulers and background work

`RunInBackground` runs a synchronous method on ReactiveUI's background scheduler. A task-returning method starts with
`Task.Run`, so the code before its first `await` leaves the calling thread. The command parameter and
`CancellationToken` are passed through. `BackgroundScheduler` chooses the scheduler a synchronous method runs on and
implies `RunInBackground`.

`OutputScheduler` and `BackgroundScheduler` name a scheduler as you would write it in the class: a field, property or
parameterless method of the class, or a static one elsewhere, such as `RxSchedulers.MainThreadScheduler`. A name that
does not resolve to a scheduler is reported as RXUISG0021.

```csharp
[ReactiveCommand(RunInBackground = true)]
private void Crunch() { }

[ReactiveCommand(BackgroundScheduler = nameof(_workScheduler))]
private void CrunchOnMine() { }

[ReactiveCommand(OutputScheduler = "RxSchedulers.MainThreadScheduler")]
private void ShowResult() { }

[ReactiveCommand(AccessModifier = PropertyAccessModifier.Internal)]
private void Hidden() { }

[ReactiveCommand]
[property: JsonIgnore]
private void Save() { }
```

A command takes at most one input. An awaited method may also take a final `CancellationToken`. RXUISG0002
flags unsupported signatures, including misplaced tokens, generic methods and by-reference parameters.
RXUISG0008 reports `async void` and RXUISG0021 reports an unresolved scheduler.

## Views

`[IViewFor]` makes a partial control implement `IViewFor<TViewModel>`. It writes the `ViewModel` property and the
interface members, and registers the view with ReactiveUI.Binding's view locator at compile time.

```csharp
using ReactiveUI.SourceGenerators;

[IViewFor<LoginViewModel>]
public partial class LoginView : UserControl
{
}

// The view model by name, when its type is not in scope or is generic.
[IViewFor("Contracts.LoginViewModel")]
public partial class OtherView : UserControl
{
}
```

## Derived lists and collections

```csharp
public partial class MyReactiveClass : ReactiveObject
{
    // A ReadOnlyObservableCollection<string> property bound to a source list.
    [BindableDerivedList]
    private readonly ReadOnlyObservableCollection<string> _myList;

    // Change notifications on add, remove and replace.
    [ReactiveCollection]
    private ObservableCollection<string> _myCollection;
}
```

The first read of a `[ReactiveCollection]` property subscribes to a collection supplied by a field initializer.
Replacing the collection detaches the old one and subscribes to the replacement before notifying observers.
Assigning the same instance again leaves the subscription alone. To observe edits that keep the same collection
reference, listen to the view model's `Changed` stream.

### `IReactiveObject` for classes that cannot derive from `ReactiveObject`

```csharp
[IReactiveObject]
public partial class MyReactiveClass
{
    [Reactive]
    private string _myProperty;
}
```

## WinForms control hosts

```csharp
using ReactiveUI.SourceGenerators.WinForms;

[RoutedControlHost("YourNameSpace.CustomControl")]
public partial class MyCustomRoutedControlHost;

[ViewModelControlHost("YourNameSpace.CustomControl")]
public partial class MyCustomViewModelControlHost;
```

Both resolve views through ReactiveUI's view locator, or through ReactiveUI.Binding's when your ReactiveUI is built on
it. With ReactiveUI.Binding 8.4.0 or later they follow their own properties through Binding's `ObservedProperty`.

## Working with ReactiveUI.Binding

ReactiveUI.Binding generates the code behind `[ObservableAsProperty]` and view registration. Use it for both.

### A read-only property backed by an observable

Mark a `partial` property `[ObservableAsProperty]` (C# 13 or later). The generator writes the property body and a helper
field named after it, which you assign with `ToProperty`:

```csharp
using ReactiveUI;
using ReactiveUI.Binding;

public partial class MyReactiveClass : ReactiveObject
{
    public MyReactiveClass(IObservable<string> source) =>
        _myPropertyHelper = source.ToProperty(this, x => x.MyProperty, initialValue: "Default Value");

    [ObservableAsProperty]
    public partial string MyProperty { get; }
}
```

Use `[ObservableAsProperty(InitialValueMember = nameof(DraftStatus))]` to read an accessible static field,
property or parameterless method once per instance before the helper is assigned. Use `InitialValue` for a
literal string or, for other property types, a C# expression. Choose one option. RXUIBIND025 reports invalid
initial values at the attribute.

### Generated code and intercepted calls

One generator cannot see another generator's output. The attribute generators therefore never write a call that
ReactiveUI.Binding has to intercept (`WhenAny*`, `Bind`, `OneWayBind`, `BindCommand`). Generated code that follows a
property uses Binding's `ObservedProperty` when it is available, and `PropertyChanged` otherwise.

# Credits

Portions of this code base are based on and derived from
* [PolySharp](https://github.com/Sergio0694/PolySharp) library. Thanks go to @Sergio0694
* [Microsoft MVVM Community Toolkit](https://github.com/CommunityToolkit/dotnet)

See [our sponsors](https://www.reactiveui.net/sponsors/) for the people and companies that support the project.
