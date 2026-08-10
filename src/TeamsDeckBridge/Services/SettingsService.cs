using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;
using TeamsDeckBridge.Models;

namespace TeamsDeckBridge.Services;

/// <summary>
/// Service for loading and saving application settings.
/// </summary>
public class SettingsService
{
    private const string AppName = "TeamsDeckBridge";
    private const string SettingsFileName = "settings.json";
    private const string RegistryRunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    private readonly string _settingsFilePath;
    private readonly JsonSerializerOptions _jsonOptions;

    public SettingsService()
    {
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var settingsFolder = Path.Combine(appDataPath, "TeamsDeck");
        _settingsFilePath = Path.Combine(settingsFolder, SettingsFileName);

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    /// <summary>
    /// Loads settings from disk, or returns defaults if not found.
    /// </summary>
    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                var json = File.ReadAllText(_settingsFilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions);
                if (settings != null)
                {
                    PersistTokenIfGenerated(settings);
                    return settings;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load settings: {ex.Message}");
        }

        var defaults = new AppSettings();
        PersistTokenIfGenerated(defaults);
        return defaults;
    }

    /// <summary>
    /// Fills in a random auth token if one has not been generated yet.
    /// Returns true if a new token was generated.
    /// </summary>
    public static bool EnsureAuthToken(AppSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.AuthToken))
            return false;

        settings.AuthToken = GenerateAuthToken();
        return true;
    }

    /// <summary>
    /// Generates a token on first run and writes it straight back to disk, so the
    /// token stays stable across restarts - clients are configured with it.
    /// Only writes when a token was actually minted, so the repeated
    /// SaveToggleStates load/save cycle never churns it.
    /// </summary>
    private void PersistTokenIfGenerated(AppSettings settings)
    {
        if (!EnsureAuthToken(settings))
            return;

        try
        {
            // Write the file only - deliberately not Save(), which would also apply
            // the auto-start registry key before the user has chosen it.
            WriteToDisk(settings);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to persist generated token: {ex.Message}");
        }
    }

    /// <summary>
    /// Generates a new random auth token.
    /// </summary>
    public static string GenerateAuthToken()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    }

    /// <summary>
    /// Saves settings to disk.
    /// </summary>
    public void Save(AppSettings settings)
    {
        try
        {
            WriteToDisk(settings);

            // Update auto-start registry
            SetAutoStart(settings.AutoStartWithWindows);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save settings: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// Serializes settings to the settings file, creating the folder if needed.
    /// </summary>
    private void WriteToDisk(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(_settingsFilePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(settings, _jsonOptions);
        File.WriteAllText(_settingsFilePath, json);
    }

    /// <summary>
    /// Saves only the toggle states to avoid writing all settings on every state change.
    /// </summary>
    public void SaveToggleStates(bool muted, bool cameraOff, bool handRaised)
    {
        try
        {
            var settings = Load();
            settings.LastKnownMuted = muted;
            settings.LastKnownCameraOff = cameraOff;
            settings.LastKnownHandRaised = handRaised;
            settings.ToggleStatesLastSaved = DateTime.UtcNow;
            Save(settings);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save toggle states: {ex.Message}");
        }
    }

    /// <summary>
    /// Sets or removes the auto-start registry entry.
    /// </summary>
    public void SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, true);
            if (key == null)
                return;

            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    key.SetValue(AppName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(AppName, false);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to set auto-start: {ex.Message}");
        }
    }

    /// <summary>
    /// Checks if auto-start is currently enabled.
    /// </summary>
    public bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, false);
            return key?.GetValue(AppName) != null;
        }
        catch
        {
            return false;
        }
    }
}
