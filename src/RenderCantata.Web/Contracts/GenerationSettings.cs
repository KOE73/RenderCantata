using System.Text.Json;
namespace RenderCantata.Web;

internal sealed record GenerationSettings
{
    public Dictionary<string, EditorText> Editors { get; init; } = new();
    public string Lyrics { get; init; } = "";
    public int Version { get; init; } = 1;
    public int Width { get; init; } = 768;
    public bool FreeAspect { get; init; }
    public int Height { get; init; } = 1152;
    public Dictionary<string,int> Steps { get; init; } = new();
    public Region[] Regions { get; init; } = [];
    public string NegativeDraft { get; init; } = "";
    public bool FixedSeed { get; init; }
    public static GenerationSettings Parse(string? json) => string.IsNullOrEmpty(json) ? new() :
        JsonSerializer.Deserialize<GenerationSettings>(json, StudioJson.Web) ?? throw new JsonException();
    public string Serialize() => JsonSerializer.Serialize(this, StudioJson.Web);
    public bool Valid(int multiple) => Version == 1 &&
        Editors is { Count: <= 3 } && Editors.All(e => e.Key is "prompt" or "negativePrompt" or "lyrics" &&
            e.Value is not null && e.Value.Valid(e.Key == "lyrics" ? 6000 : 12000)) && Lyrics is { Length: <= 6000 } && Width is >= 256 and <= 2048 && Height is >= 256 and <= 2048 &&
        Width % multiple == 0 && Height % multiple == 0 && Math.Max(Width,Height) <= 6 * Math.Min(Width,Height) &&
        NegativeDraft is { Length: <= 12000 } && Regions is { Length: <= 12 } && Regions.All(r => r is { Valid:true }) &&
        Steps is { Count: <= 128 } && Steps.All(pair => pair.Value is >= 1 and <= 100 &&
            ImageCatalog.Definitions.Any(m => m.Scenarios.Any(s => pair.Key == m.Id + "/" + s.Id)));
}
