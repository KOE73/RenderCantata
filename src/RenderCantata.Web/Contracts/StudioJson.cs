using System.Text.Json;

namespace RenderCantata.Web;

internal static class StudioJson
{
    public static readonly UnicodeJsonEncoder Encoder = new();
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web) { Encoder = Encoder };
    public static readonly JsonSerializerOptions Model = new() { Encoder = Encoder };
}
