using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;
using GPUAssign.Models;

namespace GPUAssign.Services;

/// <summary>
/// Manages persistence of user settings and data in a 100% portable manner.
/// All files (apps.json, sync_log.json, backups/) are stored in the same folder
/// as the executing GPUAssign.exe, completely independent of AppData.
/// </summary>
public static class ConfigService
{
    private static readonly object Gate = new();
    private static AppConfig? _current;
    private static string? _loadedFingerprint;
    /// <summary>
    /// Base directory of the running executable.
    /// Everything is stored here for complete portability.
    /// </summary>
    public static string ConfigDir => AppContext.BaseDirectory;

    public static string ConfigFilePath => Path.Combine(ConfigDir, "apps.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters    = { new JsonStringEnumConverter() }
    };

    // ── User config (stored beside GPUAssign.exe) ──

    public static AppConfig Load()
    {
        lock (Gate)
        {
            if (_current != null) return _current;
            using var lease = AcquireFileLease();
            if (File.Exists(ConfigFilePath))
            {
                var json = File.ReadAllText(ConfigFilePath);
                var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions)
                    ?? throw new InvalidDataException("apps.json must contain a configuration object.");
                if (config.Apps == null || config.Apps.Any(app => app == null))
                    throw new InvalidDataException("apps.json contains an invalid app list.");
                foreach (var app in config.Apps) app.ManagedPaths ??= new();
                _loadedFingerprint = FileFingerprint();
                return _current = config;
            }
            _loadedFingerprint = null;
            return _current = new AppConfig();
        }
    }

    public static void Save(AppConfig config)
    {
        lock (Gate)
        {
            if (_current == null) Load();
            using var lease = AcquireFileLease();
            if (FileFingerprint() != _loadedFingerprint)
                throw new IOException(L.Get("config.changedExternally"));
            string temp = ConfigFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(config, JsonOptions);
                File.WriteAllBytes(temp, bytes);
                File.Move(temp, ConfigFilePath, overwrite: true);
                _loadedFingerprint = Convert.ToHexString(SHA256.HashData(bytes));
                _current = config;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    private static string? FileFingerprint() => File.Exists(ConfigFilePath)
        ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ConfigFilePath))) : null;

    private static IDisposable AcquireFileLease()
    {
        // GUI and scheduled /silent processes share a portable configuration.
        string identity = Environment.UserDomainName + "\\" + Environment.UserName + "|" + Path.GetFullPath(ConfigFilePath).ToUpperInvariant();
        var mutex = new Mutex(false, @"Local\GPUAssign.Config." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))));
        try
        {
            try
            {
                if (!mutex.WaitOne(TimeSpan.FromSeconds(5)))
                    throw new IOException("GPU Assign configuration is busy. Please try again.");
            }
            catch (AbandonedMutexException) { /* Ownership was transferred to this thread. */ }
            return new FileLease(mutex);
        }
        catch { mutex.Dispose(); throw; }
    }

    private sealed class FileLease(Mutex mutex) : IDisposable
    {
        public void Dispose()
        {
            try { mutex.ReleaseMutex(); }
            finally { mutex.Dispose(); }
        }
    }
}
