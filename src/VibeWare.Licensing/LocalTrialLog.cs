// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Security;

namespace VibeWare.Licensing;

/// <summary>Writes a small local diagnostic log with one previous copy per product.</summary>
internal sealed class LocalTrialLog
{
    private const int MaxBytes = 128 * 1024;
    private readonly string path;
    private readonly TimeProvider clock;

    /// <param name="path">Product-specific log path in the user's profile.</param>
    /// <param name="clock">UTC clock used for event timestamps.</param>
    internal LocalTrialLog(string path, TimeProvider clock)
    {
        this.path = path;
        this.clock = clock;
    }

    /// <param name="eventName">Stable event name without paths or user data.</param>
    /// <param name="error">Optional error type and numeric code to include.</param>
    internal void Write(string eventName, Exception? error = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var current = new FileInfo(path);
            if (current.Exists && current.Length >= MaxBytes) File.Move(path, path + ".1", overwrite: true);
            string detail = error is null
                ? ""
                : string.Create(CultureInfo.InvariantCulture, $" error={error.GetType().Name} code=0x{error.HResult:X8}");
            File.AppendAllText(path, string.Create(CultureInfo.InvariantCulture,
                $"{clock.GetUtcNow():O} {eventName}{detail}{Environment.NewLine}"));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or SecurityException)
        {
            // Logging must never prevent an app from continuing.
        }
    }
}
