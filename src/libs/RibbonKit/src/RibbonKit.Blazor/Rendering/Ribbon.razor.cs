using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using RibbonKit.Commands;
using RibbonKit.Editing;
using RibbonKit.Model;

namespace RibbonKit.Rendering;

public partial class Ribbon : IAsyncDisposable
{
    [Parameter, EditorRequired] public RibbonView View { get; set; } = default!;
    [Parameter] public RibbonEditPolicy Policy { get; set; } = new();
    [Parameter] public string? ActiveTabId { get; set; }
    [Parameter] public bool Editing { get; set; }
    [Parameter] public bool Collapsed { get; set; }
    [Parameter] public bool Panelled { get; set; }
    [Parameter] public RibbonOrientation Orientation { get; set; }
    [Parameter] public RibbonText Text { get; set; } = new();
    [Parameter] public string? Error { get; set; }
    [Parameter] public string? ExternalDragScope { get; set; }
    [Parameter] public IReadOnlySet<string>? ContextualIds { get; set; }
    [Parameter] public EventCallback<string> ActiveTabChanged { get; set; }
    [Parameter] public EventCallback<CommandInvocation> CommandInvoked { get; set; }
    [Parameter] public EventCallback<RibbonEditOperation> Edited { get; set; }
    [Parameter] public EventCallback<RibbonDropRequest> Dropped { get; set; }
    [Parameter] public Func<string, string?>? IconUrl { get; set; }
    [Parameter] public RenderFragment<ActionDescription>? IconTemplate { get; set; }
    [Parameter] public Func<ActionDescription, RenderFragment?>? ContentTemplate { get; set; }
    [Parameter] public RenderFragment<RibbonRenderContext>? Renderer { get; set; }
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private readonly string instanceId = $"rk-{Guid.NewGuid():N}";
    private ElementReference root;
    private ElementReference menu;
    private IJSObjectReference? module;
    private DotNetObjectReference<Ribbon>? receiver;
    private string? selectedId;
    private string? menuId;
    private string? returnFocusId;
    private bool showMenu;
    private bool disposed;

    private RibbonTab? ActiveTab => View.Tabs.FirstOrDefault(tab => tab.Id == (ActiveTabId ?? selectedId)) ?? View.Tabs.FirstOrDefault();
    private bool ShowPanel => (!Collapsed || Editing) && ActiveTab is { } tab && (Editing || tab.Groups.Length > 0);
    private string PanelDomId => $"{instanceId}-panel";
    private string RootClass => $"rk-ribbon rk-{Orientation.ToString().ToLowerInvariant()}{(Collapsed && !Editing ? " rk-collapsed" : "")}{(Panelled ? " rk-panelled" : "")}";
    private string TabDomId(string id) => $"{instanceId}-tab-{id}";
    private static string Bool(bool value) => value ? "true" : "false";
    private static string NewId() => $"user-{Guid.NewGuid():N}";

    protected override void OnParametersSet()
    {
        if (!Editing || menuId is { } id && (!CanOpenMenu(id) || Position(id) is null))
            CloseMenu();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                var imported = await Js.InvokeAsync<IJSObjectReference>("import", "./_content/RibbonKit.Blazor/ribbon.mjs");
                if (disposed)
                {
                    await imported.DisposeAsync();
                    return;
                }
                module = imported;
                receiver = DotNetObjectReference.Create(this);
                await module.InvokeVoidAsync("attach", root, receiver);
            }

            if (showMenu && module is not null && menuId is { } id)
            {
                showMenu = false;
                await module.InvokeVoidAsync("openMenu", root, menu, id);
            }
            else if (returnFocusId is { } focus && module is not null)
            {
                returnFocusId = null;
                await module.InvokeVoidAsync("focusNode", root, focus);
            }
        }
        catch (JSDisconnectedException) { }
        catch (OperationCanceledException) { }
    }

    private async Task SelectTab(string id, bool activate = true)
    {
        var tab = View.Tabs.FirstOrDefault(t => t.Id == id);
        if (tab is null)
            return;
        if (ActiveTab?.Id != id)
            CloseMenu();
        selectedId = id;
        if (ActiveTabId != id || Collapsed)
            await ActiveTabChanged.InvokeAsync(id);
        if (activate && !Editing && tab.ActivationKey is { } key)
            await Invoke(new CommandInvocation(key, tab.Id));
    }

    private Task Invoke(CommandInvocation invocation)
    {
        if (!View.Actions.TryGetValue(invocation.ActionKey, out var action) || !action.Visible || !action.Enabled || action.Busy || Editing && !action.AllowInEdit)
            return Task.CompletedTask;
        return CommandInvoked.InvokeAsync(invocation);
    }

    private bool CanEdit(string id, RibbonEditRules operation) => Editing && Edited.HasDelegate &&
        !View.TransientIds.Contains(id) && ContextualIds?.Contains(id) != true && (Policy.RulesFor(id) & operation) == operation &&
        (!(operation is RibbonEditRules.Move or RibbonEditRules.Remove or RibbonEditRules.AddChildren) || !IsPinned(id)) && !HasPinnedAncestor(id);

    private bool CanOpenMenu(string id) => CanEdit(id, RibbonEditRules.Rename) || CanEdit(id, RibbonEditRules.Move) ||
        CanEdit(id, RibbonEditRules.ChangePresentation) || CanEdit(id, RibbonEditRules.Remove) || CanEdit(id, RibbonEditRules.Copy);

    private RibbonPlacement? FindPlacement(string id) => View.Leading.Concat(View.Trailing)
        .Concat(View.Tabs.SelectMany(tab => tab.Groups).SelectMany(group => group.Items)).FirstOrDefault(item => item.Id == id);

    private bool IsPinned(string id) => FindPlacement(id)?.UserPinned == true ||
        View.Tabs.Any(tab => tab.Id == id && tab.UserPinned || tab.Groups.Any(group => group.Id == id && group.UserPinned));

    private bool HasPinnedAncestor(string id) => View.Tabs.Any(tab => tab.Groups.Any(group =>
        (tab.UserPinned && group.Id == id) || ((tab.UserPinned || group.UserPinned) && group.Items.Any(item => item.Id == id))));

    private (string Parent, string[] Siblings)? Position(string id)
    {
        if (View.Leading.Any(item => item.Id == id)) return (RibbonDocument.LeadingId, View.Leading.Select(item => item.Id).ToArray());
        if (View.Trailing.Any(item => item.Id == id)) return (RibbonDocument.TrailingId, View.Trailing.Select(item => item.Id).ToArray());
        if (View.Tabs.Any(tab => tab.Id == id)) return (RibbonDocument.RootId, View.Tabs.Select(tab => tab.Id).ToArray());
        foreach (var tab in View.Tabs)
        {
            if (tab.Groups.Any(group => group.Id == id)) return (tab.Id, tab.Groups.Select(group => group.Id).ToArray());
            foreach (var group in tab.Groups)
                if (group.Items.Any(item => item.Id == id)) return (group.Id, group.Items.Select(item => item.Id).ToArray());
        }
        return null;
    }

    private bool CanShift(string id, int delta)
    {
        if (!CanEdit(id, RibbonEditRules.Move) || Position(id) is not { } position)
            return false;
        var index = Array.IndexOf(position.Siblings, id) + delta;
        return index >= 0 && index < position.Siblings.Length && CanEdit(position.Siblings[index], RibbonEditRules.Move);
    }

    private Task Shift(string id, int delta)
    {
        if (!CanShift(id, delta) || Position(id) is not { } position)
            return Task.CompletedTask;
        var target = Array.IndexOf(position.Siblings, id) + (delta < 0 ? -1 : 2);
        return Apply(new Move(id, position.Parent, target < position.Siblings.Length ? position.Siblings[target] : null));
    }

    private IEnumerable<(string Tab, RibbonGroup Group)> Destinations() => View.Tabs.SelectMany(tab =>
        tab.Groups.Where(group => CanEdit(group.Id, RibbonEditRules.AddChildren)).Select(group => (tab.Title, group)));

    private string? Label(string id) => FindPlacement(id) is { } item
        ? item.TitleOverride ?? View.Actions.GetValueOrDefault(item.ActionKey)?.Title
        : View.Tabs.FirstOrDefault(tab => tab.Id == id)?.Title ?? View.Tabs.SelectMany(tab => tab.Groups).FirstOrDefault(group => group.Id == id)?.Title;

    private Task ChangeLabel(string id, string? label) => Apply(new Rename(id, label?.Trim()));

    private Task OpenMenu(string id)
    {
        if (CanOpenMenu(id) && Position(id) is not null)
        {
            menuId = id;
            showMenu = true;
        }
        return Task.CompletedTask;
    }

    private void CloseMenu()
    {
        if (menuId is not null)
            returnFocusId = menuId;
        menuId = null;
        showMenu = false;
    }

    private async Task Apply(RibbonEditOperation operation)
    {
        if (!Editing) return;
        await Edited.InvokeAsync(operation);
        if (operation is Move or Remove)
            CloseMenu();
    }

    private async Task CreateTab()
    {
        var tab = new RibbonTab(NewId(), Text.NewTab, []);
        await Apply(new AddTab(tab));
        selectedId = tab.Id;
        await ActiveTabChanged.InvokeAsync(tab.Id);
    }

    private Task CreateGroup(string tabId) => Apply(new AddGroup(tabId, new RibbonGroup(NewId(), Text.NewGroup, [])));

    private string SizeLabel(RibbonSize size) => size switch
    {
        RibbonSize.Small => Text.Small,
        RibbonSize.Large => Text.Large,
        _ => Text.Medium
    };

    private static string ItemClass(RibbonPlacement placement, bool edit) => $"rk-item rk-size-{(int)placement.Size}{(edit ? " rk-editable" : "")}";

    private string? IconStyle(string? key)
    {
        var url = key is null ? null : IconUrl?.Invoke(key);
        return url is not null && new NavigationTarget(url).IsSafe() && url.IndexOfAny(['\'', '"', '(', ')']) < 0 ? $"--rk-icon:url('{url}')" : null;
    }

    [JSInvokable]
    public Task RibbonHoverTab(string id) => Editing ? SelectTab(id, activate: false) : Task.CompletedTask;

    [JSInvokable]
    public async Task RibbonMenu(string id)
    {
        await OpenMenu(id);
        await InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public Task RibbonMove(string id, string parentId, string? beforeId) =>
        CanEdit(id, RibbonEditRules.Move) && Position(id) is not null
            ? Apply(new Move(id, parentId, beforeId)) : Task.CompletedTask;

    [JSInvokable]
    public Task RibbonDrop(RibbonDropItem item, string parentId, string? beforeId) =>
        CanEdit(parentId, RibbonEditRules.AddChildren) && !string.IsNullOrWhiteSpace(item.ActionKey)
            ? Dropped.InvokeAsync(new RibbonDropRequest(item, parentId, beforeId)) : Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        disposed = true;
        try
        {
            if (module is not null)
            {
                await module.InvokeVoidAsync("dispose", root);
                await module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }
        catch (OperationCanceledException) { }
        finally { receiver?.Dispose(); }
    }
}
