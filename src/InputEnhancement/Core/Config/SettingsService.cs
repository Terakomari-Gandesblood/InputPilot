using System.IO;
using System.Text.Json;

// 配置中心
namespace InputEnhancement.Core.Config;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,  // 美化输出
        PropertyNameCaseInsensitive = true  // 反序列化时忽略大小写
    };

    public string SettingsPath { get; }  // 配置文件路径，默认 AppData\Roaming\InputEnhancement\settings.json

    public AppSettings Current { get; private set; }  // 当前在内存中的配置快照

    public event EventHandler<AppSettings>? SettingsChanged;  // 当配置被更新时，通知所有订阅者

    public SettingsService(string? settingsPath = null)
    {
        SettingsPath = settingsPath ?? GetDefaultSettingsPath();
        Current = LoadOrCreateDefault(SettingsPath);
    }

    public void Save() => Save(SettingsPath, Current);

    public void Update(AppSettings newSettings, bool save = true)
    {
        Current = newSettings ?? throw new ArgumentNullException(nameof(newSettings));  // 更新内存中的配置快照
        if (save) Save();  // 将新的配置写入磁盘
        SettingsChanged?.Invoke(this, Current);  // 触发事件，通知所有订阅者配置已更新
    }

    // 重新加载配置
    public void Reload(bool saveIfRecovered = false)
    {
        var loaded = LoadOrCreateDefault(SettingsPath);

        Current = loaded;
        if (saveIfRecovered)
        {
            Save();
        }

        SettingsChanged?.Invoke(this, Current);
    }

    private static AppSettings LoadOrCreateDefault(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var s = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions);
                if (s != null) return s;
            }
        }
        catch
        {
            //  fall back to default
        }

        var def = new AppSettings();
        var dir = Path.GetDirectoryName(path);
        Directory.CreateDirectory(string.IsNullOrWhiteSpace(dir) ? "." : dir);
        File.WriteAllText(path, JsonSerializer.Serialize(def, _jsonOptions));
        return def;
    }

    private static void Save(string path, AppSettings settings)
    {
        var dir = Path.GetDirectoryName(path);
        Directory.CreateDirectory(string.IsNullOrWhiteSpace(dir) ? "." : dir);

        File.WriteAllText(path, JsonSerializer.Serialize(settings, _jsonOptions));
    }

    

    private static string GetDefaultSettingsPath()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"InputEnhancement");
        return Path.Combine(dir, "settings.json");
    }
}