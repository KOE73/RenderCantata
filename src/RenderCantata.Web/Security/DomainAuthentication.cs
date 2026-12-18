using System.Security.Principal;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.DC;
using DevExpress.ExpressApp.DC.Xpo;
using DevExpress.ExpressApp.Security;
using DevExpress.ExpressApp.Xpo;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using DevExpress.Xpo.DB;

namespace RenderCantata.Web;

internal sealed class DomainAuthentication(Guid userOid) : AuthenticationBase
{
    public override bool AskLogonParametersViaUI => false;
    public override bool IsLogoffEnabled => false;
    public override object LogonParameters => userOid;

    public override object Authenticate(IObjectSpace objectSpace)
    {
        var user = objectSpace.GetObjectByKey<DomainUser>(userOid);
        return user is { IsActive: true } ? user
            : throw new AuthenticationException("", "Учётная запись отключена.");
    }
}
