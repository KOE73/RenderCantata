using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using DevExpress.ExpressApp;

namespace RenderCantata.Web;

public sealed class WorkflowWorker(GenerationStore store, IHostEnvironment environment, IHttpClientFactory http, ILogger<WorkflowWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));
        var unloaded = false;
        var restoredTimings = false;
        var lastActivity = DateTime.UtcNow;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var client = http.CreateClient("ComfyUI");
                using var os = store.Open();
                if (!restoredTimings)
                {
                    await RestoreRecentTimings(client, os, stoppingToken);
                    restoredTimings = true;
                }
                var job = os.GetObjectsQuery<Attempt>().Where(a => a.Status == GenerationStatus.Running ||
                    a.Status == GenerationStatus.Queued).OrderBy(a => a.CreatedUtc).FirstOrDefault();
                if (job is null)
                {
                    if (!unloaded && DateTime.UtcNow - lastActivity >= TimeSpan.FromMinutes(3))
                    {
                        var queue = await client.GetFromJsonAsync<JsonObject>("queue", stoppingToken);
                        if (queue?["queue_running"] is JsonArray { Count: 0 } && queue["queue_pending"] is JsonArray { Count: 0 })
                        {
                            using var response = await client.PostAsJsonAsync("free", new { unload_models = true, free_memory = true }, StudioJson.Web, stoppingToken);
                            unloaded = response.IsSuccessStatusCode;
                        }
                    }
                    continue;
                }

                unloaded = false;
                lastActivity = DateTime.UtcNow;
                if (job.Status == GenerationStatus.Queued)
                    await Submit(client, os, job, stoppingToken);
                else
                    await Collect(client, os, job, stoppingToken);
            }
            catch (HttpRequestException error)
            {
                logger.LogDebug(error, "ComfyUI недоступен, очередь сохранена.");
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogError(error, "Ошибка обработки очереди.");
            }
        }
    }

    private async Task Submit(HttpClient client, IObjectSpace os, Attempt job, CancellationToken cancellation)
    {
        JsonObject graph;
        try
        {
            var model = ImageCatalog.Models.Single(entry => entry.Id == job.Model);
            var refs = job.References.OrderBy(r => r.Position).ToArray();
            var scenario = model.Resolve(job.ScenarioId, refs.Length);
            if (scenario == null || scenario.Version != job.ScenarioVersion)
                throw new InvalidOperationException("Недоступна версия сценария.");
            var settings = GenerationSettings.Parse(job.ParametersJson);
            var template = Path.Combine(environment.ContentRootPath, "Workflows", scenario.Template);
            graph = JsonNode.Parse(await File.ReadAllTextAsync(template, cancellation))!.AsObject();
            if (settings.Steps.TryGetValue(model.Id + "/" + scenario.Id, out var steps))
                graph[scenario.StepsNode]!["inputs"]!["steps"] = steps;
            var width = settings.Width;
            var height = settings.Height;
            if (scenario.Id == "snapback" && OperatingSystem.IsWindowsVersionAtLeast(6,1))
            {
                using var original = System.Drawing.Image.FromFile(Path.Combine(store.Media.Folder(job),refs[0].FileName));
                width = original.Width / 32 * 32;
                height = original.Height / 32 * 32;
                if (width is <256 or >2048 || height is <256 or >2048)
                    throw new InvalidOperationException("Snapback требует фото со сторонами 256–2048 px.");
            }
            foreach (var nodeId in scenario.SizeNodes)
            {
                var size = graph[nodeId]!["inputs"]!;
                var factor = scenario.Geometry == "half" ? 2 : 1;
                size["width"] = width / factor;
                size["height"] = height / factor;
            }
            var noises = graph.Select(pair => pair.Value!["inputs"]!.AsObject())
                .Where(inputs => inputs.ContainsKey("seed") || inputs.ContainsKey("noise_seed")).ToArray();
            if(noises.Length==0)throw new InvalidOperationException("Нет узла seed.");
            if (!ulong.TryParse(job.Seed, out var seed))
                throw new InvalidOperationException("У задания отсутствует seed.");
            foreach(var noise in noises)noise[noise.ContainsKey("noise_seed") ? "noise_seed" : "seed"] = seed;
            var regions = scenario.Annotation == "outline" ? settings.Regions : [];
            var prompt = scenario.Prefix + job.Prompt;
            if (regions.Length > 0)
                prompt += "\nApply these changes to the numbered red boxes of image 1. Remove all red annotations in the result.\n" +
                    string.Join("\n", regions.Select((r,i) => $"{i+1}. {r.Label}"));
            if (scenario.Annotation == "mask")
            {
                graph["40"]!["inputs"]!["image"] = await Upload(client,job,refs[0].FileName,settings.Regions,cancellation,true);
                prompt += "\n" + string.Join("\n",settings.Regions.Where(r=>r.Label.Length>0).Select(r=>
                    FormattableString.Invariant($"Area at {r.X:P0}, {r.Y:P0} from top left, size {r.Width:P0} x {r.Height:P0}: {r.Label}")));
            }
            var text = graph[scenario.PromptNode]!["inputs"]!.AsObject();
            text[scenario.PromptField ?? (text.ContainsKey("prompt") ? "prompt" : "text")] = prompt;
            if (scenario.LyricsField is string lyrics) text[lyrics] = settings.Lyrics;
            if (!string.IsNullOrWhiteSpace(job.NegativePrompt))
            {
                switch (scenario.Negative)
                {
                    case "encoded":
                        text["negative_prompt"] = job.NegativePrompt;
                        // CFG 1 skips the unconditional branch in these workflows.
                        graph["7"]!["inputs"]!["cfg"] = 2.0;
                        break;
                    case "text":
                        var negative = graph["6"]!["inputs"]!.AsObject();
                        negative[negative.ContainsKey("prompt") ? "prompt" : "text"] = job.NegativePrompt;
                        break;
                    case "clone":
                        // Replace ZeroOut only when there is negative text to encode.
                        graph["8"] = graph["5"]!.DeepClone();
                        graph["8"]!["inputs"]!["text"] = job.NegativePrompt;
                        break;
                    default:
                        throw new InvalidOperationException("Модель не поддерживает негативный промпт.");
                }
            }
            if (scenario.Caption == "ideogram")
                text["text"] = new JsonObject { ["aspect_ratio"] = MediaInfo.Ratio(settings.Width,settings.Height),
                    ["high_level_description"] = prompt }.ToJsonString(StudioJson.Model);
            if (scenario.Caption == "instruction")
                text["text"] = System.Text.Json.JsonSerializer.Serialize(new {
                    target_canvas = MediaInfo.Ratio(width,height),
                    instruction_caption = new {
                        high_level_instruction = prompt,
                        content_change_instructions = new[]{new { type="edit",desc=prompt }},
                        content_that_stay_the_same = Array.Empty<string>(),
                        style_change_instructions = Array.Empty<string>(),
                        style_that_stay_the_same = Array.Empty<string>()
                    }
                }, StudioJson.Model);
            if (scenario.Caption == "layout")
                text["text"] = System.Text.Json.JsonSerializer.Serialize(new {
                    summary = new { caption = prompt }, bbox_coord_space="abs_centralized", bbox_format="yxyx",
                    items = settings.Regions.Select(r => {
                        var label = r.Label.Trim();
                        var letters = label.StartsWith('"') && label.EndsWith('"');
                        return new {label=letters?"text":"object",caption=label,text=letters?label.Trim('"'):"",
                            bbox=new[]{Math.Floor(r.Y*height)-height/2,Math.Floor(r.X*width)-width/2,
                                Math.Ceiling((r.Y+r.Height)*height)-height/2,Math.Ceiling((r.X+r.Width)*width)-width/2}};
                    })
                }, StudioJson.Model);
            if (scenario.Annotation=="move")
            {
                static string Box(Region r) => $"[{Math.Round(1000*r.X)}, {Math.Round(1000*r.Y)}, {Math.Round(1000*(r.X+r.Width))}, {Math.Round(1000*(r.Y+r.Height))}]";
                text[scenario.PromptField ?? (text.ContainsKey("prompt") ? "prompt" : "text")] =
                    $"In <ref_image_1>, move the object from {Box(settings.Regions[0])} to {Box(settings.Regions[1])}. {prompt}";
            }
            var input = scenario.ReferenceNode is { } node ? graph[node]!["inputs"]!.AsObject() : null;
            for (var index = 0; index < refs.Length; index++)
            {
                var item = refs[index];
                var id = (30 + index).ToString(System.Globalization.CultureInfo.InvariantCulture);
                var remote = await Upload(client, job, item.FileName, index == 0 ? regions : [], cancellation);
                graph[id] = new JsonObject
                {
                    ["class_type"] = "LoadImage",
                    ["inputs"] = new JsonObject { ["image"] = remote }
                };
                if (index == 0 && scenario.FirstImageNode is string scale)
                {
                    graph[scale]!["inputs"]!["image"] = new JsonArray(id, 0);
                    id = scale;
                }
                if(index==1 && scenario.SecondReferenceNode is string second)
                    input=graph[second]!["inputs"]!.AsObject();
                input![scenario.DirectInput ?? $"images.{scenario.ReferencePrefix}{index + scenario.FirstReference}"] = new JsonArray(id, 0);
            }

            graph[scenario.OutputNode]!["inputs"]!["filename_prefix"] = "RenderCantata/" + job.Oid.ToString("N");
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or ArgumentException or System.Text.Json.JsonException)
        {
            Fail(os, job, "Не удалось подготовить workflow или референсы.");
            logger.LogError(error, "Workflow {AttemptId}", job.Oid);
            return;
        }

        using var response = await client.PostAsJsonAsync("prompt", new { prompt = graph }, StudioJson.Model, cancellation);
        if (!response.IsSuccessStatusCode)
        {
            if ((int)response.StatusCode >= 500) return;
            logger.LogWarning("ComfyUI rejected {AttemptId}: {Details}", job.Oid,
                await response.Content.ReadAsStringAsync(cancellation));
            Fail(os, job, "ComfyUI отклонил workflow. Подробности в журнале сервера.");
            return;
        }
        var body = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken: cancellation);
        var promptId = body?["prompt_id"]?.GetValue<string>();
        if (!Guid.TryParse(promptId, out _))
            throw new InvalidOperationException("ComfyUI не вернул идентификатор задания.");
        job.ComfyPromptId = promptId;
        job.StartedUtc = DateTime.UtcNow;
        job.Status = GenerationStatus.Running;
        os.CommitChanges();
    }

    private async Task<string> Upload(HttpClient client, Attempt job, string fileName, Region[] regions, CancellationToken cancellation, bool mask=false)
    {
        var path = Path.Combine(store.Media.Folder(job), fileName);
        using var form = new MultipartFormDataContent();
        await using Stream stream = regions.Length == 0 ? File.OpenRead(path) :
            OperatingSystem.IsWindows() ? (mask ? ReferenceMarkup.Mask(path,regions) : ReferenceMarkup.Render(path, regions)) :
                throw new InvalidOperationException("Разметка требует Windows.");
        if (regions.Length > 0) fileName = "annotated.png";
        form.Add(new StreamContent(stream), "image", fileName);
        form.Add(new StringContent("RenderCantata/" + job.Oid.ToString("N"), Encoding.UTF8), "subfolder");
        form.Add(new StringContent("true"), "overwrite");
        using var response = await client.PostAsync("upload/image", form, cancellation);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken: cancellation)
            ?? throw new InvalidOperationException("ComfyUI не вернул имя референса.");
        return body["subfolder"]!.GetValue<string>() + "/" + body["name"]!.GetValue<string>();
    }

    private async Task Collect(HttpClient client, IObjectSpace os, Attempt job, CancellationToken cancellation)
    {
        if (!Guid.TryParse(job.ComfyPromptId, out var promptId))
        {
            Fail(os, job, "У отсутствующего задания ComfyUI нельзя получить результат.");
            return;
        }
        var history = await client.GetFromJsonAsync<JsonObject>("history/" + promptId, cancellation);
        var item = history?[promptId.ToString()];
        if (item is null) return;
        ReadTimings(job, item);
        if (item["status"]?["status_str"]?.GetValue<string>() != "success")
        {
            Fail(os, job, "ComfyUI завершил генерацию с ошибкой.");
            return;
        }
        var scenario=ImageCatalog.Models.Single(m=>m.Id==job.Model).Scenarios.Single(x=>x.Id==job.ScenarioId);
        var outputKey=job.MediaType?.StartsWith("audio/")==true ? "audio" : "images";
        var image = item["outputs"]?[scenario.OutputNode]?[outputKey] is JsonArray { Count: > 0 } images ? images[0] : null;
        if (image is null)
        {
            Fail(os, job, "ComfyUI не вернул медиафайл.");
            return;
        }
        var query = string.Join("&", new[] { "filename", "subfolder", "type" }
            .Select(key => key + "=" + Uri.EscapeDataString(image[key]?.GetValue<string>() ?? "")));
        var folder = store.Media.Folder(job);
        var temp = Path.Combine(folder, "result.pending");
        using var response = await client.GetAsync("view?" + query, HttpCompletionOption.ResponseHeadersRead, cancellation);
        response.EnsureSuccessStatusCode();
        await using (var output = File.Create(temp))
            await response.Content.CopyToAsync(output, cancellation);
        try { await MediaResult.Inspect(job,temp,cancellation); }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
        {
            Fail(os,job,"Формат результата не соответствует выбранному режиму.");
            return;
        }
        var resultName = MediaStorage.ResultName(job);
        File.Move(temp, Path.Combine(folder, resultName));
        job.Result = resultName;
        job.FinishedUtc ??= DateTime.UtcNow;
        job.Status = GenerationStatus.Completed;
        os.CommitChanges();
    }

    private static async Task RestoreRecentTimings(HttpClient client, IObjectSpace os, CancellationToken token)
    {
        var attempts = os.GetObjectsQuery<Attempt>().Where(attempt => attempt.FinishedUtc == null &&
                attempt.ComfyPromptId != null && (attempt.Status == GenerationStatus.Completed || attempt.Status == GenerationStatus.Failed))
            .OrderByDescending(attempt => attempt.CreatedUtc).Take(200).ToList();
        if (attempts.Count == 0) return;
        var history = await client.GetFromJsonAsync<JsonObject>("history?max_items=200", token);
        foreach (var attempt in attempts)
            if (history?[attempt.ComfyPromptId!] is { } item)
                ReadTimings(attempt, item);
        os.CommitChanges();
    }

    private static void ReadTimings(Attempt job, JsonNode item)
    {
        if (item["status"]?["messages"] is not JsonArray messages) return;
        foreach (var message in messages.OfType<JsonArray>())
        {
            if (message.Count < 2 || message[0] is not JsonValue kind ||
                message[1]?["timestamp"] is not JsonValue stamp || !stamp.TryGetValue<long>(out var milliseconds))
                continue;
            var time = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
            switch (kind.GetValue<string>())
            {
                case "execution_start": job.StartedUtc = time; break;
                case "execution_success":
                case "execution_error":
                case "execution_interrupted": job.FinishedUtc = time; break;
            }
        }
    }

    private static void Fail(IObjectSpace os, Attempt job, string message)
    {
        job.Failure = message;
        job.FinishedUtc ??= DateTime.UtcNow;
        job.Status = GenerationStatus.Failed;
        os.CommitChanges();
    }
}
