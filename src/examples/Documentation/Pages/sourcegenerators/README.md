# sourcegenerators

Using ReactiveUI.Binding with members that ReactiveUI.SourceGenerators writes.

- `[Reactive]`, `[ReactiveCommand]` and `[IViewFor]` members used in bindings.
- Why a binding can follow a member that another generator wrote.
- Where `[RegisterView]` views are found: [Splat and the view locator](RegisterViewExamples.cs), with a contract, a singleton, a derived view model and a later registration that wins.
- How `[ReactiveCollection]` switches to a replacement collection and `[BindableDerivedList]` exposes a live read-only list. [Review queue](ReviewQueue.cs)
- How [a partial property](Contact.cs) works with a [JSON source generator context](ContactJsonContext.cs) in the same project.
- How a [profile draft](ProfileDraft.cs) saves edits to two reactive fields, observes a dependent name and runs a named `ValueTask` command after review. The [examples](ProfileEditingExamples.cs) also check the initial collection, independent subscriptions and selection of a derived view.

```sh
dotnet run --project src/examples/Documentation/Pages/sourcegenerators -f net10.0
```
