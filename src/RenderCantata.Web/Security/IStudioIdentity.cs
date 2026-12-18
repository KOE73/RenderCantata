using System.Security.Claims;
namespace RenderCantata.Web;

public interface IStudioIdentity
{
    string OwnerSid { get; }
    Guid? Identify(ClaimsPrincipal principal);
}
