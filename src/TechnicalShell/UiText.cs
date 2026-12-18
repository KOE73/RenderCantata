using System.Globalization;
using System.Resources;

namespace TechnicalShell;

public sealed class UiText
{
    private static readonly ResourceManager Resources = new("TechnicalShell.Resources.UiText", typeof(UiText).Assembly);
    private readonly Dictionary<string, (string Ru, string En)> additional = new();
    public string Language { get; private set; } = "ru";
    public string this[string key] => additional.TryGetValue(key, out var entry)
        ? Language == "en" ? entry.En : entry.Ru
        : Resources.GetString(key, CultureInfo.GetCultureInfo(Language)) ?? key;
    public event Action? Changed;
    public void AddTranslations(string key, string ru, string en) => additional[key] = (ru, en);
    public void SetLanguage(string language)
    {
        if (language is not ("en" or "ru") || Language == language) return;
        Language = language;
        Changed?.Invoke();
    }
}
