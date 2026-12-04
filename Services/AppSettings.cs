using System.Text.Json;

namespace DesktopClone.Services;

/// <summary>持久化到 %APPDATA%\DesktopClone\settings.json 的用户设置。</summary>
internal sealed class AppSettings
{
    public bool SmartSizing { get; set; } = true;
    public bool Topmost { get; set; }
    public bool BottomMost { get; set; }
    public bool GlobalHotkeysEnabled { get; set; } = true;
    public bool HotkeyUseShift { get; set; }
    public bool AudioMuted { get; set; }
    public bool ShortcutsToRemote { get; set; } = true;
    public bool WatchMode { get; set; }
    public int WindowX { get; set; } = -1;
    public int WindowY { get; set; } = -1;

    // 窗口外框尺寸(含标题栏、工具栏、状态栏);无保存位置时按显示区 1280×720 动态计算。
    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 752;
    public bool WindowMaximized { get; set; }

    /// <summary>分身桌面分辨率;两者为 0 时使用本机主显示器的原始分辨率。</summary>
    public int DesktopWidth { get; set; }
    public int DesktopHeight { get; set; }
    public List<string> RecentPrograms { get; set; } = [];

    /// <summary>「程序管理」面板的历史记录:由本工具在分身中启动过的程序(最多 <see cref="MaxProgramHistory"/> 条)。</summary>
    public List<ProgramRecord> ProgramHistory { get; set; } = [];

    public const int MaxProgramHistory = 20;

    private static string SettingsPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DesktopClone",
            "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath)) ?? new AppSettings();
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException
                                              or UnauthorizedAccessException)
        {
            // 配置损坏时回退默认值。
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(
                SettingsPath,
                JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception exception) when (exception is JsonException or IOException
                                              or UnauthorizedAccessException)
        {
            // 保存失败不影响运行。
        }
    }

    /// <summary>加入历史但不改最后启动时间(用于「添加程序…」);已存在则直接返回。</summary>
    public ProgramRecord EnsureProgram(string fullPath)
    {
        var record = ProgramHistory.FirstOrDefault(item => SamePath(item.Path, fullPath));
        if (record is null)
        {
            record = new ProgramRecord { Path = fullPath };
            ProgramHistory.Add(record);
        }

        return record;
    }

    /// <summary>记录一次启动:写入历史、刷新最后启动时间,并淘汰超出上限的旧记录。</summary>
    public void TouchProgram(string fullPath)
    {
        var record = EnsureProgram(fullPath);
        record.LastLaunchedAt = DateTime.Now;
        if (ProgramHistory.Count <= MaxProgramHistory)
        {
            return;
        }

        var keep = ProgramHistory
            .OrderByDescending(item => item.LastLaunchedAt ?? DateTime.MinValue)
            .Take(MaxProgramHistory)
            .ToList();
        ProgramHistory.Clear();
        ProgramHistory.AddRange(keep);
    }

    public void RemoveProgram(string fullPath) =>
        ProgramHistory.RemoveAll(item => SamePath(item.Path, fullPath));

    private static bool SamePath(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
