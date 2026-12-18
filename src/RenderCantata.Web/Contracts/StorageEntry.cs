namespace RenderCantata.Web;

internal sealed record StorageEntry(Guid Id, DateTime CreatedUtc, string Model, string Folder,
    string Status, string? Result, string? MediaType, int Width, int Height, string? Protection, Dictionary<string,long> Files, string[] Removable)
{
    public long Bytes => Files.Values.Sum();
    public long CanFree => Removable.Sum(name => Files[name]);
}
