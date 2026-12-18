namespace RenderCantata.Web;

internal static class PortfolioEndpoints
{
    internal static IResult Publish(Guid id, bool visible, HttpContext context, GenerationStore store,
        GenerationAccess access, IConfiguration config)
    {
        if (context.Request.Headers["X-Comfy-Request"] != "1") return Results.BadRequest();
        lock (store.Media.CleanupLock)
        {
            using var os = store.Open();
            var user = GenerationEndpoints.Principal(context.User, os, access);
            if (user == null || !access.Authorize(os,user.Value,administrator:true)) return Results.Forbid();
            var job = os.GetObjectByKey<Attempt>(id);
            if (job == null || (!job.Portfolio && job.Owner.Oid != user.Value)) return Results.NotFound();
            if (!Available(job)) return Results.Conflict();
            if (AttemptDeletion.Published(config).Contains(id))
                job.HiddenFromPortfolio = !visible;
            else
                job.PublishedUtc = visible ? job.PublishedUtc ?? DateTime.UtcNow : null;
            os.CommitChanges();
            return Results.NoContent();
        }
    }

    private static bool Available(Attempt job) => job.Status == GenerationStatus.Completed &&
        job.HistoryDeletedUtc == null && job.MediaRemovedUtc == null &&
        !string.IsNullOrEmpty(job.Result) && Path.GetFileName(job.Result) == job.Result;

    internal static IResult Read(Guid id, HttpContext context, GenerationStore store, GenerationAccess access)
    {
        using var os = store.Open();
        if (GenerationEndpoints.Principal(context.User,os,access) == null) return Results.Forbid();
        var job = os.GetObjectByKey<Attempt>(id);
        if (job?.PublishedUtc == null || !Available(job)) return Results.NotFound();
        context.Response.Headers.CacheControl = "private, no-store";
        var path = Path.Combine(store.Media.Folder(job),job.Result!);
        return File.Exists(path) ? Results.File(path,job.MediaType,enableRangeProcessing:true) : Results.NotFound();
    }
}
