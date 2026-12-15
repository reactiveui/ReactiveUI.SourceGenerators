// Temporary: finds where the net11.0-macos Apple test app stops. Removed before the pull request is merged.
using System.Diagnostics;

const string Project = "tests/ReactiveUI.Binding.Apple.Tests/ReactiveUI.Binding.Apple.Tests.csproj";
const string ProjectFolder = "tests/ReactiveUI.Binding.Apple.Tests";
const string Name = "ReactiveUI.Binding.Apple.Tests";

var toolPath = Path.Combine(Path.GetTempPath(), "diag-tools");
await RunAsync("dotnet", ["tool", "install", "dotnet-stack", "--tool-path", toolPath], 180, null);

Variant[] variants =
[
    new("release", "Release", []),
    new("nolink", "Release", ["-p:LinkMode=None"]),
    new("mono", "Release", ["-p:UseMonoRuntime=true"]),
    new("debug", "Debug", []),
];

foreach (var variant in variants)
{
    Console.WriteLine($"################ VARIANT {variant.Label}");
    Delete(Path.Combine(ProjectFolder, "bin"));
    Delete(Path.Combine(ProjectFolder, "obj"));
    await RunAsync("dotnet", ["build", Project, "-c", variant.Configuration, "-f", "net11.0-macos", ..variant.Properties, "-v", "q", "--nologo"], 900, null);

    var bin = Path.Combine(ProjectFolder, "bin");
    var app = Directory.Exists(bin)
        ? Directory.EnumerateFiles(bin, Name, SearchOption.AllDirectories)
            .FirstOrDefault(static file => file.Contains(".app/Contents/MacOS/", StringComparison.Ordinal))
        : null;
    if (app is null)
    {
        Console.WriteLine($"######## {variant.Label}: no app bundle");
        continue;
    }

    app = Path.GetFullPath(app);
    var diagnostics = Path.GetFullPath($"TestResults/diag-{variant.Label}");
    Console.WriteLine($"######## {variant.Label}: --help");
    await RunAsync(app, ["--help"], 60, toolPath);
    Console.WriteLine($"######## {variant.Label}: plain run");
    await RunAsync(app, ["--diagnostic", "--diagnostic-verbosity", "Trace", "--diagnostic-synchronous-write", "--results-directory", diagnostics], 60, toolPath);
    Console.WriteLine($"######## {variant.Label}: coverage run");
    await RunAsync(app, ["--diagnostic", "--diagnostic-verbosity", "Trace", "--diagnostic-synchronous-write", "--coverage", "--coverage-output-format", "cobertura", "--results-directory", diagnostics], 60, toolPath);
}

async Task RunAsync(string file, string[] arguments, int seconds, string? stackToolPath)
{
    Console.WriteLine($"$ {file} {string.Join(' ', arguments)}");
    var start = new ProcessStartInfo(file) { UseShellExecute = false };
    foreach (var argument in arguments)
    {
        start.ArgumentList.Add(argument);
    }

    using var process = Process.Start(start)!;
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
    try
    {
        await process.WaitForExitAsync(timeout.Token);
        Console.WriteLine($"-> exit {process.ExitCode}");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine($"-> HUNG after {seconds}s, pid {process.Id}");
        if (stackToolPath is not null)
        {
            await RunAsync("sample", [$"{process.Id}", "2"], 90, null);
            await RunAsync(Path.Combine(stackToolPath, "dotnet-stack"), ["report", "-p", $"{process.Id}"], 90, null);
        }

        process.Kill(true);
    }
}

static void Delete(string folder)
{
    if (Directory.Exists(folder))
    {
        Directory.Delete(folder, true);
    }
}

internal sealed record Variant(string Label, string Configuration, string[] Properties);
