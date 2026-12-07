using System.Diagnostics;
using System.ComponentModel;
using System.IO;

namespace MDXTool.Services;

public sealed record AdbCommandResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut)
{
    public bool Succeeded => !TimedOut && ExitCode == 0;
}

public sealed record AdbDevice(string Serial, string State)
{
    public bool IsAuthorized => string.Equals(State, "device", StringComparison.OrdinalIgnoreCase);
}

public sealed class AdbService
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    public string AdbPath { get; } = Path.Combine(
        AppContext.BaseDirectory,
        "platform-tools",
        "adb.exe");

    public bool IsAvailable => File.Exists(AdbPath);

    public async Task<AdbCommandResult> RunAsync(
        IEnumerable<string> arguments,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return new AdbCommandResult(-1, string.Empty,
                $"Bundled ADB was not found at {AdbPath}.", false);
        }

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = AdbPath,
                WorkingDirectory = Path.GetDirectoryName(AdbPath)!,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        try
        {
            if (!process.Start())
            {
                return new AdbCommandResult(-1, string.Empty, "ADB could not be started.", false);
            }

            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errorTask = process.StandardError.ReadToEndAsync();
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout ?? DefaultTimeout);

            try
            {
                await process.WaitForExitAsync(timeoutSource.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                TryKill(process);
                return new AdbCommandResult(-1, await outputTask, await errorTask,
                    true);
            }

            return new AdbCommandResult(
                process.ExitCode,
                await outputTask,
                await errorTask,
                false);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            return new AdbCommandResult(-1, string.Empty, exception.Message, false);
        }
    }

    public async Task<IReadOnlyList<AdbDevice>> GetDevicesAsync(
        CancellationToken cancellationToken = default)
    {
        AdbCommandResult result = await RunAsync(["devices"], cancellationToken: cancellationToken);
        if (!result.Succeeded)
        {
            return [];
        }

        return result.StandardOutput
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => !line.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase))
            .Select(line => line.Split(['\t', ' '], StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length >= 2)
            .Select(parts => new AdbDevice(parts[0], parts[1]))
            .ToArray();
    }

    private static void TryKill(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }
    }
}
