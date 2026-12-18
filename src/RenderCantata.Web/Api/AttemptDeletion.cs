using System.Security.Claims;
using DevExpress.ExpressApp;

namespace RenderCantata.Web;

internal static class AttemptDeletion
{
    internal static HashSet<Guid> Published(IConfiguration config) =>
        config.GetSection("Gallery:Attempts").GetChildren()
            .Select(c=>Guid.TryParse(c.Value,out var id)?id:Guid.Empty).ToHashSet();

    internal static bool Allowed(Attempt job,HashSet<Guid> published) =>
        job.HistoryDeletedUtc==null && job.Status is GenerationStatus.Completed or GenerationStatus.Failed &&
        job.PublishedUtc == null && !published.Contains(job.Oid);

    internal static IResult Delete(Guid id,HttpContext context,GenerationStore store,
        GenerationAccess access,IConfiguration config,ILogger<GenerationStore> log)
    {
        if (context.Request.Headers["X-Comfy-Request"]!="1") return Results.BadRequest();
        lock (store.Media.CleanupLock)
        {
            using var os=store.Open();
            var owner=GenerationEndpoints.Principal(context.User,os,access);
            if (owner==null) return Results.Forbid();
            var job=GenerationEndpoints.Accessible(os,id,owner.Value,access);
            if (job==null) return Results.NotFound();
            if (!Allowed(job,Published(config))) return Results.Conflict();
            return Remove(job,store,os,log);
        }
    }

    internal static IResult Rename(Guid id,[Microsoft.AspNetCore.Mvc.FromBody] string title,HttpContext context,GenerationStore store,GenerationAccess access)
    {
        if(context.Request.Headers["X-Comfy-Request"]!="1" || string.IsNullOrWhiteSpace(title) ||
            title.Length>160 || title.Any(char.IsControl))return Results.BadRequest();
        lock(store.Media.CleanupLock)
        {
            using var os=store.Open();
            var owner=GenerationEndpoints.Principal(context.User,os,access);
            if(owner==null)return Results.Forbid();
            var root=os.GetObjectByKey<Attempt>(id);
            if(root==null || (root.Portfolio?!access.Authorize(os,owner.Value,administrator:true):root.Owner.Oid!=owner) || root.Parent!=null)return Results.NotFound();
            root.ChainTitle=title.Trim();
            os.CommitChanges();
            return Results.NoContent();
        }
    }

    internal static IResult DeleteChain(Guid id,Guid[] ids,HttpContext context,GenerationStore store,
        GenerationAccess access,IConfiguration config,ILogger<GenerationStore> log)
    {
        if(context.Request.Headers["X-Comfy-Request"]!="1" || ids.Length==0)return Results.BadRequest();
        lock(store.Media.CleanupLock)
        {
            using var os=store.Open();
            var owner=GenerationEndpoints.Principal(context.User,os,access);
            if(owner==null)return Results.Forbid();
            var admin=access.Authorize(os,owner.Value,administrator:true);
            var jobs=os.GetObjectsQuery<Attempt>().Where(a=>((!a.Portfolio && a.Owner.Oid==owner.Value)||(admin&&a.Portfolio)) && a.HistoryDeletedUtc==null)
                .ToList().Where(a=>GenerationEndpoints.Chain(a).Oid==id).ToArray();
            if(jobs.Length==0)return Results.NotFound();
            var published=Published(config);
            if(!ids.ToHashSet().SetEquals(jobs.Select(a=>a.Oid)) || jobs.Any(a=>!Allowed(a,published)))
                return Results.Conflict();
            var root=GenerationEndpoints.Chain(jobs[0]);
            foreach(var job in jobs)
            {
                var result=Remove(job,store,os,log);
                if(result is not IStatusCodeHttpResult { StatusCode:204 })return result;
            }
            root.ChainTitle=null;
            os.CommitChanges();
            return Results.NoContent();
        }
    }

    private static IResult Remove(Attempt job,GenerationStore store,IObjectSpace os,ILogger<GenerationStore> log)
    {
            var id=job.Oid;
            var folder=store.Media.Folder(job);
            var names=job.References.Select(r=>r.FileName).Append(job.Result).OfType<string>().ToHashSet();
            if (job.Status==GenerationStatus.Failed) names.Add("result.pending");
            var files=new List<FileInfo>();
            foreach (var name in names)
            {
                if (string.IsNullOrWhiteSpace(name)||Path.GetFileName(name)!=name||name is "." or "..") return Results.Conflict();
                var file=new FileInfo(Path.Combine(folder,name));
                if (file.LinkTarget!=null || file.Exists && file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    return Results.Conflict();
                if (file.Exists)files.Add(file);
            }
            // Keep only the link between branches and the timing record used by the queue.
            job.MediaRemovedUtc??=DateTime.UtcNow;
            os.CommitChanges();
            try
            {
                foreach (var file in files)file.Delete();
                if (Directory.Exists(folder)&&!Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder);
            }
            catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.LogWarning(ex,"Incomplete removal of {Attempt}",id);
                return Results.Problem("Не все файлы удалены. Повторите удаление.",statusCode:500);
            }
            job.HistoryDeletedUtc=DateTime.UtcNow;
            job.Prompt="";
            job.NegativePrompt=job.ParametersJson=job.Seed=job.Result=job.Failure=null;
            foreach(var reference in job.References.ToArray())os.Delete(reference);
            os.CommitChanges();
            log.LogInformation("Deleted attempt {Id} by owner {Owner}",id,job.Owner.Oid);
            return Results.NoContent();
    }
}
