using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Velopack;
using Velopack.Sources;

namespace TctFinance.Services;

public sealed class UpdateConfig
{
    public string GithubRepoUrl { get; set; } = "https://github.com/develop232-bot/tct-finance";
    public bool AutoCheckOnStartup { get; set; } = true;
    public bool IncludePrerelease { get; set; } = false;
    public string? GithubToken { get; set; } = null;
}

public sealed class UpdateService
{
    private static UpdateService? _instance;
    public static UpdateService Instance => _instance ??= new UpdateService();

    private readonly string _configPath;
    private UpdateManager? _currentMgr;

    public UpdateConfig Config { get; private set; }
    public bool IsChecking { get; private set; }
    public bool IsDownloading { get; private set; }
    public int DownloadPercent { get; private set; }

    public event Action<string>? StatusChanged;

    private UpdateService()
    {
        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TctFinance");
        Directory.CreateDirectory(appData);
        _configPath = Path.Combine(appData, "update_config.json");
        Config = LoadConfig();
    }

    private UpdateConfig LoadConfig()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var json = File.ReadAllText(_configPath);
                return JsonSerializer.Deserialize<UpdateConfig>(json) ?? new UpdateConfig();
            }
        }
        catch { }

        var def = new UpdateConfig();
        SaveConfig(def);
        return def;
    }

    public void SaveConfig(UpdateConfig config)
    {
        Config = config;
        try
        {
            File.WriteAllText(_configPath, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public static string CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    public async Task CheckAndApplyUpdatesAsync(bool isManualCheck = false)
    {
        if (IsChecking || IsDownloading)
        {
            if (isManualCheck)
                MessageBox.Show("Already checking or downloading an update. Please wait...", "TCT Finance Update", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        IsChecking = true;
        try
        {
            StatusChanged?.Invoke("Checking GitHub for updates...");
            var source = new GithubSource(Config.GithubRepoUrl, Config.GithubToken, Config.IncludePrerelease);
            _currentMgr = new UpdateManager(source);

            if (!_currentMgr.IsInstalled)
            {
                StatusChanged?.Invoke($"v{CurrentVersion} (Standalone)");
                if (isManualCheck)
                {
                    MessageBox.Show(
                        $"TCT Finance v{CurrentVersion} is running in standalone mode.\nGitHub Repo: {Config.GithubRepoUrl}\n\nPackage with Velopack (`vpk pack`) for one-click auto-updates.",
                        "GitHub Remote Update", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return;
            }

            var updateInfo = await _currentMgr.CheckForUpdatesAsync();
            if (updateInfo == null)
            {
                StatusChanged?.Invoke($"Up to date (v{CurrentVersion})");
                if (isManualCheck)
                {
                    MessageBox.Show($"TCT Finance is up to date (v{CurrentVersion}).", "GitHub Remote Update", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return;
            }

            var newVer = updateInfo.TargetFullRelease?.Version.ToString() ?? "latest";
            StatusChanged?.Invoke($"Downloading v{newVer}...");
            IsDownloading = true;

            await _currentMgr.DownloadUpdatesAsync(updateInfo, progress =>
            {
                DownloadPercent = progress;
                StatusChanged?.Invoke($"Downloading v{newVer} ({progress}%)...");
            });

            if (isManualCheck || MessageBox.Show(
                $"TCT Finance v{newVer} is downloaded and ready.\nRestart now to apply the update?",
                "Update Ready", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                _currentMgr.ApplyUpdatesAndRestart(updateInfo);
            }
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke($"v{CurrentVersion}");
            if (isManualCheck)
            {
                MessageBox.Show($"Update check failed:\n{ex.Message}", "GitHub Remote Update", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
            IsChecking = false;
            IsDownloading = false;
        }
    }
}
