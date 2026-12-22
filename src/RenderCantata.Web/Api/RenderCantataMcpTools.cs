using ModelContextProtocol.Protocol;
using System.Text.Json;
using System.ComponentModel;
using DevExpress.ExpressApp;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace RenderCantata.Web;

[McpServerToolType]
public sealed class RenderCantataMcpTools(GenerationStore store, GenerationAccess access, IHttpContextAccessor http,
    IConfiguration configuration)
{
    [McpServerTool(Name = "list_models"), Description("Список подключённых моделей ComfyUI и поддержка референсов.")]
    public object Models()
    {
        using var os = store.Open();
        CurrentUser(os);
        return ImageCatalog.Models.Select(model => new
        {
            model.Id, model.Name, model.Tags, model.Focus, model.Strength, model.Limitation, supportsReferences = model.Scenarios.Any(s => s.ReferenceNode != null), scenarios = model.Scenarios.Select(s => new { s.Id, s.Name, s.Purpose, s.LanguageTrial, s.Steps, s.Multiple, s.Geometry, s.Annotation, minReferences = s.ReferenceNode == null ? 0 : Math.Max(1,s.MinReferences), maxReferences = s.ReferenceNode == null ? 0 : s.MaxReferences }),
            portfolio = Link($"portfolio/{model.Id}")
        }).ToArray();
    }

    [McpServerTool(Name = "enqueue_generation"), Description("Создать медиа или изменить изображение. Для правки передайте исходные фото в references и режим scenario из list_models. Предыдущая генерация не нужна.")]
    public async Task<object> Enqueue(string model, string prompt, IProgress<ProgressNotificationValue> progress, Guid? parentId = null,
        bool reuseReferences = false, [Description("Seed десятичной строкой. Пропустите для случайного значения.")] string? seed = null,
        [Description("Идентификатор режима из list_models, например edit или mask.")] string? scenario = null,
        [Description("До 4 фото PNG/JPEG по 10 МиБ. Выберите вложения клиента в порядке использования.")] string[]? references = null,
        [Description("Области для mask или move. x, y от левого верхнего угла, width, height в долях кадра от 0 до 1.")] McpRegion[]? regions = null,
        CancellationToken cancellationToken = default)
    {
        using var os = store.Open();
        var identity = CurrentUser(os);
        if (reuseReferences && (parentId == null || references is { Length: > 0 }))
            throw new McpException("Для reuseReferences укажите parentId и не передавайте новые файлы.");
        if (regions is { Length: > 0 } && (regions.Length > 12 || regions.Any(r => r is null) ||
            ImageCatalog.Models.FirstOrDefault(m => m.Id == model)?.Scenarios.FirstOrDefault(s => s.Id == scenario)?.Annotation is null))
            throw new McpException("Для областей укажите режим с разметкой и до 12 прямоугольников.");
        var settings = new GenerationSettings { Regions = regions?.Select(r => new Region(r.X,r.Y,r.Width,r.Height,r.Label ?? "")).ToArray() ?? [] };
        Report(progress, 0, 2, "Проверка входных данных");
        using var photos = new McpPhotos(references);
        Report(progress, 1, 2, "Сохранение заявки");
        var result = await GenerationEndpoints.Enqueue(os, store, identity, model, prompt.Trim(), parentId,
            reuseReferences, photos.Files, cancellationToken, seed: seed, scenarioId: scenario, settingsJson: settings.Serialize());
        if (result is IStatusCodeHttpResult { StatusCode: 202 } && result is IValueHttpResult { Value: not null } accepted)
        {
            Report(progress, 2, 2, "Заявка принята");
            var snapshot = JsonSerializer.SerializeToElement(accepted.Value, StudioJson.Web);
            return new { id = snapshot.GetProperty("id").GetGuid(), status = "Queued", model,
                scenario = snapshot.GetProperty("scenarioId"), seed = snapshot.GetProperty("seed") };
        }
        throw new McpException((result as IValueHttpResult)?.Value as string
            ?? "Не удалось поставить задачу в очередь. Проверьте модель, промпт и идентификатор своей попытки.");
    }

    [McpServerTool(Name = "get_generation"), Description("Статус своей заявки и готовый результат в виде вложения MCP.")]
    public Task<CallToolResult> Status(Guid id, IProgress<ProgressNotificationValue> progress, CancellationToken cancellationToken)
        => Result(id, 0, progress, cancellationToken);

    [McpServerTool(Name = "wait_generation"), Description("Ждать свою генерацию до 120 секунд. Если ещё выполняется, повторите с тем же id.")]
    public Task<CallToolResult> Wait(Guid id, IProgress<ProgressNotificationValue> progress,
        int timeoutSeconds = 60, CancellationToken cancellationToken = default)
        => timeoutSeconds is >= 1 and <= 120 ? Result(id, timeoutSeconds, progress, cancellationToken)
            : throw new McpException("Время ожидания от 1 до 120 секунд.");

    private static void Report(IProgress<ProgressNotificationValue> progress, int step, int total, string message)
        => progress.Report(new ProgressNotificationValue { Progress = step, Total = total, Message = message });

    private async Task<CallToolResult> Result(Guid id, int seconds, IProgress<ProgressNotificationValue> progress,
        CancellationToken token)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        GenerationStatus? previous = null;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            using (var os = store.Open())
            {
                var identity = CurrentUser(os);
                var job = GenerationEndpoints.Owned(os, id, identity)
                    ?? throw new McpException("Попытка не найдена среди ваших генераций.");
                if (previous != job.Status)
                {
                    previous = job.Status;
                    if (job.Status == GenerationStatus.Queued) Report(progress, 0, 3, "В очереди");
                    if (job.Status == GenerationStatus.Running) Report(progress, 1, 3, "Идёт генерация");
                }
                if (job.Status is GenerationStatus.Completed or GenerationStatus.Failed || timer.Elapsed.TotalSeconds >= seconds)
                {
                    var metadata = new
                    {
                        id, job.Model, job.Seed, job.ScenarioId, job.Width, job.Height, job.MediaType,
                        status = job.Status.ToString(),
                        renderSeconds = job.StartedUtc is { } start && job.FinishedUtc is { } finish
                            ? (double?)Math.Max(0, (finish - start).TotalSeconds) : null,
                        error = job.Status == GenerationStatus.Failed ? "Генерация завершилась ошибкой" : null
                    };
                    var result = new CallToolResult { Content = [new TextContentBlock
                        { Text = JsonSerializer.Serialize(metadata, StudioJson.Web) }] };
                    if (job.Status == GenerationStatus.Completed)
                    {
                        Report(progress, 2, 3, "Чтение результата");
                        result.Content.Add(await McpMedia.ReadAsync(store, job, token));
                        Report(progress, 3, 3, "Готово");
                    }
                    if (job.Status == GenerationStatus.Failed) Report(progress, 3, 3, "Ошибка генерации");
                    return result;
                }
            }
            await Task.Delay(1000, token);
        }
    }

    [McpServerTool(Name = "get_queue"), Description("Сводка общей очереди и последние попытки текущего пользователя.")]
    public object Queue()
    {
        using var os = store.Open();
        var identity = CurrentUser(os);
        var jobs = os.GetObjectsQuery<Attempt>();
        return new
        {
            queued = jobs.Count(job => job.Status == GenerationStatus.Queued),
            running = jobs.Count(job => job.Status == GenerationStatus.Running),
            recent = jobs.Where(job => job.Owner.Oid == identity && !job.Portfolio && job.HistoryDeletedUtc == null).OrderByDescending(job => job.CreatedUtc)
                .Take(20).ToList().Select(job => new { id = job.Oid, job.Model, status = job.Status.ToString() }).ToArray(),
            queue = Link("queue")
        };
    }

    private Guid CurrentUser(IObjectSpace os) =>
        http.HttpContext is { } context && GenerationEndpoints.Principal(context.User, os, access) is { } identity
            ? identity : throw new McpException("Нужна действующая доменная учётная запись RenderCantata.");

    private string Link(string path) => new Uri(new Uri(configuration["PublicUrl"]!), path).AbsoluteUri;
}
