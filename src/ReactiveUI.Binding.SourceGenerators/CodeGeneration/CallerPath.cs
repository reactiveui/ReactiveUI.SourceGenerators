// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.CodeGeneration;

/// <summary>Describes the shortest safe caller-file test for one branch of a generated overload.</summary>
/// <param name="Suffix">The normalized suffix or the compiler's original spelling for an exact match.</param>
/// <param name="Exact">Whether another path ends in this entire relative path.</param>
/// <param name="MatchCase">Whether paths on this line differ only by case.</param>
/// <param name="Mixed">The compiler's spelling if the suffix mixes separators.</param>
internal readonly record struct CallerPath(string Suffix, bool Exact = false, bool MatchCase = false, string? Mixed = null)
{
    /// <summary>Extends the usual two-component suffix only for calls on the same line of the same overload.</summary>
    /// <typeparam name="T">The call-site model.</typeparam>
    /// <param name="calls">The calls reached through this overload, in dispatch order.</param>
    /// <returns>The path test for each call in the same order.</returns>
    internal static CallerPath[] Resolve<T>(T[] calls)
        where T : IClaimableCallSite
    {
        var paths = new CallerPath[calls.Length];
        if (calls.Length == 1)
        {
            paths[0] = new(CodeGeneratorHelpers.ComputePathSuffix(calls[0].CallerFilePath));
            return paths;
        }

        // Link only calls on the same line. The usual case of distinct line numbers takes one pass.
        var heads = new Dictionary<int, int>();
        var previous = new int[calls.Length];
        for (var i = 0; i < calls.Length; i++)
        {
            var call = calls[i];
            var path = call.CallerFilePath;
            paths[i] = new(CodeGeneratorHelpers.ComputePathSuffix(path));
            _ = heads.TryGetValue(call.CallerLineNumber, out previous[i]);
            heads[call.CallerLineNumber] = i + 1;
            for (var j = previous[i] - 1; j >= 0; j = previous[j] - 1)
            {
                var previousPath = calls[j].CallerFilePath;
                if (path == previousPath)
                {
                    continue;
                }

                paths[i] = paths[i].Distinguish(path, previousPath);
                paths[j] = paths[j].Distinguish(previousPath, path);
            }
        }

        return paths;
    }

    /// <summary>Compares a path suffix across separator conventions without copying either full path.</summary>
    /// <param name="path">The competing path.</param>
    /// <param name="suffix">The suffix being tested.</param>
    /// <param name="comparison">Whether case distinguishes the files.</param>
    /// <returns>Whether the other file would match the same branch.</returns>
    private static bool EndsWith(ReadOnlySpan<char> path, ReadOnlySpan<char> suffix, StringComparison comparison)
    {
        if (path.Length < suffix.Length)
        {
            return false;
        }

        var tail = path.Slice(path.Length - suffix.Length);
        while (suffix.IndexOfAny('/', '\\') is var separator and >= 0)
        {
            if (tail[separator] is not ('/' or '\\') || !tail.Slice(0, separator).Equals(suffix.Slice(0, separator), comparison))
            {
                return false;
            }

            tail = tail.Slice(separator + 1);
            suffix = suffix.Slice(separator + 1);
        }

        return tail.Equals(suffix, comparison);
    }

    /// <summary>Finds the first preceding directory that separates two paths without writing an unnecessary root.</summary>
    /// <param name="path">This call's mapped path.</param>
    /// <param name="other">The competing path.</param>
    /// <returns>A condition that excludes the other file.</returns>
    private CallerPath Distinguish(string path, string other)
    {
        var candidate = other.AsSpan();
        var original = path.AsSpan();
        var start = path.Length - Suffix.Length;
        if (Exact || !EndsWith(candidate, original.Slice(start), StringComparison.OrdinalIgnoreCase))
        {
            return this;
        }

        while (EndsWith(candidate, original.Slice(start), StringComparison.Ordinal))
        {
            // The complete mapped file can be a suffix of another file, or differ only in separators.
            if (start == 0)
            {
                return new(path, Exact: true, MatchCase: true);
            }

            start = original.Slice(0, start - 1).LastIndexOfAny('/', '\\') + 1;
        }

        var suffix = original.Slice(start);
        var matchCase = MatchCase || EndsWith(candidate, suffix, StringComparison.OrdinalIgnoreCase);
        var mixed = suffix.IndexOf('/') >= 0 && suffix.IndexOf('\\') >= 0 ? suffix.ToString() : null;
        return new(path[start..].Replace('\\', '/'), MatchCase: matchCase, Mixed: mixed);
    }
}
