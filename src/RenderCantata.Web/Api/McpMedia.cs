using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace RenderCantata.Web;

internal static class McpMedia
{
    public static async Task<ContentBlock> ReadAsync(GenerationStore store, Attempt job, CancellationToken token)
    {
        if (job.MediaRemovedUtc != null || string.IsNullOrEmpty(job.Result) ||
            Path.GetFileName(job.Result) != job.Result || job.MediaType is not { } mime)
            throw new McpException("Результат недоступен.");
        var path = Path.Combine(store.Media.Folder(job), job.Result);
        if (!File.Exists(path)) throw new McpException("Файл результата удалён.");
        var data = await File.ReadAllBytesAsync(path, token);
        return mime switch
        {
            "image/png" => ImageContentBlock.FromBytes(data, mime),
            "audio/flac" or "audio/wav" or "audio/mpeg" => AudioContentBlock.FromBytes(data, mime),
            _ => new EmbeddedResourceBlock { Resource = BlobResourceContents.FromBytes(data,
                $"rendercantata://outputs/{job.Oid}/result.{MediaResult.Extension(mime)}", mime) }
        };
    }
}
