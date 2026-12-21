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
            model.Id, model.Name, model.Tags, model.Focus, model.Strength, model.Limitation, supportsReferences = model.Scenarios.Any(s => s.ReferenceNode != null), scenarios = model.Scenarios.Select(s => new { s.Id, s.Name, s.Purpose, s.LanguageTrial, s.Steps, s.Multiple, s.Geometry, maxReferences = s.ReferenceNode == null ? 0 : s.MaxReferences }),
            portfolio = Link($"portfolio/{model.Id}")
        }).ToArray();
    }

    [McpServerTool(Name = "enqueue_generation"), Description("Поставить генерацию изображения в общую очередь ComfyUI и вернуть идентификатор заявки.")]
    public async Task<object> Enqueue(string model, string prompt, Guid? parentId = null,
        bool reuseReferences = false, [Description("Seed десятичной строкой. Пропустите для случайного значения.")] string? seed = null, CancellationToken cancellationToken = default)
    {
        using var os = store.Open();
        var identity = CurrentUser(os);
        var result = await GenerationEndpoints.Enqueue(os, store, identity, model, prompt.Trim(), parentId,
            reuseReferences, [], cancellationToken, seed: seed);
        if (result is IStatusCodeHttpResult { StatusCode: 202 } && result is IValueHttpResult { Value: not null } accepted)
            return new { attempt = accepted.Value, queue = Link("queue") };
        throw new McpException((result as IValueHttpResult)?.Value as string
            ?? "Не удалось поставить задачу в очередь. Проверьте модель, промпт и идентификатор своей попытки.");
    }

    [McpServerTool(Name = "get_generation"), Description("Статус своей генерации, длительность рендера и HTTPS-ссылка на готовый PNG.")]
    public object Status(Guid id)
    {
        using var os = store.Open();
        var identity = CurrentUser(os);
        var job = GenerationEndpoints.Owned(os, id, identity)
            ?? throw new McpException("Попытка не найдена среди ваших генераций.");
        return new
        {
            id = job.Oid,
            job.Model,
            job.Seed, job.ScenarioId, job.Width, job.Height, job.MediaType,
            status = job.Status.ToString(),
            renderSeconds = job.StartedUtc is { } start && job.FinishedUtc is { } finish
                ? (double?)Math.Max(0, (finish - start).TotalSeconds) : null,
            resultUrl = job.Status == GenerationStatus.Completed && job.MediaRemovedUtc == null ? Link($"api/attempts/{job.Oid}/result") : null,
            job.Failure
        };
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
