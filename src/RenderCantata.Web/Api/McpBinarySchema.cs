using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace RenderCantata.Web;

internal static class McpBinarySchema
{
    public static void Annotate(ListToolsResult result)
    {
        for (var index = 0; index < result.Tools.Count; index++)
        {
            var tool = result.Tools[index];
            if (tool.Name != "enqueue_generation") continue;
            var schema = JsonNode.Parse(tool.InputSchema.GetRawText())!;
            var references = schema["properties"]!["references"]!;
            references["type"] = "array";
            references.AsObject().Remove("default");
            references["maxItems"] = GenerationEndpoints.MaxReferences;
            references["items"] = new JsonObject
            {
                ["type"] = "string",
                ["contentEncoding"] = "base64",
                ["contentMediaType"] = "image/*"
            };
            var copy = JsonSerializer.SerializeToElement(tool).Deserialize<Tool>()!;
            copy.InputSchema = JsonSerializer.SerializeToElement(schema);
            result.Tools[index] = copy;
        }
    }
}
