using RibbonKit.Model;

namespace RibbonKit.Editing;

public abstract record RibbonEditOperation;
public sealed record AddTab(RibbonTab Tab, string? BeforeId = null) : RibbonEditOperation;
public sealed record AddGroup(string ParentId, RibbonGroup Group, string? BeforeId = null) : RibbonEditOperation;
public sealed record AddItem(string ParentId, RibbonPlacement Item, string? BeforeId = null) : RibbonEditOperation;
public sealed record Move(string Id, string ParentId, string? BeforeId = null) : RibbonEditOperation;
public sealed record Copy(string Id, string NewId, string ParentId, string? BeforeId = null) : RibbonEditOperation;
public sealed record Remove(string Id) : RibbonEditOperation;
public sealed record Rename(string Id, string? Title) : RibbonEditOperation;
public sealed record SetSize(string Id, RibbonSize Size) : RibbonEditOperation;
public sealed record SetPinned(string Id, bool Pinned) : RibbonEditOperation;
public sealed record EditResult(bool Success, RibbonDocument Document, string? Error = null);

public static class RibbonEditor
{
    public static EditResult Apply(RibbonDocument document, RibbonEditOperation operation, RibbonEditPolicy policy)
    {
        try
        {
            document.Validate();
            var nodes = RibbonNode.BuildIndex(document);
            var next = operation switch
            {
                AddTab(var tab, var before) when tab is { TemplateId: null, ActivationKey: null, Groups.Length: 0 } =>
                    Add(RibbonDocument.RootId, tab.Id, tab, before),
                AddGroup(var parent, var group, var before) when group is { TemplateId: null, Items.Length: 0 } =>
                    Add(parent, group.Id, group, before),
                AddItem(var parent, var item, var before) when item is { TemplateId: null } =>
                    Add(parent, item.Id, item, before),
                Move(var id, var parent, var before) => MoveNode(id, parent, before),
                Copy(var id, var newId, var parent, var before) => CopyNode(id, newId, parent, before),
                Remove(var id) => RemoveNode(id),
                Rename(var id, var title) => Update(id, RibbonEditRules.Rename, value => value switch
                {
                    RibbonTab tab => tab with { Title = title ?? "" },
                    RibbonGroup group => group with { Title = title ?? "" },
                    RibbonPlacement placement => placement with { TitleOverride = title },
                    _ => throw Invalid()
                }),
                SetSize(var id, var size) => Update(id, RibbonEditRules.ChangePresentation, value => value is RibbonPlacement item
                    ? item with { Size = size }
                    : throw Invalid()),
                SetPinned(var id, var pinned) => Update(id, RibbonEditRules.ChangePresentation, value => value switch
                {
                    RibbonTab tab => tab with { UserPinned = pinned },
                    RibbonGroup group => group with { UserPinned = pinned },
                    RibbonPlacement item => item with { UserPinned = pinned },
                    _ => throw Invalid()
                }),
                _ => throw Invalid()
            };
            policy.Validate(next);
            return new(true, next);

            RibbonNode Find(string id) => nodes.GetValueOrDefault(id) ??
                throw new ArgumentException("Элемент раскладки не найден.");

            void CheckParents(string parentId)
            {
                while (nodes.TryGetValue(parentId, out var parent))
                {
                    if (parent.Pinned) throw new ArgumentException("Контейнер закреплён.");
                    parentId = parent.ParentId;
                }
            }

            void CheckNew(string id, string parent)
            {
                RibbonDocument.Text(id, 128, "идентификатор");
                if (nodes.ContainsKey(id)) throw new ArgumentException("Этот идентификатор уже занят.");
                policy.Demand(parent, RibbonEditRules.AddChildren);
                CheckParents(parent);
            }

            RibbonDocument Add(string parent, string id, object value, string? before)
            {
                CheckNew(id, parent);
                return Insert(document, parent, before, value);
            }

            RibbonDocument MoveNode(string id, string parent, string? before)
            {
                var node = Find(id);
                if (before == id && parent == node.ParentId) return document;
                policy.Demand(id, RibbonEditRules.Move);
                if (node.Pinned) throw new ArgumentException("Размещение закреплено.");
                CheckParents(node.ParentId);
                CheckParents(parent);
                if (parent != node.ParentId) policy.Demand(parent, RibbonEditRules.AddChildren);
                return Insert(Replace(document, node, null), parent, before, node.Value);
            }

            RibbonDocument CopyNode(string id, string newId, string parent, string? before)
            {
                var node = Find(id);
                policy.Demand(id, RibbonEditRules.Copy);
                if (node.Value is not RibbonPlacement item) throw Invalid();
                return Add(parent, newId, item with { Id = newId, TemplateId = null, UserPinned = false }, before);
            }

            RibbonDocument RemoveNode(string id)
            {
                var node = Find(id);
                CheckParents(node.ParentId);
                var removed = nodes.Values.Where(candidate => candidate.Id == id || IsDescendant(candidate, id));
                var suppressed = new HashSet<string>(document.SuppressedDefaultIds, StringComparer.Ordinal);
                foreach (var candidate in removed)
                {
                    policy.Demand(candidate.Id, RibbonEditRules.Remove);
                    if (candidate.Pinned) throw new ArgumentException("Размещение закреплено.");
                    if (candidate.TemplateId is { } templateId) suppressed.Add(templateId);
                }
                return Replace(document, node, null) with
                {
                    SuppressedDefaultIds = suppressed.Order(StringComparer.Ordinal).ToArray()
                };
            }

            bool IsDescendant(RibbonNode node, string ancestor)
            {
                while (nodes.TryGetValue(node.ParentId, out var parent))
                {
                    if (parent.Id == ancestor) return true;
                    node = parent;
                }
                return false;
            }

            RibbonDocument Update(string id, RibbonEditRules rule, Func<object, object> update)
            {
                var node = Find(id);
                policy.Demand(id, rule);
                CheckParents(node.ParentId);
                return Replace(document, node, update(node.Value));
            }
        }
        catch (ArgumentException exception)
        {
            return new(false, document, exception.Message);
        }
    }

    private static RibbonDocument Insert(RibbonDocument document, string parent, string? before, object value)
    {
        if (value is RibbonTab tab && parent == RibbonDocument.RootId)
            return document with { Tabs = InsertAt(document.Tabs, tab, before, item => item.Id) };
        if (value is RibbonGroup group)
        {
            if (!document.Tabs.Any(item => item.Id == parent)) throw Invalid();
            return document with
            {
                Tabs = document.Tabs.Select(item => item.Id == parent
                    ? item with { Groups = InsertAt(item.Groups, group, before, entry => entry.Id) }
                    : item).ToArray()
            };
        }
        if (value is not RibbonPlacement placement) throw Invalid();
        if (parent == RibbonDocument.LeadingId)
            return document with { Leading = InsertAt(document.Leading, placement, before, item => item.Id) };
        if (parent == RibbonDocument.TrailingId)
            return document with { Trailing = InsertAt(document.Trailing, placement, before, item => item.Id) };
        if (!document.Tabs.Any(item => item.Groups.Any(entry => entry.Id == parent))) throw Invalid();
        return document with
        {
            Tabs = document.Tabs.Select(item => item.Groups.Any(entry => entry.Id == parent)
                ? item with
                {
                    Groups = item.Groups.Select(entry => entry.Id == parent
                        ? entry with { Items = InsertAt(entry.Items, placement, before, item => item.Id) }
                        : entry).ToArray()
                }
                : item).ToArray()
        };
    }

    private static T[] InsertAt<T>(T[] source, T value, string? before, Func<T, string> id)
    {
        var index = before is null ? source.Length : Array.FindIndex(source, item => id(item) == before);
        if (index < 0) throw new ArgumentException("Позиция вставки не найдена.");
        return [.. source.AsSpan(0, index), value, .. source.AsSpan(index)];
    }

    private static RibbonDocument Replace(RibbonDocument document, RibbonNode node, object? value)
    {
        if (node.Value is RibbonTab)
            return document with { Tabs = ReplaceAt(document.Tabs, node.Index, (RibbonTab?)value) };
        if (node.Value is RibbonGroup)
            return document with
            {
                Tabs = document.Tabs.Select(tab => tab.Id == node.ParentId
                    ? tab with { Groups = ReplaceAt(tab.Groups, node.Index, (RibbonGroup?)value) }
                    : tab).ToArray()
            };
        var placement = (RibbonPlacement?)value;
        if (node.ParentId == RibbonDocument.LeadingId)
            return document with { Leading = ReplaceAt(document.Leading, node.Index, placement) };
        if (node.ParentId == RibbonDocument.TrailingId)
            return document with { Trailing = ReplaceAt(document.Trailing, node.Index, placement) };
        return document with
        {
            Tabs = document.Tabs.Select(tab => tab.Groups.Any(group => group.Id == node.ParentId)
                ? tab with
                {
                    Groups = tab.Groups.Select(group => group.Id == node.ParentId
                        ? group with { Items = ReplaceAt(group.Items, node.Index, placement) }
                        : group).ToArray()
                }
                : tab).ToArray()
        };
    }

    private static T[] ReplaceAt<T>(T[] source, int index, T? value) where T : class =>
        value is null
            ? [.. source.AsSpan(0, index), .. source.AsSpan(index + 1)]
            : [.. source.AsSpan(0, index), value, .. source.AsSpan(index + 1)];

    private static ArgumentException Invalid() => new("Операция не подходит для этого уровня раскладки.");
}

public sealed class EditorSession(RibbonDocument document, string? revision)
{
    public RibbonDocument Document { get; private set; } = document;
    public string? Revision { get; private set; } = revision;

    public EditResult Apply(RibbonEditOperation operation, RibbonEditPolicy policy)
    {
        var result = RibbonEditor.Apply(Document, operation, policy);
        if (result.Success) Document = result.Document;
        return result;
    }

    public void Reset(RibbonDocument document, string? revision)
    {
        Document = document;
        Revision = revision;
    }
}
