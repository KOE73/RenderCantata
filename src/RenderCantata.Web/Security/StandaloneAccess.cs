using System.Security.Claims;
using DevExpress.ExpressApp;

namespace RenderCantata.Web;

// The single local owner partitions history and media. No authentication or role service.
public sealed class GenerationAccess(GenerationStore store)
{
    public Guid? Identify(ClaimsPrincipal principal) => store.OwnerId;
    public bool Authorize(IObjectSpace os, Guid userOid, bool administrator = false) => userOid == store.OwnerId;
}
