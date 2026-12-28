using System.Diagnostics;

namespace Bon.Benchmarks.Comparison;

internal static class ProcessRunner
{
    /// <summary>
    /// Returns the output of the process. Throws an exception if the process fails.
    /// </summary>
    public static async Task<string> Run(string fileName, string[] args, params (string Name, string Value)[] environment)
    {
        var startInfo = new ProcessStartInfo(fileName, args) { RedirectStandardOutput = true };

        foreach (var (name, value) in environment)
        {
            startInfo.Environment[name] = value;
        }

        using var process = Process.Start(startInfo)!;
        var output = (await process.StandardOutput.ReadToEndAsync()).Trim();
        await process.WaitForExitAsync();

        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException($"'{fileName} {string.Join(' ', args)}' failed. {output}");
    }
}
