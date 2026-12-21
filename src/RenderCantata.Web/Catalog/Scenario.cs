namespace RenderCantata.Web;

internal sealed record Scenario(string Id, string Name, string Template, int Version,
    string StepsNode, int Steps, string[] SizeNodes, string Geometry, string? Negative,
    string Caption, string? ReferenceNode, string? ReferencePrefix, int FirstReference, string? Annotation,
    string? Purpose = null, int Multiple = 32, string? FirstImageNode = null, int MaxReferences = 4,
    string PromptNode = "5", string? PromptField = null, string? Prefix = null,
    string OutputNode = "9", string? DirectInput = null, string? LyricsField = null, int MinReferences = 0, string? SecondReferenceNode = null,
    LanguageTrial? LanguageTrial = null);
