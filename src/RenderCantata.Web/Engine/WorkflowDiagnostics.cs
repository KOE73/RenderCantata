using System.Text.Json.Nodes;
namespace RenderCantata.Web;

internal static class WorkflowDiagnostics
{
    public static async Task<object> Inspect(IHttpClientFactory clients, CancellationToken cancellation)
    {
        JsonObject? nodes = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            using var client = clients.CreateClient("ComfyUI");
            nodes = await client.GetFromJsonAsync<JsonObject>("object_info",timeout.Token);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException) { }
        var rows = new List<object>();
        foreach (var model in ImageCatalog.Models)
        foreach (var scenario in model.Scenarios)
        {
            var issues = new HashSet<string>();
            var path = Path.Combine(ImageCatalog.WorkflowRoot,scenario.Template);
            if (!File.Exists(path)) issues.Add("Нет файла " + scenario.Template);
            else if (nodes == null) issues.Add("ComfyUI недоступен, узлы и веса не проверены");
            else try
            {
                var graph = JsonNode.Parse(await File.ReadAllTextAsync(path,cancellation))!.AsObject();
                if (scenario.ReferenceNode != null && !nodes.ContainsKey("LoadImage")) issues.Add("Нет узла LoadImage");
                foreach (var entry in graph)
                {
                    var type = entry.Value!["class_type"]!.GetValue<string>();
                    if (nodes[type] == null) { issues.Add("Нет узла " + type); continue; }
                    foreach (var (key,value) in entry.Value["inputs"]!.AsObject())
                    {
                        if (key is not ("ckpt_name" or "unet_name" or "clip_name" or "clip_name1" or "clip_name2" or "vae_name" or "lora_name")) continue;
                        var spec = nodes[type]!["input"]?["required"]?[key] as JsonArray;
                        var files = spec?.FirstOrDefault() as JsonArray ?? spec?.ElementAtOrDefault(1)?["options"] as JsonArray;
                        if (files == null) issues.Add("Нет списка " + type + "." + key);
                        else if (!files.Any(v=>v?.ToString()==value?.ToString())) issues.Add("Нет веса " + value);
                    }
                }
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or System.Text.Json.JsonException or NullReferenceException)
            { issues.Add("Проверьте структуру " + scenario.Template); }
            rows.Add(new { model=model.Name, scenario=scenario.Name, scenario.Template, issues });
        }
        return rows;
    }
}
