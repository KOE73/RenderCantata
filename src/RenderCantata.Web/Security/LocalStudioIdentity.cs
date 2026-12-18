using System.Security.Claims;
namespace RenderCantata.Web;

internal sealed class LocalStudioIdentity(GenerationStore store) : IStudioIdentity
{
    public string OwnerSid => "local:owner";
    public Guid? Identify(ClaimsPrincipal principal) =>
        principal.Identity is { IsAuthenticated:true, AuthenticationType:"StudioLocal" }
        ? store.Provision(OwnerSid, "Local", OwnerSid) : null;
}
