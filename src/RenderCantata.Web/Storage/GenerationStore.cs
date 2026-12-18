using System.Security.Principal;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.DC;
using DevExpress.ExpressApp.DC.Xpo;

using DevExpress.ExpressApp.Xpo;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using DevExpress.Xpo.DB;

namespace RenderCantata.Web;

public sealed class GenerationStore : IDisposable
{
    private readonly XPObjectSpaceProvider provider;
    private readonly object firstLoginLock = new();
    public MediaStorage Media { get; }
    public string DataRoot { get; }

    public GenerationStore(IConfiguration configuration)
    {
        DataRoot = Path.GetFullPath(configuration["Storage:Root"]
            ?? throw new InvalidOperationException("Storage:Root is required."));
        Directory.CreateDirectory(DataRoot);
        Media = new MediaStorage(configuration, DataRoot);

        SQLiteConnectionProvider.Register();
        XpoTypesInfoHelper.ForceInitialize();
        var types = XafTypesInfo.Instance;
#if STANDALONE
        Type[] entities = [typeof(DomainUser), typeof(Attempt), typeof(AttemptReference)];
#else
        Type[] entities = [typeof(DomainUser), typeof(PermissionPolicyRole),
            typeof(PermissionPolicyTypePermissionObject), typeof(PermissionPolicyMemberPermissionsObject),
            typeof(PermissionPolicyObjectPermissionsObject), typeof(PermissionPolicyActionPermissionObject),
            typeof(PermissionPolicyNavigationPermissionObject), typeof(Attempt), typeof(AttemptReference)];
#endif
        foreach (var type in entities)
            types.RegisterEntity(type);

        var source = XpoTypesInfoHelper.GetXpoTypeInfoSource();
        source.XPDictionary.GetDataStoreSchema(entities);
        var connection = SQLiteConnectionProvider.GetConnectionString(Path.Combine(DataRoot, "generation.db"));
        provider = new XPObjectSpaceProvider(new ConnectionStringDataStoreProvider(connection), types, source, threadSafe: true);

        using var update = (XPObjectSpace)provider.CreateUpdatingObjectSpace(allowUpdateSchema: true);
        update.Session.UpdateSchema(entities);
        update.Session.CreateObjectTypeRecords(entities);
#if STANDALONE
        var owner = update.FirstOrDefault<DomainUser>(user=>user.Sid=="standalone");
        if (owner == null)
        {
            owner = update.CreateObject<DomainUser>();
            owner.Sid = "standalone";
            owner.UserName = owner.DisplayName = "Local";
            owner.MediaFolder = MediaStorage.OwnerFolder(owner);
            update.CommitChanges();
        }
        OwnerId = owner.Oid;
#else
        EnsureRole(update, "Пользователь", false);
        EnsureRole(update, "Администратор", true);
#endif
        foreach (var old in update.GetObjectsQuery<Attempt>(false).Where(a => a.ScenarioId == null).ToList())
        {
            old.ScenarioId = old.References.Count > 0 ? "edit" : "generate";
            old.ScenarioVersion = 1;
            old.ParametersJson = new GenerationSettings().Serialize();
            var png = Path.Combine(DataRoot,old.Oid.ToString("N"),"result.png");
            if (old.Status == GenerationStatus.Completed && File.Exists(png))
            {
                old.MediaType = "image/png";
                try { MediaInfo.ReadPng(old,png); }
                catch (Exception e) when (e is IOException or InvalidDataException)
                { Console.Error.WriteLine($"Cannot read PNG dimensions for {old.Oid}"); }
            }
        }
        foreach (var user in update.GetObjectsQuery<DomainUser>(false).Where(u => u.MediaFolder == null).ToList())
        {
            user.MediaFolder = MediaStorage.OwnerFolder(user);
            foreach (var job in update.GetObjectsQuery<Attempt>(false).Where(a => a.Owner.Oid == user.Oid).ToList())
                Media.Import(DataRoot,job);
        }
        update.CommitChanges();
        foreach (var old in update.GetObjects<Attempt>(DevExpress.Data.Filtering.CriteriaOperator.Parse("Portfolio Is Null")))
        {
            old.Portfolio = false;
            update.SetModified(old);
        }
        update.CommitChanges();
        Media.RenameExisting(update);
        if (!Media.Local)
        {
            foreach(var id in AttemptDeletion.Published(configuration))
            {
                var example=update.GetObjectByKey<Attempt>(id);
                if(example!=null && !example.Portfolio)
                {
                    example.Parent=null;
                    example.Portfolio=true;
                    example.ChainTitle=ImageCatalog.Definitions.FirstOrDefault(m=>m.Id==example.Model)?.Name ?? example.Model;
                }
            }
            update.CommitChanges();
        }
    }

    public IObjectSpace Open() => provider.CreateObjectSpace();

#if STANDALONE
    internal Guid OwnerId { get; }
#else
    public Guid Provision(string sid, string login, string adminSid)
    {
        lock (firstLoginLock)
        {
            using var os = Open();
            var user = os.FirstOrDefault<DomainUser>(item => item.Sid == sid);
            if (user is not null)
                return user.Oid;

            user = os.CreateObject<DomainUser>();
            user.Sid = sid;
            user.UserName = login;
            user.MediaFolder = MediaStorage.OwnerFolder(user);
            user.DisplayName = login;
            user.IsActive = true;
            user.Roles.Add(EnsureRole(os, sid == adminSid ? "Администратор" : "Пользователь", sid == adminSid));
            os.CommitChanges();
            return user.Oid;
        }
    }

    private static PermissionPolicyRole EnsureRole(IObjectSpace os, string name, bool admin)
    {
        var role = os.FirstOrDefault<PermissionPolicyRole>(item => item.Name == name);
        if (role is not null)
            return role;
        role = os.CreateObject<PermissionPolicyRole>();
        role.Name = name;
        role.IsAdministrative = admin;
        return role;
    }

#endif
    public void Dispose() => provider.Dispose();
}
