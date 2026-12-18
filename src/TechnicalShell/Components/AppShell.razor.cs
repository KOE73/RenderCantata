using Microsoft.AspNetCore.Components.Routing;
using RibbonKit.Commands;
using RibbonKit.Model;

namespace TechnicalShell.Components;

public partial class AppShell
{
    private RibbonView view = null!;
    private string? activeTab;
    private string? lastPage;
    private string CollapseLabel => L[collapsed ? "Развернуть ленту" : "Свернуть ленту"];

    private void LocationChanged(object? sender, LocationChangedEventArgs args)
    {
        lastPage = null;
        Refresh();
    }

    private async Task SelectTab(string id)
    {
        activeTab = id;
        if (collapsed) await ToggleMenu();
    }

    private async Task Run(CommandInvocation command)
    {
        var key = command.ActionKey.Split('.');
        switch (key[0])
        {
            case "theme": await SetTheme(key[1]); break;
            case "density": await SetDensity(key[1]); break;
            case "panels": await SetPanelScheme(key[1]); break;
            case "tips": await ToggleTooltips(); break;
        }
        Rebuild();
    }

    private void Rebuild()
    {
        if (Options.Navigation.Count == 0) return;
        var path = Navigation.ToBaseRelativePath(Navigation.Uri).Split('?', '#')[0].Trim('/').ToLowerInvariant();
        var page = path;
        var actions = new List<ActionDescription>();
        RibbonPlacement Place(ActionDescription action, RibbonSize size = RibbonSize.Large)
        {
            actions.Add(action);
            return new(action.ActionKey, action.ActionKey, Size: size);
        }
        RibbonPlacement Link(NavItem item)
        {
            var key = item.Href.Length == 0 ? "examples" : item.Href.Replace('/', '.');
            var hint = item.Label;
            return Place(new(key, L[item.Label], item.Icon, L[hint],
                Checked: page == item.Href, Navigation: new("/" + item.Href)));
        }
        RibbonPlacement Choice(string key, string name, string icon, bool selected) =>
            Place(new(key, L[name], icon, key.Split('.')[0] switch
            {
                "theme" => $"Применить палитру «{L[name]}» к страницам, таблицам и диалогам.",
                "density" => $"Плотность «{L[name]}» меняет высоту строк и отступы, чтобы на экране помещалось больше данных или было удобнее читать.",
                _ => $"Границы «{L[name]}» меняют форму и разделение соседних панелей на страницах и в таблицах."
            }, RibbonControlKind.Toggle, Checked: selected), RibbonSize.Small);

        var tabs = Options.Navigation.Where(t => t.Children != null).Select(t =>
            new RibbonTab(t.Href, L[t.Label], t.Children!.Select(g =>
                new RibbonGroup(g.Href, L[g.Label], g.Children!.Select(Link).ToArray())).ToArray())).ToList();
        tabs.Add(new("view", L["Оформление"],
        [
            new("colors", L["Тема"], themes.Select(t =>
                Choice("theme." + t.Id, t.Name, t.Icon, theme == t.Id)).ToArray()),
            new("density", L["Плотность"], densities.Select(d =>
                Choice("density." + d.Id, d.Name, d.Icon, density == d.Id)).ToArray()),
            new("panels", L["Границы панелей"], panelSchemes.Select(p =>
                Choice("panels." + p.Id, p.Name, "sample-" + p.Id, panelScheme == p.Id)).ToArray()),
            new("hints", L["Подсказки"], [Place(new("tips", L["Подсказки"], tooltips ? "eye" : "eye-off",
                L["Включите, чтобы при наведении видеть назначение команд и примеры работы с полями."], RibbonControlKind.Toggle, Checked: tooltips))])
        ]));
        view = RibbonView.Create(new()
        {
            Leading = Options.Navigation.Where(t => t.Children == null).Select(Link).ToArray(),
            Tabs = tabs.ToArray()
        }, actions);
        if (page != lastPage || !tabs.Any(t => t.Id == activeTab))
        {
            activeTab = tabs.FirstOrDefault(t => t.Groups.SelectMany(g => g.Items)
                .Any(i => view.Actions[i.ActionKey].Checked && view.Actions[i.ActionKey].Navigation != null))?.Id ?? tabs[0].Id;
            lastPage = page;
        }
    }
}
