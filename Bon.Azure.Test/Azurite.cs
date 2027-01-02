using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Azure.Storage.Blobs;

namespace Bon.Azure.Test;

/// <summary>
/// Runs Azurite, the storage emulator of Microsoft, while the tests run. It uses a free port, a random key and a temporary directory.
/// Azurite is a part of Visual Studio. Set the environment variable BON_AZURITE to the path of the executable to use another one.
/// </summary>
public sealed class Azurite : IAsyncLifetime
{
    public const string Container = "bon";

    private const string Account = "bon";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"bon-azurite-{Guid.NewGuid():N}");
    private Process? _process;

    public string ConnectionString { get; private set; } = "";

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        var port = GetFreePort();
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        ConnectionString =
            $"DefaultEndpointsProtocol=http;AccountName={Account};AccountKey={key};BlobEndpoint=http://127.0.0.1:{port}/{Account};";

        // Without skipApiVersionCheck an Azurite that is older than the Azure package rejects all requests.
        string[] arguments =
            ["--blobHost", "127.0.0.1", "--blobPort", $"{port}", "--queuePort", "0", "--tablePort", "0", "--location", _directory,
                "--silent", "--disableTelemetry", "--skipApiVersionCheck"];
        var startInfo = new ProcessStartInfo(FindExecutable(), arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        {
            // Otherwise Azurite keeps running if the test process is killed.
            startInfo.KillOnParentExit = true;
        }

        startInfo.Environment["AZURITE_ACCOUNTS"] = $"{Account}:{key}";
        _process = Process.Start(startInfo)!;

        await WaitForPortAsync(port);
        await new BlobServiceClient(ConnectionString).CreateBlobContainerAsync(Container);
    }

    public async Task DisposeAsync()
    {
        if (_process is not null)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync();
            _process.Dispose();
        }

        Directory.Delete(_directory, recursive: true);
    }

    private async Task WaitForPortAsync(int port)
    {
        for (var stopwatch = Stopwatch.StartNew(); ; await Task.Delay(100))
        {
            try
            {
                using var client = new TcpClient();
                await client.ConnectAsync(IPAddress.Loopback, port);

                return;
            }
            catch (SocketException) when (stopwatch.Elapsed < TimeSpan.FromSeconds(30))
            {
                if (_process!.HasExited)
                {
                    throw new InvalidOperationException($"Azurite has stopped with exit code {_process.ExitCode}.");
                }
            }
        }
    }

    /// <summary>
    /// Another program can take the port before Azurite opens it. Then the tests fail, but this is too rare to handle.
    /// </summary>
    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string FindExecutable()
    {
        if (Environment.GetEnvironmentVariable("BON_AZURITE") is { Length: > 0 } path)
        {
            return path;
        }

        // The path is <Visual Studio>\<version>\<edition>\Common7\...
        var visualStudio = new DirectoryInfo(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft Visual Studio"));
        var executables = visualStudio.Exists ?
            visualStudio.GetDirectories()
                .SelectMany(version => version.GetDirectories())
                .Select(edition => Path.Combine(
                    edition.FullName, "Common7", "IDE", "Extensions", "Microsoft", "Azure Storage Emulator", "azurite.exe")) :
            [];

        return executables.Where(File.Exists).MaxBy(File.GetLastWriteTimeUtc) ?? throw new InvalidOperationException(
            "Azurite was not found. Install Visual Studio with the Azure workload, or set BON_AZURITE to the path of the executable.");
    }
}
