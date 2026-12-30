// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Snapshot tests for WhenAny (IObservedChange-wrapping) invocation generation.</summary>
public class WhenAnyGeneratorTests
{
    /// <summary>Sharing a subscription implementation leaves each caller's projection and observer independent.</summary>
    /// <param name="intercept">Whether to enable interception on supporting compilers.</param>
    /// <returns>The generated source and runtime assertions.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task EquivalentPathsKeepIndependentSelectors(bool intercept)
    {
        const string source = """
            using System;
            using System.ComponentModel;
            using ReactiveUI.Binding;
            public class Quote : INotifyPropertyChanged, IObserver<int>
            {
                public event PropertyChangedEventHandler? PropertyChanged;
                public int Net => 10;
                public IObservable<int> Prices => this.WhenChanged(x => x.Net);
                public int Value { get; set; }
                public void OnNext(int value) => Value = value;
                public void OnError(Exception error) => throw error;
                public void OnCompleted() { }
                public static bool Run()
                {
                    var quote = new Quote();
                    var one = new Quote();
                    var two = new Quote();
                    using var first = quote.WhenAny(x => x.Net, change => change.Value + 1).Subscribe(one);
                    using var second = quote.WhenAny(item => item.Net, change => change.Value * 2).Subscribe(two);
                    if (one.Value != 11 || two.Value != 20) return false;
                    using var third = quote.WhenAnyObservable(x => x.Prices).Subscribe(one);
                    using var fourth = quote.WhenAnyObservable(model => model.Prices).Subscribe(two);
                    return one.Value == 10 && two.Value == 10;
                }
            }
            """;
        var options = TestHelper.InterceptingParseOptionsFor(LanguageVersion.CSharp14);
        var result = intercept
            ? TestHelper.RunGeneratorBeside(TestHelper.CreateCompilation(source, options, false, "SharedObservations", []), options, [])
            : await TestHelper.TestPassWithResult(source, typeof(WhenAnyGeneratorTests), LanguageVersion.CSharp10);
        await result.CompilationSucceeds();
        await result.GeneratedSourceContainsCount("WhenAnyDispatch.g.cs", "private static global::System.IObservable<int> __WhenAny_", 1);
        await result.GeneratedSourceContainsCount("WhenAnyObservableDispatch.g.cs", "private static global::System.IObservable<int> __WhenAnyObservable_", 1);
        var (assembly, context) = TestHelper.EmitAndLoad(result);
        try
        {
            var run = assembly.GetType("Quote")!.GetMethod("Run", BindingFlags.Static | BindingFlags.Public)!;
            await Assert.That((bool)run.Invoke(null, null)!).IsTrue();
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>Verifies WhenAny with a single property on an INPC class.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SingleProperty_INPC()
    {
        var source = SharedSourceReader.ReadScenario("WhenAny/SinglePropertyINPC");
        var result =
            await TestHelper.TestPassWithResult(source, typeof(WhenAnyGeneratorTests), LanguageVersion.CSharp10);
        await result.CompilationSucceeds();
        await result.HasNoGeneratorDiagnostics();
    }

    /// <summary>Verifies WhenAny with two properties and a selector combining IObservedChange values.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MultiProperty_TwoProperties()
    {
        var source = SharedSourceReader.ReadScenario("WhenAny/MultiPropertyTwoProperties");
        var result =
            await TestHelper.TestPassWithResult(source, typeof(WhenAnyGeneratorTests), LanguageVersion.CSharp10);
        await result.CompilationSucceeds();
        await result.HasNoGeneratorDiagnostics();
    }

    /// <summary>
    /// Verifies that WhenAny generates CallerFilePath dispatch when targeting pre-C# 10.
    /// CompilationSucceeds is omitted because the CallerFilePath stub signature is ambiguous
    /// with the runtime extension method in this test harness (both assemblies are referenced).
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SingleProperty_INPC_CallerFilePath()
    {
        var source = SharedSourceReader.ReadScenario("WhenAny/SinglePropertyINPC");
        var result = await TestHelper.TestPassWithResult(
            source,
            typeof(WhenAnyGeneratorTests),
            TestHelper.FallbackLanguageVersion(nullableEnabled: true));
        await result.HasNoGeneratorDiagnostics();
    }

    /// <summary>Verifies WhenAny with a deep property chain (x => x.Child.Name) to cover the deep chain branch.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SingleProperty_DeepChain()
    {
        var source = SharedSourceReader.ReadScenario("WhenAny/DeepPropertyChain");
        var result =
            await TestHelper.TestPassWithResult(source, typeof(WhenAnyGeneratorTests), LanguageVersion.CSharp10);
        await result.CompilationSucceeds();
        await result.HasNoGeneratorDiagnostics();
    }

    /// <summary>Verifies WhenAny with multiple properties where one uses a deep chain to cover the multi-property deep chain branch.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MultiProperty_DeepChain()
    {
        var source = SharedSourceReader.ReadScenario("WhenAny/MultiPropertyDeepChain");
        var result =
            await TestHelper.TestPassWithResult(source, typeof(WhenAnyGeneratorTests), LanguageVersion.CSharp10);
        await result.CompilationSucceeds();
        await result.HasNoGeneratorDiagnostics();
    }

    /// <summary>Verifies WhenAny with multiple invocations sharing the same type signature to cover the else-if dispatch branch.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MultipleInvocations_SameTypeSignature()
    {
        var source = SharedSourceReader.ReadScenario("WhenAny/MultipleInvocationsSameType");
        var result =
            await TestHelper.TestPassWithResult(source, typeof(WhenAnyGeneratorTests), LanguageVersion.CSharp10);
        await result.CompilationSucceeds();
        await result.HasNoGeneratorDiagnostics();
    }
}
