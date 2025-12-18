using System.IO;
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
                return settings ?? new AppSettings();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load settings: {ex.Message}");
        }

        return new AppSettings();
    }

    /// <summary>
    /// Saves settings to disk.
    /// </summary>
    public void Save(AppSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(settings, _jsonOptions);
            File.WriteAllText(_settingsFilePath, json);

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
