using System.Text.Json;
using System.Text.Json.Serialization;

namespace RibbonKit.Model;

public enum RibbonSize { Small = 1, Medium = 2, Large = 3 }

public sealed record RibbonPlacement(string Id, string ActionKey, string? TitleOverride = null,
    string? IconOverride = null, RibbonSize Size = RibbonSize.Medium, bool UserPinned = false,
    string? TemplateId = null);

public sealed record RibbonGroup(string Id, string Title, RibbonPlacement[] Items, string? TemplateId = null,
    bool UserPinned = false);

public sealed record RibbonTab(string Id, string Title, RibbonGroup[] Groups, string? ActivationKey = null,
    string? TemplateId = null, bool UserPinned = false);

public sealed record RibbonDocument
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxJsonLength = 128 * 1024;
    public const string RootId = "ribbon.root";
    public const string LeadingId = "ribbon.leading";
    public const string TrailingId = "ribbon.trailing";

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public int TemplateVersion { get; init; } = 1;
    public RibbonPlacement[] Leading { get; init; } = [];
    public RibbonTab[] Tabs { get; init; } = [];
    public RibbonPlacement[] Trailing { get; init; } = [];
    public string[] SuppressedDefaultIds { get; init; } = [];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All),
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 16
    };

    public static RibbonDocument Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > MaxJsonLength)
            throw new ArgumentException("Раскладка превышает допустимый размер.", nameof(json));
        using var value = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = JsonOptions.MaxDepth });
        return Parse(value.RootElement);
    }

    public static RibbonDocument Parse(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty("schemaVersion", out var version) ||
            version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) ||
            number != CurrentSchemaVersion)
            throw new ArgumentException("Неподдерживаемая версия раскладки.", nameof(json));
        if (json.GetRawText().Length > MaxJsonLength)
            throw new ArgumentException("Раскладка превышает допустимый размер.", nameof(json));
        var result = json.Deserialize<RibbonDocument>(JsonOptions) ??
            throw new ArgumentException("Пустая раскладка.", nameof(json));
        result.Validate();
        return result;
    }

    public string ToJson()
    {
        Validate();
        var json = JsonSerializer.Serialize(this, JsonOptions);
        if (json.Length > MaxJsonLength)
            throw new ArgumentException("Раскладка превышает допустимый размер.");
        return json;
    }

    public IEnumerable<RibbonPlacement> Placements() =>
        Leading.Concat(Tabs.SelectMany(tab => tab.Groups).SelectMany(group => group.Items)).Concat(Trailing);

    public IEnumerable<string> ActionKeys() => Placements().Select(item => item.ActionKey)
        .Concat(Tabs.Select(tab => tab.ActivationKey).OfType<string>()).Distinct(StringComparer.Ordinal);

    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion || TemplateVersion < 1)
            throw new ArgumentException("Неподдерживаемая версия раскладки.");
        Limit(Leading, 64);
        Limit(Tabs, 32);
        Limit(Trailing, 64);
        Limit(SuppressedDefaultIds, 512);

        HashSet<string> ids = new(StringComparer.Ordinal) { RootId, LeadingId, TrailingId };
        HashSet<string> templates = new(StringComparer.Ordinal);
        foreach (var tab in Tabs)
        {
            Node(tab.Id, tab.TemplateId);
            Text(tab.Title, 128, "название вкладки");
            if (tab.ActivationKey is not null) Text(tab.ActivationKey, 256, "ключ команды");
            Limit(tab.Groups, 32);
            foreach (var group in tab.Groups)
            {
                Node(group.Id, group.TemplateId);
                Text(group.Title, 128, "название группы");
                Limit(group.Items, 128);
                foreach (var item in group.Items) Item(item);
            }
        }
        foreach (var item in Leading) Item(item);
        foreach (var item in Trailing) Item(item);
        if (ids.Count > 2048)
            throw new ArgumentException("Превышено допустимое число элементов раскладки.");
        HashSet<string> suppressed = new(StringComparer.Ordinal);
        foreach (var id in SuppressedDefaultIds)
        {
            Text(id, 128, "идентификатор шаблона");
            if (!suppressed.Add(id) || templates.Contains(id))
                throw new ArgumentException("Некорректный список скрытых штатных элементов.");
        }

        void Node(string id, string? templateId)
        {
            Text(id, 128, "идентификатор");
            if (!ids.Add(id))
                throw new ArgumentException("Идентификатор элемента раскладки повторяется.");
            if (templateId is null) return;
            Text(templateId, 128, "идентификатор шаблона");
            if (!templates.Add(templateId))
                throw new ArgumentException("Идентификатор шаблона раскладки повторяется.");
        }

        void Item(RibbonPlacement item)
        {
            Node(item.Id, item.TemplateId);
            Text(item.ActionKey, 256, "ключ команды");
            if (item.TitleOverride is not null) Text(item.TitleOverride, 128, "название кнопки");
            if (item.IconOverride is not null) Text(item.IconOverride, 512, "значок");
            if (!Enum.IsDefined(item.Size)) throw new ArgumentException("Неизвестный размер кнопки.");
        }
    }

    private static void Limit<T>(T[]? values, int max)
    {
        if (values is null || values.Length > max || values.Any(value => value is null))
            throw new ArgumentException("Некорректный размер или содержимое списка раскладки.");
    }

    internal static void Text(string? text, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > max || text.Any(char.IsControl))
            throw new ArgumentException($"Некорректное поле «{field}».");
    }
}
