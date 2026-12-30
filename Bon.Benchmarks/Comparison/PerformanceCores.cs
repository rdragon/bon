using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Bon.Benchmarks.Comparison;

/// <summary>
/// Some processors have both fast and slow cores. A benchmark can take twice as long on a slow core, so all benchmarks that are
/// compared should run on the same kind of core.
/// </summary>
internal static partial class PerformanceCores
{
    /// <summary>
    /// Makes the current process and the processes that it starts only use the fastest cores.
    /// Does nothing if this is not Windows or if there are more than 64 logical processors.
    /// </summary>
    public static void UseForCurrentProcess()
    {
        if (OperatingSystem.IsWindows() && Environment.ProcessorCount <= 64)
        {
            Process.GetCurrentProcess().ProcessorAffinity = GetAffinityMask();
        }
    }

    private static nint GetAffinityMask()
    {
        GetSystemCpuSetInformation(null, 0, out var length, 0, 0);
        var buffer = new byte[length];

        if (!GetSystemCpuSetInformation(buffer, length, out _, 0, 0))
        {
            throw new InvalidOperationException("Failed to get the kinds of the cores.");
        }

        // See SYSTEM_CPU_SET_INFORMATION in the Windows documentation for the offsets.
        var cores = buffer
            .Chunk(BitConverter.ToInt32(buffer))
            .Select(entry => (LogicalProcessorIndex: entry[14], EfficiencyClass: entry[18]))
            .ToArray();

        var fastest = cores.Max(core => core.EfficiencyClass);

        return cores
            .Where(core => core.EfficiencyClass == fastest)
            .Aggregate((nint)0, (mask, core) => mask | (nint)1 << core.LogicalProcessorIndex);
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemCpuSetInformation(
        [Out] byte[]? information, int bufferLength, out int returnedLength, nint process, int flags);
}
