using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;

namespace InputEnhancement.UI.Localization;

public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private readonly Dictionary<string, ResourceDictionary> _cache = new(StringComparer.OrdinalIgnoreCase);

    private string _currentLanguage = "zh-CN";
    private ResourceDictionary _currentDictionary = new();

    private Loc()
    {
        SetLanguage(_currentLanguage);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentLanguage => _currentLanguage;

    /// <summary>
    /// XAML 绑定用：Text="{Binding Source={x:Static loc:Loc.Instance}, Path=[Settings_Title]}"
    /// </summary>
    public string this[string key] => GetString(key);

    public void SetLanguage(string? language)
    {
        var lang = NormalizeLanguage(language);

        if (string.Equals(_currentLanguage, lang, StringComparison.OrdinalIgnoreCase) &&
            _currentDictionary.Count > 0)
        {
            return;
        }

        _currentLanguage = lang;
        _currentDictionary = LoadDictionary(lang);

        Raise(nameof(CurrentLanguage));
        Raise("Item[]");
    }

    public string T(string key)
    {
        return GetString(key);
    }

    private string GetString(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return string.Empty;

        if (_currentDictionary.Contains(key))
            return _currentDictionary[key]?.ToString() ?? key;

        return key;
    }

    private ResourceDictionary LoadDictionary(string language)
    {
        if (_cache.TryGetValue(language, out var cached))
            return cached;

        var assemblyName = Assembly.GetExecutingAssembly().GetName().Name;

        var uri = language switch
        {
            "en-US" => new Uri(
                $"/{assemblyName};component/Resources/Strings.en-US.xaml",
                UriKind.Relative),
            _ => new Uri(
                $"/{assemblyName};component/Resources/Strings.zh-CN.xaml",
                UriKind.Relative)
        };

        var dict = new ResourceDictionary
        {
            Source = uri
        };

        _cache[language] = dict;
        return dict;
    }

    private static string NormalizeLanguage(string? language)
    {
        var value = (language ?? string.Empty).Trim();

        return value.Equals("en-US", StringComparison.OrdinalIgnoreCase)
            ? "en-US"
            : "zh-CN";
    }

    private void Raise([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}