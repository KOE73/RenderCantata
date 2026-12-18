using System.Security.Principal;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.DC;
using DevExpress.ExpressApp.DC.Xpo;
using DevExpress.ExpressApp.Security;
using DevExpress.ExpressApp.Xpo;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using DevExpress.Xpo.DB;

namespace RenderCantata.Web;

public sealed class GenerationAccess(GenerationStore store, IStudioIdentity identityProvider)
{
    public Guid? Identify(System.Security.Claims.ClaimsPrincipal principal) => identityProvider.Identify(principal);
    public string OwnerSid => identityProvider.OwnerSid;

    public bool Authorize(IObjectSpace os, Guid userOid, bool administrator = false)
    {
        using var security = new SecurityStrategyComplex(typeof(DomainUser), typeof(PermissionPolicyRole),
            new DomainAuthentication(userOid), XafTypesInfo.Instance);
        try
        {
            using var loginSpace = store.Open();
            security.Logon(loginSpace);
            return security.IsAuthenticated && (!administrator ||
                security.User is DomainUser user && user.Roles.Any(role => role.IsAdministrative));
        }
        catch (AuthenticationException)
        {
            return false;
        }
    }
}
