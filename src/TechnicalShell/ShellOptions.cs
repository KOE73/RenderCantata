namespace TechnicalShell;

public sealed record NavItem(string Label, string Href, string Icon,
    IReadOnlyList<NavItem>? Children = null, bool Exact = false, bool Settings = false);

public sealed class ShellOptions
{
    public string AppName { get; init; } = "Application";
    public string Version { get; init; } = "v1";
    public string? BrandIconUrl { get; init; }
    public string Environment { get; init; } = "";
    public string StoragePrefix { get; init; } = "application.ui";
    public string DefaultTheme { get; init; } = "cream";
    public string DefaultDensity { get; init; } = "nano";
    public string DefaultLanguage { get; init; } = "ru";
    public bool DefaultTooltips { get; init; } = true;
    public IReadOnlyList<NavItem> Navigation { get; set; } = [];
    public event Action? Changed;
    public void NotifyChanged() => Changed?.Invoke();
}
