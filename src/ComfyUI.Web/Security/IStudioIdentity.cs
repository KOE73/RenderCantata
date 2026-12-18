using System.Security.Claims;
namespace ComfyUI.Web;

public interface IStudioIdentity
{
    string OwnerSid { get; }
    Guid? Identify(ClaimsPrincipal principal);
}
