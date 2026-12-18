using System.Security.Cryptography;
using System.Text;
using DevExpress.ExpressApp;

namespace RenderCantata.Web;

internal static class StorageEndpoints
{
    public static void MapStorageEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/storage");
#if !STANDALONE
        api.RequireAuthorization();
#endif
        api.MapGet("", (HttpContext ctx, GenerationStore store, GenerationAccess access, IConfiguration config) =>
        {
            using var os = store.Open();
            if (!Admin(ctx,os,access)) return Results.StatusCode(403);
            ctx.Response.Headers.CacheControl = "no-store";
            var users = os.GetObjectsQuery<DomainUser>().ToList().Select(user =>
            {
                var rows = Scan(os,store,user.Oid,config);
                return new { id=user.Oid, login=user.UserName, folder=user.MediaFolder, rows,
                    bytes=rows.Sum(r=>r.Bytes), canFree=rows.Sum(r=>r.CanFree),
                    count=rows.Sum(r=>r.Files.Count), version=Version(rows) };
            }).OrderByDescending(x=>x.bytes).ToArray();
            return Results.Ok(new { root=store.Media.Root, viewerId=access.Identify(ctx.User), users,
                input=store.Media.Local ? null : Backend(config["Storage:BackendInput"]),
                output=store.Media.Local ? null : Backend(config["Storage:BackendOutput"]) });
        });
        api.MapGet("/{id:guid}/preview", (Guid id,HttpContext ctx,GenerationStore store,GenerationAccess access) =>
        {
            using var os=store.Open();
            if (!Admin(ctx,os,access)) return Results.StatusCode(403);
            ctx.Response.Headers.CacheControl="private, no-store";
            var job=os.GetObjectByKey<Attempt>(id);
            if (job?.Status!=GenerationStatus.Completed || job.MediaRemovedUtc!=null ||
                string.IsNullOrEmpty(job.Result) || Path.GetFileName(job.Result)!=job.Result) return Results.NotFound();
            var file=new FileInfo(Path.Combine(store.Media.Folder(job),job.Result));
            if (!file.Exists || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) return Results.NotFound();
            return Results.File(file.FullName,job.MediaType ?? "application/octet-stream",enableRangeProcessing:true);
        });
        api.MapDelete("/{owner:guid}", (Guid owner,string version,HttpContext ctx,GenerationStore store,
            GenerationAccess access,IConfiguration config,ILogger<MediaStorage> logger) =>
        {
            if (ctx.Request.Headers["X-Comfy-Request"]!="1") return Results.BadRequest();
            lock (store.Media.CleanupLock)
            {
                using var os=store.Open();
                if (!Admin(ctx,os,access)) return Results.StatusCode(403);
                if (os.GetObjectByKey<DomainUser>(owner)==null) return Results.NotFound();
                var rows=Scan(os,store,owner,config);
                if (Version(rows)!=version) return Results.Conflict();
                long removed=0;
                foreach (var row in rows.Where(r=>r.Removable.Length>0))
                {
                    var job=os.GetObjectByKey<Attempt>(row.Id);
                    var path=store.Media.Folder(job);
                    foreach (var name in row.Removable)
                    {
                        var file=new FileInfo(Path.Combine(path,name));
                        if (!file.Exists || file.Length!=row.Files[name] || file.LinkTarget!=null ||
                            file.Attributes.HasFlag(FileAttributes.ReparsePoint)) return Results.Conflict();
                    }
                    job.MediaRemovedUtc=DateTime.UtcNow;
                    os.CommitChanges();
                    foreach (var name in row.Removable) File.Delete(Path.Combine(path,name));
                    removed+=row.CanFree;
                    if (!Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
                    logger.LogInformation("Media cleanup by {User} owner {Owner} attempt {Id} bytes {Bytes}",
                        ctx.User.Identity?.Name,owner,row.Id,row.CanFree);
                }
                return Results.Ok(new { removed });
            }
        });
    }

    private static bool Admin(HttpContext ctx,IObjectSpace os,GenerationAccess access) =>
        access.Identify(ctx.User) is Guid id && access.Authorize(os,id,administrator:true);

    private static long? Backend(string? root)
    {
        if (root==null || !Directory.Exists(root)) return null;
        return new DirectoryInfo(root).EnumerateFiles("*",new EnumerationOptions {
            RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false
        }).Sum(f=>f.Length);
    }

    private static StorageEntry[] Scan(IObjectSpace os,GenerationStore store,Guid owner,IConfiguration config)
    {
        var examples=AttemptDeletion.Published(config);
        var jobs=os.GetObjectsQuery<Attempt>().Where(a=>a.Owner.Oid==owner)
            .OrderByDescending(a=>a.CreatedUtc).ToList();
        var rows=new List<StorageEntry>();
        foreach (var job in jobs)
        {
            var path=store.Media.Folder(job);
            if (!Directory.Exists(path)) continue;
            var files=new DirectoryInfo(path).EnumerateFiles()
                .Where(f=>!f.Attributes.HasFlag(FileAttributes.ReparsePoint))
                .ToDictionary(f=>f.Name,f=>f.Length);
            if (files.Count==0) continue;
            var reason=job.PublishedUtc != null || examples.Contains(job.Oid) ? "Пример" :
                job.Status is GenerationStatus.Queued or GenerationStatus.Running ? "В работе" : null;
            var names=job.References.Select(r=>r.FileName).Append(job.Result).OfType<string>().ToHashSet();
            var removable=reason!=null ? Array.Empty<string>() : files.Keys.Where(names.Contains).Order().ToArray();
            rows.Add(new(job.Oid,job.CreatedUtc,job.Model,Path.GetFileName(path),job.Status.ToString(),job.MediaRemovedUtc==null ? job.Result : null,job.MediaType,job.Width,job.Height,reason,files,removable));
        }
        return rows.ToArray();
    }

    private static string Version(StorageEntry[] rows)
    {
        var text=string.Join("|",rows.OrderBy(r=>r.Id).SelectMany(r=>r.Removable.Select(n=>$"{r.Id}/{n}/{r.Files[n]}")));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
