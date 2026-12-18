using DevExpress.Persistent.BaseImpl;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using DevExpress.Xpo;

namespace ComfyUI.Web;

public sealed class DomainUser(Session session) : PermissionPolicyUser(session)
{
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
