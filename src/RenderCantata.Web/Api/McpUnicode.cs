using System.IO.Pipelines;
using System.Text;
using System.Text.Json;

namespace RenderCantata.Web;

// The SDK serializes the outer JSON-RPC envelope with its own options.
// Keep each server-sent event independent, including heartbeats and event IDs.
internal static class McpUnicode
{
    public static async Task WriteAsync(HttpContext context, Func<Task> next)
    {
        var response = context.Response;
        var original = response.Body;
        var pipe = new Pipe();
        response.Body = pipe.Writer.AsStream(leaveOpen: true);
        var copy = CopyAsync(pipe.Reader, original, response, context.RequestAborted);
        try
        {
            await next();
        }
        finally
        {
            response.Body = original;
            await pipe.Writer.CompleteAsync();
            await copy;
        }
    }

    private static async Task CopyAsync(PipeReader source, Stream output, HttpResponse response, CancellationToken ct)
    {
        await using var stream = source.AsStream();
        var first = await source.ReadAsync(ct);
        source.AdvanceTo(first.Buffer.Start);
        if (response.ContentLength != null ||
            response.ContentType?.StartsWith("text/event-stream", StringComparison.OrdinalIgnoreCase) != true)
        {
            await stream.CopyToAsync(output, ct);
            return;
        }
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            var prefix = line.StartsWith("data:", StringComparison.Ordinal) ? "data: " : "";
            var payload = prefix.Length == 0 ? line : line[5..].TrimStart();
            if (prefix.Length > 0 && payload.StartsWith('{'))
            {
                try
                {
                    using var doc = JsonDocument.Parse(payload);
                    line = prefix + JsonSerializer.Serialize(doc.RootElement, StudioJson.Model);
                }
                catch (JsonException) { /* Preserve non-JSON event data. */ }
            }
            await output.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), ct);
            if (line.Length == 0) await output.FlushAsync(ct);
        }
    }
}
