// SPDX-License-Identifier: MIT
using System.Security;
using System.ComponentModel;
using System.Text;
using System.Text.Json;

namespace VibeWare.Licensing;

/// <summary>Describes the local trial without granting or revoking access to the application.</summary>
public readonly record struct LocalTrialStatus(DateTimeOffset? ExpiresAt, int DaysRemaining, bool OnboardingSeen,
    bool StateInvalid)
{
    public bool IsExpired => ExpiresAt.HasValue && DaysRemaining == 0;
}

/// <summary>Tracks 21 days of elapsed time for one product and Windows user.</summary>
public sealed class LocalTrial
{
    public const int DurationDays = 21;
    private const int FormatVersion = 1;
    private const int MaxRecordBytes = 16 * 1024;
    private readonly string? path;
    private readonly byte[] protectionContext;
    private readonly LocalTrialLog? log;
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private State? state;
    private DateTimeOffset anchorUtc;
    private long anchorTimestamp;
    private bool stateInvalid;
    private bool expiryLogged;
    private bool clockRollbackLogged;
    private string? lastFailure;

    /// <param name="path">Location of the local product record, or null if profile storage is unavailable.</param>
    /// <param name="productId">Product identity used to bind the protected record.</param>
    /// <param name="clock">Source of UTC time and monotonic timestamps.</param>
    /// <param name="log">Optional local diagnostic destination.</param>
    private LocalTrial(string? path, string productId, TimeProvider clock, LocalTrialLog? log)
    {
        this.path = path;
        this.clock = clock;
        this.log = log;
        protectionContext = Encoding.UTF8.GetBytes("VibeWare.Licensing/v1/" + productId);
        anchorUtc = clock.GetUtcNow();
        anchorTimestamp = clock.GetTimestamp();
    }

    public LocalTrialStatus Status
    {
        get
        {
            lock (gate)
            {
                if (state is not { } record) return new(null, 0, false, stateInvalid);
                var deadline = record.StartedUtc.AddDays(DurationDays);
                int days = (int)Math.Clamp(Math.Ceiling((deadline - EffectiveUtcNow()).TotalDays), 0, DurationDays);
                return new(deadline, days, record.OnboardingSeen, stateInvalid);
            }
        }
    }

    /// <summary>Loads or starts this product's trial in the current Windows user's profile.</summary>
    /// <param name="productId">Stable lowercase identifier shared by all direct distributions of the product.</param>
    /// <param name="clock">Optional time source supplied by the app.</param>
    /// <exception cref="ArgumentException">The product identifier is empty or contains invalid characters.</exception>
    public static LocalTrial Open(string productId, TimeProvider? clock = null)
    {
        if (string.IsNullOrEmpty(productId) || productId.Any(c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')))
            throw new ArgumentException("Use lowercase ASCII letters, digits or hyphens for the trial product ID.", nameof(productId));

        var time = clock ?? TimeProvider.System;
        string profile = OperatingSystem.IsWindows()
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : "";
        if (string.IsNullOrEmpty(profile)) return new LocalTrial(null, productId, time, null);

        var root = Path.Combine(profile, "VibeWare", "Licensing");
        var path = Path.Combine(root, "Trials", productId + ".json");
        var log = new LocalTrialLog(Path.Combine(root, "Logs", productId + ".log"), time);
        var trial = new LocalTrial(path, productId, time, log);
        trial.Refresh();
        return trial;
    }

    /// <summary>Loads shared state and records the current observation. Read failures preserve the last in-memory state.</summary>
    public void Refresh() => Update(completeOnboarding: false);

    /// <summary>Records that the product's first-launch experience was completed.</summary>
    public bool MarkOnboardingSeen() => Update(completeOnboarding: true);

    /// <param name="completeOnboarding">Whether to record successful onboarding.</param>
    private bool Update(bool completeOnboarding)
    {
        if (path is null) return false;

        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var lease = OpenLock(path + ".lock");
                var stored = ReadState(path);
                if (stored is null && (lease.Length > 0 || state is not null))
                    throw new InvalidDataException("The initialized trial record is missing.");

                var now = EffectiveUtcNow();
                var record = stored ?? new(FormatVersion, now, now, false);
                if (!clockRollbackLogged && record.LastObservedUtc - clock.GetUtcNow() > TimeSpan.FromMinutes(1))
                {
                    log?.Write("clock-moved-back");
                    clockRollbackLogged = true;
                }
                if (record.LastObservedUtc > now) now = record.LastObservedUtc;
                var next = record with { LastObservedUtc = now, OnboardingSeen = record.OnboardingSeen || completeOnboarding };
                if (stored != next) WriteState(path, next);
                state = next;
                anchorUtc = now;
                anchorTimestamp = clock.GetTimestamp();
                if (lease.Length == 0)
                {
                    // Mark the trial only after its first protected record exists.
                    lease.WriteByte(1);
                    lease.Flush(flushToDisk: true);
                }
                stateInvalid = false;
                if (lastFailure is not null) log?.Write("state-access-restored");
                lastFailure = null;
                if (stored is null) log?.Write("trial-started");
                if (!expiryLogged && now >= next.StartedUtc.AddDays(DurationDays))
                {
                    log?.Write("trial-ended");
                    expiryLogged = true;
                }
                return true;
            }
            catch (Exception error) when (error is InvalidDataException or JsonException)
            {
                stateInvalid = true;
                LogFailure("state-unverifiable", error);
                return false;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or Win32Exception)
            {
                LogFailure("state-access-failed", error);
                return false;
            }
        }
    }

    /// <param name="eventName">Stable category to log once until the next successful access.</param>
    /// <param name="error">Exception recorded as type and code only.</param>
    private void LogFailure(string eventName, Exception error)
    {
        if (lastFailure == eventName) return;
        lastFailure = eventName;
        log?.Write(eventName, error.InnerException ?? error);
    }

    private DateTimeOffset EffectiveUtcNow()
    {
        var elapsed = clock.GetElapsedTime(anchorTimestamp);
        var continuous = elapsed >= DateTimeOffset.MaxValue - anchorUtc ? DateTimeOffset.MaxValue : anchorUtc + elapsed;
        var wall = clock.GetUtcNow();
        return wall >= continuous ? wall : continuous;
    }

    /// <param name="lockPath">The file shared by processes using the same user and product.</param>
    /// <exception cref="IOException">The lock cannot be acquired within the retry window.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the lock file is denied.</exception>
    private static FileStream OpenLock(string lockPath)
    {
        // The OS releases the handle if a process exits during the update.
        for (int attempt = 0; ; attempt++)
        {
            try { return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException error) when ((error.HResult & 0xFFFF) == 32 && attempt < 10)
            {
                Thread.Sleep(25);
            }
        }
    }

    /// <param name="statePath">The existing product record to read.</param>
    /// <exception cref="IOException">The record is unreadable or uses an unsupported format.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the record is denied.</exception>
    /// <exception cref="JsonException">The record contains invalid JSON.</exception>
    private State? ReadState(string statePath)
    {
        FileStream stream;
        try { stream = File.OpenRead(statePath); }
        catch (FileNotFoundException) { return null; }
        using (stream)
        {
            if (stream.Length is <= 0 or > MaxRecordBytes)
                throw new InvalidDataException("The trial file length is invalid.");
            var envelope = JsonSerializer.Deserialize<Envelope>(stream);
            if (envelope is not { Version: FormatVersion, ProtectedState.Length: > 0 })
                throw new InvalidDataException("The protected trial file format is invalid.");
            State? record;
            try
            {
                var decoded = WindowsTrialProtection.Transform(envelope.ProtectedState, protectionContext, protect: false);
                record = JsonSerializer.Deserialize<State>(decoded);
            }
            catch (Win32Exception error)
            {
                throw new InvalidDataException("The trial record could not be verified by Windows.", error);
            }
            if (record is not { Version: FormatVersion } || record.StartedUtc < DateTimeOffset.UnixEpoch ||
                record.StartedUtc > DateTimeOffset.MaxValue.AddDays(-DurationDays) ||
                record.LastObservedUtc < record.StartedUtc)
                throw new InvalidDataException("The local trial record is invalid.");
            return record;
        }
    }

    /// <param name="statePath">The product record to replace.</param>
    /// <param name="record">The complete record to persist.</param>
    /// <exception cref="IOException">The new record cannot be written or installed.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the trial directory is denied.</exception>
    private void WriteState(string statePath, State record)
    {
        var encoded = WindowsTrialProtection.Transform(JsonSerializer.SerializeToUtf8Bytes(record),
            protectionContext, protect: true);
        // Write next to the destination so a process exiting mid-write leaves the current record intact.
        var temporary = statePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new Envelope(FormatVersion, encoded));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, statePath, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    private sealed record State(int Version, DateTimeOffset StartedUtc, DateTimeOffset LastObservedUtc, bool OnboardingSeen);
    private sealed record Envelope(int Version, byte[] ProtectedState);
}
