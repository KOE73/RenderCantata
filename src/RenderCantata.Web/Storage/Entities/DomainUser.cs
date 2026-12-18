using DevExpress.Persistent.BaseImpl;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using DevExpress.Xpo;

namespace RenderCantata.Web;

#if STANDALONE
public sealed class DomainUser(Session session) : BaseObject(session)
{
    private string userName = "";
    public string UserName { get => userName; set => SetPropertyValue(nameof(UserName),ref userName,value); }
#else
public sealed class DomainUser(Session session) : PermissionPolicyUser(session)
{
#endif
    private string? mediaFolder;
    [Size(160)]
    public string? MediaFolder { get => mediaFolder; set => SetPropertyValue(nameof(MediaFolder), ref mediaFolder, value); }

    private string sid = "";
    private string displayName = "";

    [Size(184), Indexed(Unique = true)]
    public string Sid { get => sid; set => SetPropertyValue(nameof(Sid), ref sid, value); }

    [Size(256)]
    public string DisplayName { get => displayName; set => SetPropertyValue(nameof(DisplayName), ref displayName, value); }
}
