using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace TctFinance.Services;

public static class ThemeService
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TctFinance",
        "theme.json");

    public static bool IsDark { get; private set; }

    public static event Action? ThemeChanged;

    public static void LoadSavedTheme()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var doc = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (doc != null && doc.TryGetValue("theme", out var t))
                {
                    ApplyTheme(string.Equals(t, "dark", StringComparison.OrdinalIgnoreCase), save: false);
                    return;
                }
            }
        }
        catch { }

        ApplyTheme(false, save: false);
    }

    public static void ToggleTheme() => ApplyTheme(!IsDark, save: true);

    public static void ApplyTheme(bool dark, bool save = true)
    {
        IsDark = dark;
        var res = Application.Current.Resources;

        if (dark)
        {
            SetBrush(res, "BgBrush", "#0a1730");
            SetBrush(res, "PanelBrush", "#0f2347");
            SetBrush(res, "InkBrush", "#e6efff");
            SetBrush(res, "MutedBrush", "#9db3d6");
            SetBrush(res, "LineBrush", "#1f3a6b");
            SetBrush(res, "IncBrush", "#93c5fd");
            SetBrush(res, "ExpBrush", "#38bdf8");
            SetBrush(res, "AccentBrush", "#60a5fa");
            SetBrush(res, "SoftBrush", "#14305c");
            SetBrush(res, "InputBgBrush", "#090e1a");
            SetBrush(res, "TableHeaderBrush", "#14305c");
            SetBrush(res, "SubtleCardBrush", "#0d1527");
        }
        else
        {
            SetBrush(res, "BgBrush", "#eaf3fd");
            SetBrush(res, "PanelBrush", "#ffffff");
            SetBrush(res, "InkBrush", "#0b1f44");
            SetBrush(res, "MutedBrush", "#52638a");
            SetBrush(res, "LineBrush", "#cfe0f5");
            SetBrush(res, "IncBrush", "#1e3a8a");
            SetBrush(res, "ExpBrush", "#0284c7");
            SetBrush(res, "AccentBrush", "#1d4ed8");
            SetBrush(res, "SoftBrush", "#e3effc");
            SetBrush(res, "InputBgBrush", "#ffffff");
            SetBrush(res, "TableHeaderBrush", "#e3effc");
            SetBrush(res, "SubtleCardBrush", "#f8fafc");
        }

        if (save)
        {
            try
            {
                var dir = Path.GetDirectoryName(SettingsPath)!;
                Directory.CreateDirectory(dir);
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new { theme = dark ? "dark" : "light" }));
            }
            catch { }
        }

        ThemeChanged?.Invoke();
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        res[key] = new SolidColorBrush(color);
    }
}
