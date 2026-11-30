// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Property-based tests for <see cref="HostedSourceReader"/>.</summary>
public partial class HostedSourceReaderTests
{
    /// <summary>The most interceptors generated for one file.</summary>
    private const int MaxInterceptors = 5;

    /// <summary>The most call sites one interceptor claims.</summary>
    private const int MaxCallSites = 4;

    /// <summary>The longest call-site data string.</summary>
    private const int MaxDataLength = 16;

    /// <summary>The longest interceptor name suffix.</summary>
    private const int MaxSuffixLength = 8;

    /// <summary>Generates the data string of an interception attribute: the base64 alphabet the compiler encodes a call site in.</summary>
    private static readonly Gen<string> CallSiteData =
        Gen.OneOf("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/=".ToCharArray())
            .Array[1, MaxDataLength].Select(static characters => new string(characters));

    /// <summary>Generates the part of an interceptor's name after its prefix.</summary>
    private static readonly Gen<string> InterceptorSuffixes =
        Gen.OneOf("ABCxyz019_".ToCharArray()).Array[1, MaxSuffixLength].Select(static characters => new string(characters));

    /// <summary>
    /// Whatever interceptors a file declares and whatever call sites each claims, the claims map every data string to the
    /// interceptor it decorates, the attributes are dropped and every interceptor loses the receiver's <c>this</c>.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_TryRead_ClaimsEveryDataStringForItsInterceptor()
    {
        var group = Gen.Select(InterceptorSuffixes, CallSiteData.Array[1, MaxCallSites], Gen.Bool);

        await group.Array[1, MaxInterceptors].SampleAsync(static async groups =>
        {
            var source = new StringBuilder("namespace Gen\n{\n    internal static partial class Generated\n    {\n");
            var model = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < groups.Length; i++)
            {
                var (suffix, data, inlineReceiver) = groups[i];
                var name = $"__Intercept_{suffix}";
                foreach (var item in data)
                {
                    _ = source.Append("        [global::System.Runtime.CompilerServices.InterceptsLocation(1, \"").Append(item).Append("\")]\n");
                    model[item] = name;
                }

                _ = source.Append("        internal static int ").Append(name).Append(inlineReceiver ? "(this int value)" : "(\n            this int value)")
                    .Append(" => value;\n\n");
            }

            _ = source.Append("    }\n}\n");

            var read = HostedSourceReader.TryRead(source.ToString(), "Generated", out var result);
            var members = string.Join("\n", result.Members);

            await Assert.That(read).IsTrue();
            await Assert.That(result.Claims.Count).IsEqualTo(model.Count);
            foreach (var entry in model)
            {
                await Assert.That(result.Claims[entry.Key]).IsEqualTo(entry.Value);
            }

            await Assert.That(members).DoesNotContain("InterceptsLocation");
            await Assert.That(members).DoesNotContain("this int");
            await Assert.That(members.Split("__Intercept_").Length - 1).IsEqualTo(groups.Length);
        });
    }
}
