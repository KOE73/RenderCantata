#if STUDIO_TRANSLATION
using System.Text.Json;

namespace RenderCantata.Web;

// SPLA builds its own HTTP content. Re-emit only the JSON envelope, never parse the prompt itself.
internal sealed class TranslationJsonHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is { } content && content.Headers.ContentType?.MediaType == "application/json")
        {
            using var json = JsonDocument.Parse(await content.ReadAsByteArrayAsync(cancellationToken));
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(json.RootElement, StudioJson.Model));
            request.Content.Headers.ContentType = new("application/json") { CharSet = "utf-8" };
            content.Dispose();
        }
        return await base.SendAsync(request, cancellationToken);
    }
}
#endif
