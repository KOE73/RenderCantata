namespace RenderCantata.Web;

internal static class ImageCatalog
{
    public const string GalleryTitle = "WINTER ON EUROPA";
    public const string GalleryPrompt = """Vertical 2:3 illustrated science-fiction travel poster. A small red fox in a teal expedition jacket stands beside a silver rover on a snow-covered alien plain. A giant ringed planet hangs low behind blue ice arches. Warm amber headlights contrast with the cold blue twilight. Bold readable headline at the top: "WINTER ON EUROPA". No other text.""";

    public static IReadOnlyList<ImageModel> Models { get; private set; } = [];

    public static IReadOnlyList<ImageModel> Definitions { get; private set; } = [];

    public static string WorkflowRoot { get; private set; } = "";

    public static void Load(string root)
    {
        WorkflowRoot = Path.Combine(root, "Workflows");
        var json = File.ReadAllText(Path.Combine(root, "Catalog", "models.json"));
        var models = System.Text.Json.JsonSerializer.Deserialize<ImageModel[]>(json, System.Text.Json.JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Empty catalog");
        if (models.Length == 0 || models.DistinctBy(m => m.Id).Count() != models.Length)
            throw new InvalidDataException("Model identifiers must be unique.");
        foreach (var model in models)
        {
            if (model.Scenarios.Length == 0 || model.Scenarios.DistinctBy(s => s.Id).Count() != model.Scenarios.Length)
                throw new InvalidDataException(model.Id);
            foreach (var scenario in model.Scenarios)
                if (scenario.Multiple is not (16 or 32) || scenario.MaxReferences is < 1 or > 4 || Path.GetFileName(scenario.Template) != scenario.Template || !scenario.Template.EndsWith(".api.json", StringComparison.Ordinal))
                    throw new InvalidDataException(scenario.Template);
        }
        Definitions = models;
        Models = models.Where(m => m.Enabled).ToArray();
    }
}
