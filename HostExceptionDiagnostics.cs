using System.Diagnostics;
using System.IO;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Last-resort local diagnostics for failures that escape a host-owned launch boundary.
/// The log is deliberately local and contains exception details, not credentials or tokens.
/// </summary>
internal static class HostExceptionDiagnostics
{
    private static readonly object Sync = new();

    public static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TheSingularityWorkshop",
        "AnyApp",
        "diagnostics.log");

    public static void Record(string boundary, Exception exception)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(boundary);
        ArgumentNullException.ThrowIfNull(exception);

        try
        {
            lock (Sync)
            {
                var directory = Path.GetDirectoryName(LogPath)
                    ?? throw new InvalidOperationException("The diagnostics directory could not be resolved.");
                Directory.CreateDirectory(directory);
                File.AppendAllText(
                    LogPath,
                    $"[{DateTimeOffset.UtcNow:O}] {boundary}{Environment.NewLine}{exception}{Environment.NewLine}{new string('-', 72)}{Environment.NewLine}");
            }
        }
        catch (Exception loggingFailure)
        {
            Trace.TraceError($"AnyApp diagnostics logging failed: {loggingFailure}");
            Trace.TraceError($"Original {boundary} failure: {exception}");
        }
    }
}
