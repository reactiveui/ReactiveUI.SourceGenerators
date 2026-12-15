// Temporary: checks that the net11.0-macos Apple test app runs. Removed before the pull request is merged.
using System.Diagnostics;

const string Project = "tests/ReactiveUI.Binding.Apple.Tests/ReactiveUI.Binding.Apple.Tests.csproj";

var failed = 0;
foreach (var configuration in (string[])["Release", "Debug"])
{
    await RunAsync(["test", "--project", Project, "-c", configuration, "--", "--coverage", "--coverage-output-format", "cobertura"]);
    await RunAsync(["test", "--project", Project, "-c", configuration, "--", "--diagnostic", "--diagnostic-verbosity", "Trace"]);
}

return failed;

async Task RunAsync(string[] arguments)
{
    Console.WriteLine($"######## dotnet {string.Join(' ', arguments)}");
    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false };
    foreach (var argument in arguments)
    {
        start.ArgumentList.Add(argument);
    }

    using var process = Process.Start(start)!;
    using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
    try
    {
        await process.WaitForExitAsync(timeout.Token);
        Console.WriteLine($"######## exit {process.ExitCode}");
        failed |= process.ExitCode;
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("######## HUNG");
        failed = 1;
        process.Kill(true);
    }
}
