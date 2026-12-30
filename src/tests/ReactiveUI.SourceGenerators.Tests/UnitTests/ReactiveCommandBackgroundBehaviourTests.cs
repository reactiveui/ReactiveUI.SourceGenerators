// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.Loader;
using System.Windows.Input;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Runs generated task commands to check which thread <c>RunInBackground</c> starts them on.</summary>
public class ReactiveCommandBackgroundBehaviourTests
{
    /// <summary>A view model whose commands report the thread they ran on.</summary>
    private const string Source = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using ReactiveUI;
        using ReactiveUI.Primitives.Concurrency;
        using ReactiveUI.SourceGenerators;

        namespace Behaviour;

        public partial class ViewModel : ReactiveObject
        {
            private readonly struct NumberStream : IObservable<int>, IDisposable
            {
                public IDisposable Subscribe(IObserver<int> observer)
                {
                    observer.OnNext(42);
                    observer.OnCompleted();
                    return this;
                }

                public void Dispose() { }
            }

            public TaskCompletionSource<int> Ran { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public int Parameter { get; private set; }

            public bool CanCancel { get; private set; }

            public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<bool> Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public ReactiveProperty<bool> CanSave { get; } = new(false, Sequencer.Immediate, false, false);

            public bool HasChanges
            {
                get => _hasChanges;
                set => this.RaiseAndSetIfChanged(ref _hasChanges, value);
            }

            private bool _hasChanges;

            [ReactiveCommand(CanExecute = nameof(CanSave), OutputScheduler = "Sequencer.Immediate")]
            private void Save() { }

            private IObservable<bool> Ready(int count) => throw new InvalidOperationException();
            private IObservable<bool> Ready() => CanSave;

            [ReactiveCommand(CanExecute = nameof(Ready), OutputScheduler = "Sequencer.Immediate")]
            private void Publish() { }

            [ReactiveCommand(CanExecute = nameof(HasChanges), OutputScheduler = "Sequencer.Immediate")]
            private void Commit() { }

            [ReactiveCommand(Name = "OpenLocal")]
            private Task<string> OpenAsync() => Task.FromResult("local");

            [ReactiveCommand(Name = "OpenRemote")]
            private Task<string> OpenAsync(CancellationToken token) => Task.FromResult(token.CanBeCanceled ? "remote" : "missing");

            [ReactiveCommand]
            private NumberStream StreamNumbers() => new();

            [ReactiveCommand(AwaitValueTask = true)]
            private ValueTask<int> FailAsync() => ValueTask.FromException<int>(new InvalidOperationException("Request failed"));

            [ReactiveCommand(AwaitValueTask = true)]
            private async ValueTask WatchAsync(CancellationToken token)
            {
                Started.SetResult();
                try
                {
                    await new TaskCompletionSource().Task.WaitAsync(token);
                }
                finally
                {
                    Cancelled.SetResult(token.IsCancellationRequested);
                }
            }

            [ReactiveCommand(AwaitValueTask = true, Name = "Fetch")]
            private ValueTask<int> FetchAsync(int value, CancellationToken token)
            {
                Parameter = value;
                CanCancel = token.CanBeCanceled;
                return ValueTask.FromResult(value);
            }

            [ReactiveCommand(AwaitValueTask = true, Name = "Price")]
            private ValueTask<int> p(int amount) => ValueTask.FromResult(amount);

            [ReactiveCommand(RunInBackground = true, Name = "Count")]
            private Task<int> ct(int count, CancellationToken token) => Task.FromResult(token.CanBeCanceled ? count : -1);

            [ReactiveCommand(RunInBackground = true)]
            private Task Background()
            {
                Ran.SetResult(Environment.CurrentManagedThreadId);
                return Task.CompletedTask;
            }

            [ReactiveCommand(RunInBackground = true)]
            private Task<int> WithParameter(int value, CancellationToken token)
            {
                Parameter = value;
                CanCancel = token.CanBeCanceled;
                Ran.SetResult(Environment.CurrentManagedThreadId);
                return Task.FromResult(value);
            }

            [ReactiveCommand]
            private Task Foreground()
            {
                Ran.SetResult(Environment.CurrentManagedThreadId);
                return Task.CompletedTask;
            }
        }
        """;

    /// <summary>The parameter the parameterised command is executed with.</summary>
    private const int CommandParameter = 42;

    /// <summary>How long a command is given to report that it ran.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Concrete streams and Boolean properties both gate the generated command.</summary>
    /// <returns>The command-state assertions.</returns>
    [Test]
    public async Task CommandsTrackBothKindsOfCondition()
    {
        var model = CreateViewModel();
        var save = (ICommand)GetProperty(model, "SaveCommand");
        var publish = (ICommand)GetProperty(model, "PublishCommand");
        var commit = (ICommand)GetProperty(model, "CommitCommand");
        var canSave = (ReactiveProperty<bool>)GetProperty(model, "CanSave");
        var changes = model.GetType().GetProperty("HasChanges")!;

        await Assert.That(save.CanExecute(null)).IsFalse();
        await Assert.That(publish.CanExecute(null)).IsFalse();
        await Assert.That(commit.CanExecute(null)).IsFalse();
        canSave.Value = true;
        changes.SetValue(model, true);
        await Assert.That(save.CanExecute(null)).IsTrue();
        await Assert.That(publish.CanExecute(null)).IsTrue();
        await Assert.That(commit.CanExecute(null)).IsTrue();
        canSave.Value = false;
        changes.SetValue(model, false);
        await Assert.That(save.CanExecute(null)).IsFalse();
        await Assert.That(publish.CanExecute(null)).IsFalse();
        await Assert.That(commit.CanExecute(null)).IsFalse();
    }

    /// <summary>A value task yields its result and receives the command's cancellation token.</summary>
    /// <param name="token">Cancels the wait for command output.</param>
    /// <returns>The command-result assertions.</returns>
    [Test]
    public async Task AwaitsValueTaskOnce(CancellationToken token)
    {
        var model = CreateViewModel();
        var fetch = (ReactiveCommand<int, int>)GetProperty(model, "Fetch");
        var result = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = fetch.Execute(CommandParameter).Subscribe(result.SetResult);
        await Assert.That(await result.Task.WaitAsync(Timeout, token)).IsEqualTo(CommandParameter);
        await Assert.That((bool)GetProperty(model, "CanCancel")).IsTrue();
    }

    /// <summary>A generated lambda parameter cannot hide the method it calls.</summary>
    /// <param name="property">The command that adapts the method.</param>
    /// <param name="token">Cancels the wait for command output.</param>
    /// <returns>The forwarded argument assertion.</returns>
    [Test]
    [Arguments("Price")]
    [Arguments("Count")]
    public async Task LambdaParametersLeaveMethodVisible(string property, CancellationToken token)
    {
        using var command = (ReactiveCommand<int, int>)GetProperty(CreateViewModel(), property);
        var result = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = command.Execute(CommandParameter).Subscribe(result.SetResult);
        await Assert.That(await result.Task.WaitAsync(Timeout, token)).IsEqualTo(CommandParameter);
    }

    /// <summary>An explicit name disambiguates overloads with and without a cancellation token.</summary>
    /// <param name="property">The name supplied to the generator.</param>
    /// <param name="expected">The value the corresponding overload publishes.</param>
    /// <param name="token">Cancels the wait for the result.</param>
    /// <returns>The command-result assertions.</returns>
    [Test]
    [Arguments("OpenLocal", "local")]
    [Arguments("OpenRemote", "remote")]
    public async Task ExecutesTheNamedOverload(string property, string expected, CancellationToken token)
    {
        using var command = (ReactiveCommand<Primitives.RxVoid, string>)GetProperty(CreateViewModel(), property);
        var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = command.Execute().Subscribe(result.SetResult);
        await Assert.That(await result.Task.WaitAsync(Timeout, token)).IsEqualTo(expected);
    }

    /// <summary>A value type implementing an observable produces its element through the observable factory.</summary>
    /// <param name="token">Cancels the wait for output.</param>
    /// <returns>The emitted value assertion.</returns>
    [Test]
    public async Task ExecutesValueTypeObservable(CancellationToken token)
    {
        using var command = (ReactiveCommand<Primitives.RxVoid, int>)GetProperty(CreateViewModel(), "StreamNumbersCommand");
        var result = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = command.Execute().Subscribe(result.SetResult);
        await Assert.That(await result.Task.WaitAsync(Timeout, token)).IsEqualTo(CommandParameter);
    }

    /// <summary>A failed value task publishes its exception through the command's error stream.</summary>
    /// <param name="token">Cancels the wait for error notification.</param>
    /// <returns>The exception assertions.</returns>
    [Test]
    public async Task PublishesValueTaskFailure(CancellationToken token)
    {
        using var command = (ReactiveCommand<Primitives.RxVoid, int>)GetProperty(CreateViewModel(), "FailCommand");
        var failure = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var errors = command.ThrownExceptions.Subscribe(failure.SetResult);
        using var execution = command.Execute().Subscribe(static _ => { }, static _ => { });
        var exception = await failure.Task.WaitAsync(Timeout, token);
        await Assert.That(exception).IsTypeOf<InvalidOperationException>();
        await Assert.That(exception.Message).IsEqualTo("Request failed");
    }

    /// <summary>Disposing the execution cancels a pending value task.</summary>
    /// <param name="token">Cancels the wait for the execution to start and finish.</param>
    /// <returns>The cancellation assertions.</returns>
    [Test]
    public async Task CancelsValueTaskOnDisposal(CancellationToken token)
    {
        var model = CreateViewModel();
        using var command = (ReactiveCommand<Primitives.RxVoid, Primitives.RxVoid>)GetProperty(model, "WatchCommand");
        using (command.Execute().Subscribe(static _ => { }))
        {
            await ((TaskCompletionSource)GetProperty(model, "Started")).Task.WaitAsync(Timeout, token);
        }

        await Assert.That(await ((TaskCompletionSource<bool>)GetProperty(model, "Cancelled")).Task.WaitAsync(Timeout, token)).IsTrue();
    }

    /// <summary>A task command with <c>RunInBackground</c> runs its method on another thread.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public async Task RunInBackgroundStartsTheTaskOffTheCallingThread()
    {
        var viewModel = CreateViewModel();

        var (callingThread, ranOn) = Execute(viewModel, "BackgroundCommand", null);

        await Assert.That(ranOn).IsNotEqualTo(callingThread);
    }

    /// <summary>The background lambda passes the command parameter and a cancellable token to the method.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public async Task RunInBackgroundPassesTheParameterAndToken()
    {
        var viewModel = CreateViewModel();

        var (callingThread, ranOn) = Execute(viewModel, "WithParameterCommand", CommandParameter);

        await Assert.That(ranOn).IsNotEqualTo(callingThread);
        await Assert.That((int)GetProperty(viewModel, "Parameter")).IsEqualTo(CommandParameter);
        await Assert.That((bool)GetProperty(viewModel, "CanCancel")).IsTrue();
    }

    /// <summary>A task command without <c>RunInBackground</c> still starts its method on the calling thread.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public async Task WithoutRunInBackgroundTheTaskStartsOnTheCallingThread()
    {
        var viewModel = CreateViewModel();

        var (callingThread, ranOn) = Execute(viewModel, "ForegroundCommand", null);

        await Assert.That(ranOn).IsEqualTo(callingThread);
    }

    /// <summary>Executes a command from a dedicated thread and waits for its method to report the thread it ran on.</summary>
    /// <param name="viewModel">The view model.</param>
    /// <param name="commandName">The generated command property.</param>
    /// <param name="parameter">The command parameter.</param>
    /// <returns>The thread that executed the command, and the thread the method ran on.</returns>
    /// <exception cref="TimeoutException">Thrown when the method does not report in time.</exception>
    /// <remarks>
    /// The executing thread stays alive until the method reports, so no other thread can share its id. A thread pool
    /// thread would not do: the pool could run the background work on the very thread that queued it.
    /// </remarks>
    private static (int CallingThread, int RanOn) Execute(object viewModel, string commandName, object? parameter)
    {
        var command = (ICommand)GetProperty(viewModel, commandName);
        var ran = ((TaskCompletionSource<int>)GetProperty(viewModel, "Ran")).Task;
        var callingThread = 0;
        var thread = new Thread(() =>
        {
            callingThread = Environment.CurrentManagedThreadId;
            command.Execute(parameter);
            _ = SpinWait.SpinUntil(() => ran.IsCompleted, Timeout);
        });
        thread.Start();
        thread.Join();

        return ran.IsCompletedSuccessfully
            ? (callingThread, ran.Result)
            : throw new TimeoutException($"{commandName} did not run.");
    }

    /// <summary>Reads a public property of the view model.</summary>
    /// <param name="viewModel">The view model.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property's value.</returns>
    private static object GetProperty(object viewModel, string name) => viewModel.GetType().GetProperty(name)!.GetValue(viewModel)!;

    /// <summary>Generates, compiles and loads the view model.</summary>
    /// <returns>An instance of the view model.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>!emit.Success</c>.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "SES1402", Justification = "The test loads the assembly it has just compiled from its own source.")]
    private static object CreateViewModel()
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var compilation = CSharpCompilation.Create(
            "ReactiveCommandBackgroundBehaviour",
            [CSharpSyntaxTree.ParseText(Source, parseOptions)],
            TestCompilationReferences.CreatePortableDefault(),
            new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        _ = CSharpGeneratorDriver
            .Create([new ReactiveCommandGenerator().AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);

        using var image = new MemoryStream();
        var emit = output.Emit(image);
        if (!emit.Success)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, emit.Diagnostics));
        }

        image.Position = 0;
        var assembly = new AssemblyLoadContext(nameof(ReactiveCommandBackgroundBehaviourTests), isCollectible: true).LoadFromStream(image);
        return Activator.CreateInstance(assembly.GetType("Behaviour.ViewModel", throwOnError: true)!)!;
    }
}
