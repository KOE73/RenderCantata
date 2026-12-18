using System.Security.Claims;
using System.Security.Principal;
namespace RenderCantata.Web;

internal sealed class WindowsStudioIdentity(GenerationStore store, IConfiguration config) : IStudioIdentity
{
    public string OwnerSid => config["Domain:AdministratorSid"] ?? throw new InvalidOperationException("AdministratorSid required.");
    public Guid? Identify(ClaimsPrincipal principal)
    {
        var domain = config["Domain:Name"];
        if (!OperatingSystem.IsWindows() || principal.Identity is not WindowsIdentity { IsAuthenticated:true } identity ||
            identity.User is null || string.IsNullOrWhiteSpace(domain) ||
            !identity.Name.StartsWith(domain + "\\", StringComparison.OrdinalIgnoreCase)) return null;
        return store.Provision(identity.User.Value, identity.Name, OwnerSid);
    }
}
