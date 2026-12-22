using ModelContextProtocol;

namespace RenderCantata.Web;

internal sealed class McpPhotos : IDisposable
{
    private readonly List<MemoryStream> streams = [];
    public List<IFormFile> Files { get; } = [];

    public McpPhotos(string[]? photos)
    {
        if (photos is null) return;
        if (photos.Length > GenerationEndpoints.MaxReferences)
            throw new McpException("Допустимо до четырёх референсов.");
        try
        {
            foreach (var photo in photos)
            {
                var content = photo?.Trim() ?? "";
                if (content.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                    throw new McpException("Передайте содержимое фото через бинарный параметр клиента.");
                if (content.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase) ||
                    content.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase))
                    content = content[(content.IndexOf(',') + 1)..];
                if (content.Length is 0 or > ((GenerationEndpoints.MaxReferenceSize + 2) / 3 * 4))
                    throw new McpException("Нужно непустое фото до 10 МиБ.");
                var data = Convert.FromBase64String(content);
                if (data.Length is 0 or > GenerationEndpoints.MaxReferenceSize)
                    throw new McpException("Нужно непустое фото до 10 МиБ.");
                var stream = new MemoryStream(data, writable: false);
                streams.Add(stream);
                Files.Add(new FormFile(stream, 0, data.Length, "references", "image"));
            }
        }
        catch (FormatException)
        {
            Dispose();
            throw new McpException("Неверный Base64. Передайте содержимое PNG или JPEG.");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        foreach (var stream in streams) stream.Dispose();
    }
}
