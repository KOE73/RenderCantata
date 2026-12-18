using Microsoft.AspNetCore.Components;
using RibbonKit.Commands;
using RibbonKit.Editing;
using RibbonKit.Model;

namespace RibbonKit.Rendering;

public enum RibbonOrientation { Top, Left, Right }

public sealed record RibbonDropRequest(RibbonDropItem Item, string ParentId, string? BeforeId);

public sealed record RibbonRenderContext(
    RibbonView View,
    string? ActiveTabId,
    bool Editing,
    bool Collapsed,
    RibbonOrientation Orientation,
    Func<string, bool, Task> SelectTab,
    Func<CommandInvocation, Task> Invoke,
    EventCallback<RibbonEditOperation> Edit,
    EventCallback<RibbonDropRequest> Drop);

public sealed record RibbonText
{
    public string Ribbon { get; init; } = "Лента команд";
    public string Tabs { get; init; } = "Разделы ленты";
    public string AddTab { get; init; } = "Добавить вкладку";
    public string AddGroup { get; init; } = "Добавить группу";
    public string NewTab { get; init; } = "Новая вкладка";
    public string NewGroup { get; init; } = "Новая группа";
    public string EditPlacement { get; init; } = "Настройка элемента ленты";
    public string Label { get; init; } = "Подпись";
    public string Size { get; init; } = "Размер";
    public string Small { get; init; } = "Малый";
    public string Medium { get; init; } = "Средний";
    public string Large { get; init; } = "Крупный";
    public string Pin { get; init; } = "Закрепить позицию";
    public string Unpin { get; init; } = "Освободить позицию";
    public string Earlier { get; init; } = "Раньше";
    public string Later { get; init; } = "Позже";
    public string Destination { get; init; } = "Группа назначения";
    public string Move { get; init; } = "Переместить";
    public string Copy { get; init; } = "Копировать";
    public string Remove { get; init; } = "Удалить";
    public string Close { get; init; } = "Закрыть";
    public string OperationDetails { get; init; } = "Подробности операции";
}
