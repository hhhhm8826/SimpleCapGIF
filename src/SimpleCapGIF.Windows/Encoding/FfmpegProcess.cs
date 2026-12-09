using System.Diagnostics;
using SimpleCapGIF.Windows.Capture;

using SimpleCapGIF.Localization;

namespace SimpleCapGIF.Windows.Encoding;

internal static class FfmpegProcess
{
    internal static Process Start(string executable, IEnumerable<string> arguments, bool redirectInput)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = redirectInput,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException(AppStrings.FfmpegStartFailed);
        }

        OperationDiagnostics.Current?.Track(process, Path.GetFileNameWithoutExtension(executable));
        return process;
    }

    /// <summary>
    /// Drains a redirected pipe without occupying a thread-pool worker. ReadToEndAsync on these pipes blocks a
    /// worker until the process exits, which on PCs with few cores starves frame writes that need the same pool.
    /// The read ends when the process exits, so canceled callers must terminate the process.
    /// </summary>
    internal static Task<string> ReadToEndOnDedicatedThread(StreamReader reader) => Task.Factory.StartNew(
        reader.ReadToEnd,
        CancellationToken.None,
        TaskCreationOptions.LongRunning,
        TaskScheduler.Default);

    internal static async Task<int> WaitForExitAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await TerminateAsync(process).ConfigureAwait(false);
            throw;
        }

        return process.ExitCode;
    }

    internal static async Task TerminateAsync(Process process)
    {
        if (process.HasExited) return;

        if (process.StartInfo.RedirectStandardInput)
        {
            try
            {
                process.StandardInput.Close();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                return;
            }
            catch (OperationCanceledException)
            {
            }
            catch (InvalidOperationException) when (process.HasExited)
            {
                return;
            }
        }

        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
        }

        if (!process.HasExited)
        {
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }
}
