// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Unit tests for the Reactive generator.</summary>
public partial class ReactiveGeneratorTests : TestBase<ReactiveGenerator>
{
    /// <summary>Source containing nested reactive classes used by the nested-class generation test.</summary>
    private const string NestedClassSource = """
            using System;
            using System.Runtime.Serialization;
            using System.Text.Json.Serialization;
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            using System.Reactive.Linq;

            namespace TestNs1
            {
                /// <summary>
                /// TestViewModel3.
                /// </summary>
                public partial class TestViewModel3 : ReactiveObject
                {
                    [Reactive]
                    private float _testVM3Property;

                    [Reactive]
                    private float _testVM3Property2;

                    /// <summary>
                    /// TestInnerClass.
                    /// </summary>
                    public partial class TestInnerClass1 : ReactiveObject
                    {
                        [Reactive]
                        private int _testInner1;

                        [Reactive]
                        private int _testInner11;
                    }

                    /// <summary>
                    /// TestInnerClass.
                    /// </summary>
                    public partial class TestInnerClass2 : ReactiveObject
                    {
                        [Reactive]
                        private int _testInner2;

                        [Reactive]
                        private int _testInner22;

                        /// <summary>
                        /// TestInnerClass4.
                        /// </summary>
                        /// <seealso cref="ReactiveUI.ReactiveObject" />
                        public partial class TestInnerClass3 : ReactiveObject
                        {
                            [Reactive]
                            private int _testInner3;

                            [Reactive]
                            private int _testInner33;
                        }
                    }
                }
            }
            """;

    /// <summary>Preserves keyword identifiers, getter visibility and init-only accessors.</summary>
    /// <returns>The compilation and snapshot checks.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task PreservesStorageAndAccessors() =>
        TestHelper.TestPass("""
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            public class BaseDocument : ReactiveObject
            {
                public virtual int Revision { get; protected set; }
                public string? Caption { get; set; }
                public int Priority { get; set; }
            }

            public partial class Document : BaseDocument
            {
                [Reactive] private string field = "Ada";
                [Reactive] private int @event;
                [Reactive] public required partial string Name { get; init; }
                [Reactive] public partial int Code { private get; set; }
                [Reactive] public partial int @class { get; private protected init; }
                [Reactive] internal partial int Level { get; private set; }
                [Reactive] public sealed override partial int Revision { get; protected set; }
                [Reactive] public new partial string? Caption { get; set; }
                [Reactive] public new virtual partial int Priority { get; set; }
            }
            """);

    /// <summary>Tests that the source generator correctly generates reactive properties.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task Basic()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;

                namespace TestNs;

                public partial class TestVM : ReactiveObject
                {
                    [Reactive]
                    private int _test1 = 10;
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Tests that the source generator correctly generates reactive properties.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task CalledValue()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;

                namespace TestNs;

                public partial class TestVM : ReactiveObject
                {
                    [Reactive]
                    private string value = string.Empty;
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Tests that the source generator correctly generates reactive properties.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task WithAccess()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;

                namespace TestNs;

                public partial class TestVM : ReactiveObject
                {
                    [Reactive(SetModifier = AccessModifier.Protected)]
                    private int _test2 = 10;
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Froms the reactive properies with attributes.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task WithAttributes()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using System.Runtime.Serialization;
                using System.Text.Json.Serialization;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;

                namespace TestNs;

                public partial class TestVM : ReactiveObject
                {
                    [property: JsonInclude]
                    [DataMember]
                    [Reactive]
                    private int _test3 = 10;
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Froms the reactive properties with attributes and access and inheritance.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task WithAttrAccessInherit()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using System.Runtime.Serialization;
                using System.Text.Json.Serialization;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;

                namespace TestNs;

                public partial class TestVM : ReactiveObject
                {
                    [property: JsonInclude]
                    [DataMember]
                    [Reactive(Inheritance = InheritanceModifier.Virtual, SetModifier = AccessModifier.Protected)]
                    private string? _name;
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Froms the reactive properties with attributes and access and inheritance.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task WithIdenticalClass()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using System.Runtime.Serialization;
                using System.Text.Json.Serialization;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;

                namespace TestNs1
                {
                    public partial class TestVM : ReactiveObject
                    {
                        [property: JsonInclude]
                        [DataMember]
                        [Reactive(Inheritance = InheritanceModifier.Virtual, SetModifier = AccessModifier.Protected)]
                        private string? _name;
                    }
                }

                namespace TestNs2
                {
                    public partial class TestVM : ReactiveObject
                    {
                        [property: JsonInclude]
                        [DataMember]
                        [Reactive(Inheritance = InheritanceModifier.Virtual, SetModifier = AccessModifier.Protected)]
                        private string? _name;
                    }
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Froms the reactive properties with nested class.</summary>
    /// <returns>A task to monitor the async.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task WithNestedClass() => TestHelper.TestPass(NestedClassSource);

    /// <summary>Tests that the source generator correctly generates reactive properties.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task WithInit()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;

                namespace TestNs;

                public partial class TestVM : ReactiveObject
                {
                    [Reactive(SetModifier = AccessModifier.Init, UseRequired = true)]
                    private string _mustBeSet;
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Tests that the source generator correctly generates reactive properties.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task Partial()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;

                namespace TestNs;

                public partial class TestVM : ReactiveObject
                {
                    [Reactive]
                    public int Test1 { get; set; }
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }

    /// <summary>Tests reactive property generation from a partial class with AlsoNotify support.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public Task PartialAlsoNotify()
    {
        // Arrange: Setup the source code that matches the generator input expectations.
        const string sourceCode = """
                using System;
                using ReactiveUI;
                using ReactiveUI.SourceGenerators;
                using System.Reactive.Linq;
                namespace TestNs;
                public partial class TestVM : ReactiveObject
                {
                    [Reactive(nameof(OtherNotifyProperty))]
                    private int _test4;

                    // This property is notified when Test4 changes
                    public int OtherNotifyProperty { get; set; }
                }
            """;

        // Act: Initialize the helper and run the generator. Assert: Verify the generated code.
        return TestHelper.TestPass(sourceCode);
    }
}
