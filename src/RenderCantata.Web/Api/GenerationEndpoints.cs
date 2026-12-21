using System.Security.Claims;
using DevExpress.ExpressApp;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using Microsoft.AspNetCore.Mvc;

namespace RenderCantata.Web;

public static class GenerationEndpoints
{
    internal const int MaxReferences = 4;
    internal const int MaxReferenceSize = 10 * 1024 * 1024;
    private static readonly string[] Models = ImageCatalog.Models.Select(model => model.Id).ToArray();

    public static void MapGenerationEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api");
#if !STANDALONE
        api.RequireAuthorization();
#endif
#if STUDIO_TRANSLATION
        api.MapPost("/translate", TranslationEndpoint.Translate);
#endif
        api.MapPut("/portfolio/{id:guid}", PortfolioEndpoints.Publish);
        api.MapGet("/portfolio/{id:guid}", PortfolioEndpoints.Read);
        api.MapGet("/models", () => Models);
        api.MapGet("/diagnostics", async (ClaimsPrincipal principal, GenerationStore store, GenerationAccess access,
            IHttpClientFactory clients, CancellationToken cancellation) =>
        {
            using (var os = store.Open())
                if (Principal(principal,os,access) is null) return Results.Forbid();
            return Results.Ok(await WorkflowDiagnostics.Inspect(clients,cancellation));
        });
        api.MapGet("/queue", (ClaimsPrincipal principal, GenerationStore store, GenerationAccess access, IConfiguration config) =>
        {
            using var os = store.Open();
            var identity = Principal(principal, os, access);
            if (identity is null) return Results.Forbid();
            var query = os.GetObjectsQuery<Attempt>();
            var active = query.Where(attempt => attempt.Status == GenerationStatus.Queued || attempt.Status == GenerationStatus.Running)
                .OrderByDescending(attempt => attempt.Status).ThenBy(attempt => attempt.CreatedUtc).ToList();
            var completed = query.Where(attempt => attempt.Status == GenerationStatus.Completed || attempt.Status == GenerationStatus.Failed)
                .OrderByDescending(attempt => attempt.CreatedUtc).Take(200).ToList();
            var models = ImageCatalog.Definitions.ToDictionary(model => model.Id);
            var examples = new Dictionary<Guid, string>();
            foreach (var model in models.Keys)
                if (Guid.TryParse(config[$"Gallery:Attempts:{model}"], out var id))
                    examples[id] = model;
            return Results.Ok(active.Concat(completed).Select(attempt =>
            {
                var own = !attempt.Portfolio && attempt.Owner.Oid == identity;
                var result = attempt.Status == GenerationStatus.Completed && attempt.MediaRemovedUtc == null
                    ? own ? $"/api/attempts/{attempt.Oid}/result"
                        : examples.TryGetValue(attempt.Oid, out var example) ? $"/api/examples/{example}" : null
                    : null;
                return new
                {
                    id = attempt.Oid,
                    attempt.MediaType, attempt.Width, attempt.Height, attempt.ScenarioId,
                    ratio = MediaInfo.Ratio(attempt.Width,attempt.Height),
                    model = models.GetValueOrDefault(attempt.Model)?.Name ?? attempt.Model,
                    status = attempt.Status.ToString(),
                    queuedUtc = DateTime.SpecifyKind(attempt.CreatedUtc, DateTimeKind.Utc),
                    startedUtc = attempt.StartedUtc is { } start ? (DateTime?)DateTime.SpecifyKind(start, DateTimeKind.Utc) : null,
                    finishedUtc = attempt.FinishedUtc is { } end ? (DateTime?)DateTime.SpecifyKind(end, DateTimeKind.Utc) : null,
                    waitSeconds = attempt.StartedUtc is { } started ? (double?)Math.Max(0, (started - attempt.CreatedUtc).TotalSeconds) : null,
                    renderSeconds = attempt.StartedUtc is { } from && attempt.FinishedUtc is { } to
                        ? (double?)Math.Max(0, (to - from).TotalSeconds) : null,
                    resultUrl = result, fileName = result==null ? null : attempt.Result,
                    failure = own ? attempt.Failure : null
                };
            }).ToArray());
        });
        api.MapGet("/examples/{model}", (string model, HttpContext context, GenerationStore store, GenerationAccess access, IConfiguration config) =>
        {
            using var os = store.Open();
            if (Principal(context.User, os, access) is null) return Results.StatusCode(403);
            if (!Models.Contains(model) || !Guid.TryParse(config[$"Gallery:Attempts:{model}"], out var id))
                return Results.NotFound();
            var attempt = os.GetObjectByKey<Attempt>(id);
            if (attempt is null || attempt.Status != GenerationStatus.Completed || attempt.Model != model ||
                attempt.Prompt != ImageCatalog.GalleryPrompt || attempt.References.Count != 0)
                return Results.NotFound();
            if (attempt.MediaRemovedUtc != null || string.IsNullOrEmpty(attempt.Result) || Path.GetFileName(attempt.Result)!=attempt.Result)
                return Results.NotFound();
            var path = Path.Combine(store.Media.Folder(attempt), attempt.Result);
            if (!File.Exists(path)) return Results.NotFound();
            context.Response.Headers.CacheControl = "private, no-store";
            return Results.File(path, "image/png");
        });
#if !STANDALONE
        api.MapGet("/users", (ClaimsPrincipal principal, GenerationStore store, GenerationAccess access) =>
        {
            using var os = store.Open();
            var id = access.Identify(principal);
            if (id is null || !access.Authorize(os, id.Value, administrator: true)) return Results.StatusCode(403);
            return Results.Ok(os.GetObjectsQuery<DomainUser>().OrderBy(user => user.UserName).ToList()
                .Select(user => new { id = user.Oid, login = user.UserName, user.DisplayName,
                    administrator = user.Roles.Any(role => role.IsAdministrative), active = user.IsActive }).ToArray());
        });
        api.MapPut("/users/{id:guid}", (Guid id, UpdateUser update, HttpContext context, GenerationStore store,
            GenerationAccess access, IConfiguration config) =>
        {
            if (context.Request.Headers["X-Comfy-Request"] != "1") return Results.BadRequest();
            using var os = store.Open();
            var current = access.Identify(context.User);
            if (current is null || !access.Authorize(os, current.Value, administrator: true)) return Results.StatusCode(403);
            var user = os.GetObjectByKey<DomainUser>(id);
            if (user is null) return Results.NotFound();
            if (user.Sid == access.OwnerSid && (!update.Active || !update.Administrator))
                return Results.BadRequest("Владелец должен сохранить доступ администратора.");
            var name = update.DisplayName?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > 256) return Results.BadRequest("Укажите имя до 256 символов.");
            var role = os.GetObjectsQuery<PermissionPolicyRole>().Single(item => item.IsAdministrative == update.Administrator);
            user.DisplayName = name;
            user.IsActive = update.Active;
            foreach (var assigned in user.Roles.ToArray()) user.Roles.Remove(assigned);
            user.Roles.Add(role);
            os.CommitChanges();
            return Results.NoContent();
        });
#endif
        api.MapPost("/chains/{id:guid}/rename", AttemptDeletion.Rename);
        api.MapPost("/chains/{id:guid}/delete", AttemptDeletion.DeleteChain);
        api.MapDelete("/attempts/{id:guid}", AttemptDeletion.Delete);
        api.MapGet("/attempts", (bool? full, bool? portfolio, ClaimsPrincipal principal, GenerationStore store, GenerationAccess access, IConfiguration config) =>
        {
            using var os = store.Open();
            var identity = Principal(principal, os, access);
            if (identity is null) return Results.Forbid();
            var published = AttemptDeletion.Published(config);
            var admin=access.Authorize(os,identity.Value,administrator:true);
            var shared=portfolio==true;
            if(shared&&!access.Authorize(os,identity.Value,administrator:true))return Results.Forbid();
            var mine = os.GetObjectsQuery<Attempt>().Where(a => a.Portfolio==shared && (shared || a.Owner.Oid == identity.Value) && a.HistoryDeletedUtc == null)
                .OrderByDescending(a => a.CreatedUtc);
            return Results.Ok((full == true ? mine : mine.Take(200)).ToList().Select(a=>Snapshot(a,published,admin)).ToArray());
        });
        api.MapGet("/attempts/{id:guid}", (Guid id, ClaimsPrincipal principal, GenerationStore store, GenerationAccess access) =>
        {
            using var os = store.Open();
            var identity = Principal(principal, os, access);
            if (identity is null) return Results.Forbid();
            var attempt = Accessible(os,id,identity.Value,access);
            return attempt is null ? Results.NotFound() : Results.Ok(Snapshot(attempt));
        });
        api.MapGet("/attempts/{id:guid}/references/{position:int}", (Guid id, int position, HttpContext context, GenerationStore store, GenerationAccess access) =>
        {
            using var os = store.Open();
            var identity = Principal(context.User, os, access);
            if (identity is null) return Results.Forbid();
            var attempt = Accessible(os,id,identity.Value,access);
            if (attempt is null || attempt.MediaRemovedUtc != null) return Results.NotFound();
            var reference = attempt.References.SingleOrDefault(r => r.Position == position);
            if (reference is null) return Results.NotFound();
            var path = Path.Combine(store.Media.Folder(attempt), reference.FileName);
            context.Response.Headers.CacheControl = "private, no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return File.Exists(path) ? Results.File(path, Path.GetExtension(path) == ".png" ? "image/png" : "image/jpeg") : Results.NotFound();
        });
        api.MapGet("/attempts/{id:guid}/result", (Guid id, ClaimsPrincipal principal, GenerationStore store, GenerationAccess access) =>
        {
            using var os = store.Open();
            var identity = Principal(principal, os, access);
            if (identity is null) return Results.Forbid();
            var attempt = Accessible(os,id,identity.Value,access);
            if (attempt?.Status != GenerationStatus.Completed || attempt.MediaRemovedUtc != null || string.IsNullOrEmpty(attempt.Result) ||
                Path.GetFileName(attempt.Result) != attempt.Result) return Results.NotFound();
            var path = Path.Combine(store.Media.Folder(attempt), attempt.Result);
            return File.Exists(path) ? Results.File(path, attempt.MediaType ?? "application/octet-stream", enableRangeProcessing:true) : Results.NotFound();
        });
        api.MapPost("/attempts", Create).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute((MaxReferences + 1L) * MaxReferenceSize));
    }

    private static async Task<IResult> Create(HttpRequest request, ClaimsPrincipal principal, GenerationStore store,
        GenerationAccess access, CancellationToken cancellation)
    {
        // Browsers cannot send this header from a different origin without an allowed CORS preflight.
        if (request.Headers["X-Comfy-Request"] != "1" || !request.HasFormContentType)
            return Results.BadRequest("Требуется multipart-запрос с заголовком X-Comfy-Request.");
        using var os = store.Open();
        var identity = Principal(principal, os, access);
        if (identity is null) return Results.Forbid();

        var form = await request.ReadFormAsync(cancellation);
        var portfolio=form["portfolio"]=="true";
        if(portfolio&&!access.Authorize(os,identity.Value,administrator:true))return Results.Forbid();
        var model = form["model"].ToString();
        var prompt = form["prompt"].ToString().Trim();
        var parentValue = form["parentId"].ToString();
        Guid? parentId = null;
        if (!string.IsNullOrWhiteSpace(parentValue))
        {
            if (!Guid.TryParse(parentValue, out var id)) return Results.BadRequest("Некорректный идентификатор попытки.");
            parentId = id;
        }
        var keepReferences = !string.Equals(form["reuseReferences"], "false", StringComparison.OrdinalIgnoreCase);
        return await Enqueue(os, store, identity.Value, model, prompt, parentId, keepReferences, form.Files.ToArray(), cancellation, form["negativePrompt"].ToString().Trim(), form["seed"].ToString(), form["scenario"].ToString(), form["settings"].ToString(),portfolio);
    }

    internal static async Task<IResult> Enqueue(IObjectSpace os, GenerationStore store, Guid identity,
        string model, string prompt, Guid? parentId, bool keepReferences, IReadOnlyList<IFormFile> files, CancellationToken cancellation, string negativePrompt = "", string? seed = null, string? scenarioId = null, string? settingsJson = null,bool portfolio=false)
    {
        if (!Models.Contains(model, StringComparer.Ordinal) || prompt.Length is < 1 or > 12000)
            return Results.BadRequest("Укажите поддерживаемую модель и промпт до 12000 символов.");

        if (negativePrompt.Length > 12000)
            return Results.BadRequest("Проверьте поддержку негативного промпта и ограничение в 12000 символов.");

        if (string.IsNullOrEmpty(seed))
            seed = Random.Shared.NextInt64(10_000_000_000L).ToString(System.Globalization.CultureInfo.InvariantCulture);
        else if (seed.Length > 20 || !ulong.TryParse(seed, System.Globalization.NumberStyles.None,
                     System.Globalization.CultureInfo.InvariantCulture, out var manualSeed))
            return Results.BadRequest("Seed должен быть целым числом от 0 до 18446744073709551615.");
        else
            seed = manualSeed.ToString(System.Globalization.CultureInfo.InvariantCulture);

        Attempt? parent = null;
        if (parentId is { } id)
        {
            parent = portfolio ? os.FirstOrDefault<Attempt>(a=>a.Oid==id && a.Portfolio && a.HistoryDeletedUtc==null) : Owned(os, id, identity);
            if (parent is null) return Results.NotFound();
            if (parent.MediaRemovedUtc != null && keepReferences && parent.References.Count > 0) return Results.BadRequest("Исходники удалены.");
        }

        if (files.Count > MaxReferences || files.Any(f => f.Length is <= 0 or > MaxReferenceSize))
            return Results.BadRequest("Допускается до четырёх референсов по 10 МБ.");
        var referenceCount = files.Count > 0 ? files.Count : keepReferences ? parent?.References.Count ?? 0 : 0;
        var definition = ImageCatalog.Models.Single(m => m.Id == model);
        var scenario = definition.Resolve(scenarioId, referenceCount);
        if (scenario == null || referenceCount < scenario.MinReferences || referenceCount > Math.Min(MaxReferences, scenario.MaxReferences) || negativePrompt.Length > 0 && scenario.Negative == null)
            return Results.BadRequest("Проверьте режим, референсы и поддержку негативного промпта.");
        if (!File.Exists(Path.Combine(ImageCatalog.WorkflowRoot, scenario.Template)))
            return Results.BadRequest("Отсутствует файл сценария.");
        GenerationSettings settings;
        try { settings = GenerationSettings.Parse(settingsJson); }
        catch (System.Text.Json.JsonException) { return Results.BadRequest("Неверный JSON параметров."); }
        if (!settings.Valid(scenario.Geometry=="reference" || scenario.Geometry=="fixed" ? 16 : scenario.Multiple) ||
            scenario.Annotation=="mask" && settings.Regions.Length==0 ||
            scenario.Annotation=="move" && settings.Regions.Length!=2 ||
            scenario.Annotation=="layout" && (settings.Regions.Length==0 || settings.Regions.Any(r=>string.IsNullOrWhiteSpace(r.Label))) ||
            scenario.LyricsField!=null && string.IsNullOrWhiteSpace(settings.Lyrics) ||
            settings.Regions.Length>0 && referenceCount==0 && scenario.Annotation!="layout")
            return Results.BadRequest("Проверьте размер, шаги и разметку.");
        var attempt = os.CreateObject<Attempt>();
        attempt.Owner = os.GetObjectByKey<DomainUser>(identity);
        attempt.Portfolio=portfolio;
        attempt.Parent = parent;
        attempt.Model = model;
        attempt.ScenarioId = scenario.Id;
        attempt.ScenarioVersion = scenario.Version;
        attempt.MediaType = definition.MediaType;
        attempt.ParametersJson = settings.Serialize();
        attempt.Prompt = prompt;
        attempt.NegativePrompt = negativePrompt;
        attempt.Seed = seed;
        attempt.CreatedUtc = DateTime.UtcNow;
        attempt.Status = GenerationStatus.Queued;
        var location = store.Media.Allocate(attempt);

        try
        {
            if (files.Count > 0)
            {
                foreach (var file in files)
                {
                    await using var input = file.OpenReadStream();
                    var prefix = new byte[8];
                    if (file.Length < prefix.Length) throw new InvalidDataException();
                    await input.ReadExactlyAsync(prefix, cancellation);
                    var extension = prefix.AsSpan().SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) ? ".png"
                        : prefix[0] == 255 && prefix[1] == 216 && prefix[2] == 255 ? ".jpg" : throw new InvalidDataException();
                    var fileName = AddReference(os, attempt, extension);
                    await using var output = File.Open(Path.Combine(location, fileName), FileMode.CreateNew);
                    await output.WriteAsync(prefix, cancellation);
                    await input.CopyToAsync(output, cancellation);
                }
            }
            else if (keepReferences && parent is not null)
            {
                foreach (var reference in parent.References.OrderBy(r => r.Position))
                {
                    var fileName = AddReference(os, attempt, Path.GetExtension(reference.FileName));
                    File.Copy(Path.Combine(store.Media.Folder(parent), reference.FileName),
                        Path.Combine(location, fileName));
                }
            }
            os.CommitChanges();
            return Results.Accepted($"/api/attempts/{attempt.Oid}", Snapshot(attempt));
        }
        catch (InvalidDataException)
        {
            CleanUncommitted(location);
            return Results.BadRequest("Референсы должны быть в формате PNG или JPEG.");
        }
        catch
        {
            CleanUncommitted(location);
            throw;
        }
    }

    private static void CleanUncommitted(string location)
    {
        if (!Directory.Exists(location)) return;
        foreach (var file in Directory.EnumerateFiles(location)) File.Delete(file);
        Directory.Delete(location);
    }

    private static string AddReference(IObjectSpace os, Attempt attempt, string extension)
    {
        var position = attempt.References.Count;
        var reference = os.CreateObject<AttemptReference>();
        reference.Position = position;
        reference.FileName = $"reference-{position + 1}{extension}";
        reference.Attempt = attempt;
        return reference.FileName;
    }

    internal static Guid? Principal(ClaimsPrincipal principal, IObjectSpace os, GenerationAccess access)
    {
        var id = access.Identify(principal);
        return id is { } value && access.Authorize(os, value) ? value : null;
    }

    internal static Attempt? Accessible(IObjectSpace os,Guid id,Guid user,GenerationAccess access)
    {
        var job=os.GetObjectByKey<Attempt>(id);
        if(job==null||job.HistoryDeletedUtc!=null)return null;
        return (job.Portfolio?access.Authorize(os,user,administrator:true):job.Owner.Oid==user)?job:null;
    }

    internal static Attempt? Owned(IObjectSpace os, Guid id, Guid user) =>
        os.FirstOrDefault<Attempt>(a => a.Oid == id && !a.Portfolio && a.Owner.Oid == user && a.HistoryDeletedUtc == null);

    internal static Attempt Chain(Attempt job)
    {
        while(job.Parent is { } parent)job=parent;
        return job;
    }

    internal static object Snapshot(Attempt attempt, HashSet<Guid>? published=null,bool admin=false) => new
    {
        id = attempt.Oid,
        parentId = attempt.Parent?.HistoryDeletedUtc==null ? attempt.Parent?.Oid : null,
        chainId = Chain(attempt).Oid, chainTitle = Chain(attempt).ChainTitle,
        canPublish = admin,
        published = attempt.PublishedUtc != null || (!attempt.HiddenFromPortfolio && published?.Contains(attempt.Oid)==true),
        canDelete = published!=null && AttemptDeletion.Allowed(attempt,published),
        attempt.Model,
        attempt.ScenarioId, attempt.ScenarioVersion, attempt.MediaType, attempt.Width, attempt.Height,
        ratio = MediaInfo.Ratio(attempt.Width,attempt.Height),
        settings = GenerationSettings.Parse(attempt.ParametersJson),
        attempt.Prompt,
        attempt.Seed,
        negativePrompt = attempt.NegativePrompt ?? "",
        attempt.CreatedUtc,
        status = attempt.Status.ToString(),
        attempt.MediaRemovedUtc,
        references = attempt.MediaRemovedUtc == null ? attempt.References.Count : 0,
        fileName = attempt.MediaRemovedUtc==null ? attempt.Result : null,
        resultUrl = attempt.Status == GenerationStatus.Completed && attempt.MediaRemovedUtc == null ? $"/api/attempts/{attempt.Oid}/result" : null,
        attempt.Failure
    };
}
