namespace RenderCantata.Web;

internal sealed record ImageModel(string Id, string Name, string? Logo, string OfficialPage,
    string MediaType, Scenario[] Scenarios, bool Enabled = true, string[]? Tags = null,
    string? Focus = null, string? Strength = null, string? Limitation = null)
{
    public Scenario? Resolve(string? id, int references) => Scenarios.FirstOrDefault(s =>
        (string.IsNullOrEmpty(id) || s.Id == id) && (s.ReferenceNode != null) == (references > 0));
}
