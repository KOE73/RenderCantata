namespace RibbonKit.Model;

public enum RibbonControlKind { Button, Toggle, TextInput, NumberInput, Status }

public sealed record NavigationTarget(string Href, bool NewTab = false)
{
    public bool IsSafe()
    {
        if (string.IsNullOrWhiteSpace(Href) || Href != Href.Trim() || Href.Any(char.IsControl) ||
            Href.Contains('\\') || Href.StartsWith("//", StringComparison.Ordinal))
            return false;
        if (Href.StartsWith('/')) return true;
        if (Uri.TryCreate(Href, UriKind.Absolute, out var absolute))
            return absolute.Scheme is "http" or "https" && string.IsNullOrEmpty(absolute.UserInfo);
        return Uri.TryCreate(Href, UriKind.Relative, out _) &&
            !Href.Split('/', '?', '#')[0].Contains(':');
    }
}

public sealed record ActionDescription(string ActionKey, string Title, string? IconKey = null,
    string? Tooltip = null, RibbonControlKind Kind = RibbonControlKind.Button, bool Visible = true,
    bool Enabled = true, bool Checked = false, bool Busy = false, bool CanPlace = false, string? Value = null,
    NavigationTarget? Navigation = null, bool AllowInEdit = false);

public sealed record RibbonContribution(string OwnerId, RibbonTab[] Tabs, RibbonPlacement[]? Leading = null,
    RibbonPlacement[]? Trailing = null);

public sealed record RibbonDropItem(string ActionKey, string? Title = null, string? IconKey = null,
    RibbonSize Size = RibbonSize.Medium);

public sealed record RibbonSaveResult(bool Success, RibbonDocument? Document = null, string? Revision = null,
    string? Error = null);

public sealed record RibbonView(RibbonPlacement[] Leading, RibbonTab[] Tabs, RibbonPlacement[] Trailing,
    IReadOnlyDictionary<string, ActionDescription> Actions)
{
    public IReadOnlySet<string> TransientIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    public static RibbonView Create(RibbonDocument document, IEnumerable<ActionDescription> descriptions,
        IEnumerable<RibbonContribution>? contributions = null, bool editing = false)
    {
        var actions = new Dictionary<string, ActionDescription>(StringComparer.Ordinal);
        foreach (var description in descriptions)
        {
            if (!description.Visible) continue;
            var safe = description.Navigation is { } target && !target.IsSafe()
                ? description with { Navigation = null, Enabled = false }
                : description;
            actions.Add(description.ActionKey, safe);
        }

        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<string> transient = new(StringComparer.Ordinal);
        HashSet<string> owners = new(StringComparer.Ordinal);
        var leading = document.Leading.Where(Visible).ToList();
        var tabs = document.Tabs.Where(VisibleTab).Select(Project).ToList();
        var trailing = document.Trailing.Where(Visible).ToList();
        foreach (var item in document.Placements()) ids.Add(item.Id);
        foreach (var tab in document.Tabs)
        {
            ids.Add(tab.Id);
            foreach (var group in tab.Groups) ids.Add(group.Id);
        }

        foreach (var contribution in contributions ?? [])
        {
            if (!owners.Add(contribution.OwnerId)) throw new ArgumentException("Повторяется владелец вкладок.");
            foreach (var item in contribution.Leading ?? [])
            {
                Register(item.Id);
                if (Visible(item)) leading.Add(item);
            }
            foreach (var tab in contribution.Tabs)
            {
                Register(tab.Id);
                foreach (var group in tab.Groups)
                {
                    Register(group.Id);
                    foreach (var item in group.Items) Register(item.Id);
                }
                if (VisibleTab(tab)) tabs.Add(Project(tab));
            }
            foreach (var item in contribution.Trailing ?? [])
            {
                Register(item.Id);
                if (Visible(item)) trailing.Add(item);
            }
        }
        return new(leading.ToArray(), tabs.ToArray(), trailing.ToArray(), actions) { TransientIds = transient };

        bool Visible(RibbonPlacement item) => actions.ContainsKey(item.ActionKey);
        bool VisibleTab(RibbonTab tab) => tab.ActivationKey is null || actions.ContainsKey(tab.ActivationKey);
        RibbonTab Project(RibbonTab tab) => tab with
        {
            Groups = tab.Groups.Select(group => group with { Items = group.Items.Where(Visible).ToArray() })
                .Where(group => editing || group.Items.Length > 0).ToArray()
        };
        void Register(string id)
        {
            if (!ids.Add(id)) throw new ArgumentException("Повторяется идентификатор элемента рибона.");
            transient.Add(id);
        }
    }
}
