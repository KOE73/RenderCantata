using RibbonKit.Model;

namespace RibbonKit.Editing;

[Flags]
public enum RibbonEditRules
{
    None = 0,
    Move = 1,
    Rename = 2,
    Remove = 4,
    ChangePresentation = 8,
    AddChildren = 16,
    Copy = 32,
    All = Move | Rename | Remove | ChangePresentation | AddChildren | Copy
}

public sealed class RibbonEditPolicy
{
    private readonly Dictionary<string, RibbonEditRules> _rules;
    private readonly Dictionary<string, RibbonNode> _baseline;
    private readonly HashSet<string> _knownTemplates;
    private readonly bool _hasBaseline;
    private readonly bool _restrictTemplates;

    public RibbonEditPolicy(RibbonDocument? baseline = null, IReadOnlyDictionary<string, RibbonEditRules>? rules = null,
        bool restrictTemplates = false)
    {
        _rules = rules is null ? new(StringComparer.Ordinal) : new(rules, StringComparer.Ordinal);
        _hasBaseline = baseline is not null;
        _restrictTemplates = restrictTemplates;
        _baseline = baseline is null ? new(StringComparer.Ordinal) :
            RibbonNode.BuildIndex(RibbonDocument.Parse(baseline.ToJson()));
        _knownTemplates = _baseline.Values.Select(node => node.TemplateId).OfType<string>()
            .Concat(baseline?.SuppressedDefaultIds ?? []).ToHashSet(StringComparer.Ordinal);
    }

    public RibbonEditRules RulesFor(string id) => _rules.GetValueOrDefault(id, RibbonEditRules.All);

    public RibbonEditPolicy WithBaseline(RibbonDocument baseline) => new(baseline, _rules, restrictTemplates: true);

    internal void Demand(string id, RibbonEditRules rule)
    {
        if ((RulesFor(id) & rule) != rule)
            throw new ArgumentException("Это размещение защищено настройками приложения.");
    }

    public void Validate(RibbonDocument document)
    {
        document.Validate();
        if (!_hasBaseline) return;
        var nodes = RibbonNode.BuildIndex(document);
        foreach (var (id, original) in _baseline)
        {
            if (!nodes.TryGetValue(id, out var current))
            {
                Demand(id, RibbonEditRules.Remove);
                continue;
            }
            if (original.Value.GetType() != current.Value.GetType() || original.TemplateId != current.TemplateId ||
                original.ActionKey != current.ActionKey)
                throw new ArgumentException("Идентичность элемента раскладки изменилась.");
            if (original.ParentId != current.ParentId)
            {
                Demand(id, RibbonEditRules.Move);
                Demand(current.ParentId, RibbonEditRules.AddChildren);
            }
            if (original.Title != current.Title) Demand(id, RibbonEditRules.Rename);
            if (original.Value is RibbonPlacement originalItem && current.Value is RibbonPlacement currentItem &&
                (originalItem.Size != currentItem.Size || originalItem.IconOverride != currentItem.IconOverride))
                Demand(id, RibbonEditRules.ChangePresentation);
            if (original.Pinned != current.Pinned) Demand(id, RibbonEditRules.ChangePresentation);
        }
        foreach (var (id, node) in nodes)
        {
            if (_baseline.ContainsKey(id)) continue;
            if (_restrictTemplates && (node.TemplateId is not null || node.Value is RibbonTab { ActivationKey: not null }))
                throw new ArgumentException("Штатный элемент может добавить только хост.");
            Demand(node.ParentId, RibbonEditRules.AddChildren);
        }
        if (_restrictTemplates && document.SuppressedDefaultIds.Any(id => !_knownTemplates.Contains(id)))
            throw new ArgumentException("Штатный элемент для скрытия отсутствует в исходной раскладке.");

        // Сравнивается относительный порядок защищённых элементов в каждом контейнере.
        foreach (var parent in _baseline.Values.Where(Fixed).Select(node => node.ParentId).Distinct(StringComparer.Ordinal))
        {
            var original = _baseline.Values.Where(node => node.ParentId == parent && Fixed(node) &&
                nodes.ContainsKey(node.Id)).OrderBy(node => node.Index).Select(node => node.Id);
            var current = nodes.Values.Where(node => node.ParentId == parent && _baseline.ContainsKey(node.Id) &&
                Fixed(node)).OrderBy(node => node.Index).Select(node => node.Id);
            if (!original.SequenceEqual(current, StringComparer.Ordinal))
                throw new ArgumentException("Порядок защищённых элементов изменился.");
        }
    }

    private bool Fixed(RibbonNode node) => !RulesFor(node.Id).HasFlag(RibbonEditRules.Move);
}

internal sealed record RibbonNode(string Id, string ParentId, int Index, object Value)
{
    internal string? TemplateId => Value switch
    {
        RibbonPlacement placement => placement.TemplateId,
        RibbonGroup group => group.TemplateId,
        RibbonTab tab => tab.TemplateId,
        _ => null
    };

    internal string? ActionKey => Value switch
    {
        RibbonPlacement placement => placement.ActionKey,
        RibbonTab tab => tab.ActivationKey,
        _ => null
    };

    internal string? Title => Value switch
    {
        RibbonPlacement placement => placement.TitleOverride,
        RibbonGroup group => group.Title,
        RibbonTab tab => tab.Title,
        _ => null
    };

    internal bool Pinned => Value switch
    {
        RibbonPlacement placement => placement.UserPinned,
        RibbonGroup group => group.UserPinned,
        RibbonTab tab => tab.UserPinned,
        _ => false
    };

    internal static Dictionary<string, RibbonNode> BuildIndex(RibbonDocument document)
    {
        Dictionary<string, RibbonNode> result = new(StringComparer.Ordinal);
        AddItems(document.Leading, RibbonDocument.LeadingId);
        AddItems(document.Trailing, RibbonDocument.TrailingId);
        for (var t = 0; t < document.Tabs.Length; t++)
        {
            var tab = document.Tabs[t];
            result.Add(tab.Id, new(tab.Id, RibbonDocument.RootId, t, tab));
            for (var g = 0; g < tab.Groups.Length; g++)
            {
                var group = tab.Groups[g];
                result.Add(group.Id, new(group.Id, tab.Id, g, group));
                AddItems(group.Items, group.Id);
            }
        }
        return result;

        void AddItems(RibbonPlacement[] items, string parentId)
        {
            for (var i = 0; i < items.Length; i++)
                result.Add(items[i].Id, new(items[i].Id, parentId, i, items[i]));
        }
    }
}
