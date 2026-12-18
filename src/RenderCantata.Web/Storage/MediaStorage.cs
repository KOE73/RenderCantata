using System.Text.RegularExpressions;
namespace RenderCantata.Web;

public sealed class MediaStorage
{
    public string Root { get; }
    public bool Local { get; }
    internal object CleanupLock { get; } = new();

    public MediaStorage(IConfiguration config, string dataRoot)
    {
        Local = config["Security:Mode"] == "Local";
        var path = config[Local ? "Local:MediaRoot" : "Storage:MediaRoot"] ?? Path.Combine(dataRoot,"Media");
        if (!Path.IsPathFullyQualified(path)) throw new InvalidOperationException("Absolute media root required.");
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (Root.Equals(Path.GetPathRoot(Root),StringComparison.OrdinalIgnoreCase)
            || Root.Equals(Path.TrimEndingDirectorySeparator(dataRoot),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use a dedicated media directory.");
        if (Local && config["Storage:MediaRoot"] is string domainRoot &&
            Root.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(domainRoot)),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Local media must be separate from domain media.");
        Directory.CreateDirectory(Root);
        CheckDirectory(Root);
    }

    internal static string OwnerFolder(DomainUser user)
    {
        var name = Regex.Replace(user.UserName.Split('\\').Last(),@"[^\p{L}\p{N}._-]","_").Trim('.');
        if (name.Length is 0 or > 120 || Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase))
            name="user";
        return name + "_" + user.Oid.ToString("N")[..8];
    }

    internal static void CheckDirectory(string path)
    {
        var info = new DirectoryInfo(path);
        if (info.LinkTarget != null || info.Exists && info.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Media path contains a link.");
    }

    public string Folder(Attempt job) => PathFor(job, job.MediaDirectory ?? throw new InvalidDataException("Missing media directory."));

    private string PathFor(Attempt job, string leaf)
    {
        var segment = job.Owner.MediaFolder;
        if (string.IsNullOrWhiteSpace(segment) || segment is "." or ".." || Path.GetFileName(segment)!=segment)
            throw new InvalidDataException("Invalid user folder.");
        var owner = Path.Combine(Root,segment);
        if (!Regex.IsMatch(leaf, @"\A(?:[a-f0-9]{32}|\d{4}\.\d{2}\.\d{2}_\d{2}-\d{2}-\d{2}(?:_\d+)?)\z"))
            throw new InvalidDataException("Invalid attempt folder.");
        var path = Path.Combine(owner,leaf);
        CheckDirectory(Root);
        CheckDirectory(owner);
        CheckDirectory(path);
        return path;
    }

    internal static string ResultName(Attempt job)
    {
        var model = Regex.Replace(job.Model,@"[^\p{L}\p{N}._-]","_");
        var size=job.Width>0 ? $"_{job.Width}x{job.Height}" : "";
        return $"{job.MediaDirectory}_{model}{size}.{MediaResult.Extension(job.MediaType)}";
    }

    internal string Allocate(Attempt job)
    {
        lock (CleanupLock)
        {
            var path = Plan(job, null);
            Directory.CreateDirectory(path);
            return path;
        }
    }

    private string Plan(Attempt job, HashSet<string>? reserved)
    {
        var stamp = DateTime.SpecifyKind(job.CreatedUtc, DateTimeKind.Utc).ToLocalTime()
            .ToString("yyyy.MM.dd_HH-mm-ss",System.Globalization.CultureInfo.InvariantCulture);
        for (var i=1; ; i++)
        {
            var name=i==1 ? stamp : $"{stamp}_{i:00}";
            var path=PathFor(job,name);
            if (Path.Exists(path) || reserved?.Add(path)==false) continue;
            job.MediaDirectory=name;
            return path;
        }
    }

    internal void RenameExisting(DevExpress.ExpressApp.IObjectSpace os)
    {
        var jobs=os.GetObjectsQuery<Attempt>().Where(a=>a.MediaDirectory==null || a.RenamePending)
            .OrderBy(a=>a.CreatedUtc).ToList();
        if (jobs.Count==0) return;
        var reserved=new HashSet<string>(jobs.Where(a=>a.RenamePending).Select(Folder),StringComparer.OrdinalIgnoreCase);
        foreach (var job in jobs.Where(a=>!a.RenamePending))
        {
            Plan(job,reserved);
            job.RenamePending=true;
        }
        // Persist destinations before moving anything, so interruption can resume the same plan.
        os.CommitChanges();
        foreach (var job in jobs)
        {
            var source=PathFor(job,job.Oid.ToString("N"));
            var target=Folder(job);
            if (Directory.Exists(source)) Directory.Move(source,target);
            if (job.MediaRemovedUtc==null && job.Result is string oldName)
            {
                if (oldName!="result.png") throw new InvalidDataException($"Unexpected result for {job.Oid}");
                var original=Path.Combine(target,oldName);
                if (job.Width<=0 || job.Height<=0) MediaInfo.ReadPng(job,original);
                var name=ResultName(job);
                var renamed=Path.Combine(target,name);
                if (File.Exists(original)) File.Move(original,renamed);
                if (!File.Exists(renamed)) throw new IOException($"Missing result for {job.Oid}");
                job.Result=name;
            }
            job.RenamePending=false;
            os.CommitChanges();
        }
    }

    internal void Import(string dataRoot, Attempt job)
    {
        var old = Path.Combine(dataRoot,job.Oid.ToString("N"));
        var target = PathFor(job,job.Oid.ToString("N"));
        if (!Directory.Exists(old))
        {
            if (!Directory.Exists(target) && (job.Result != null || job.References.Count != 0))
                throw new IOException($"Missing media for {job.Oid}");
            return;
        }
        CheckDirectory(old);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        Directory.Move(old,target);
    }
}
