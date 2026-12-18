using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;

namespace RenderCantata.Web;

#if STANDALONE
internal static class LocalAccess
#else
internal sealed class LocalAccess(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
#endif
{
    public static void Configure(WebApplicationBuilder builder)
    {
        var c = builder.Configuration;
        if (c.GetSection("Kestrel:Endpoints").GetChildren().Any())
            throw new InvalidOperationException("Local mode cannot use configured network endpoints.");
        var port = c.GetValue("Local:Port", 5296);
        if (port is < 1024 or > 65535) throw new InvalidOperationException("Invalid Local:Port.");
#if STANDALONE
        const string folder = "Standalone", marker = ".studio-standalone";
#else
        const string folder = "Local", marker = ".studio-local";
#endif
        var path = Path.GetFullPath(c["Local:Root"] ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RenderCantata.Web", folder));
        if (string.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(c["Storage:Root"] ?? ".")), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Separate local storage required.");
        if (File.Exists(Path.Combine(path,"generation.db")) && !File.Exists(Path.Combine(path,marker)))
            throw new InvalidOperationException("Local mode requires a dedicated database.");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path,marker), "Local");
        c["Storage:Root"] = path;
        c["PublicUrl"] = $"http://127.0.0.1:{port}/";
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, port));
#if !STANDALONE
        builder.Services.AddAuthentication("StudioLocal").AddScheme<AuthenticationSchemeOptions,LocalAccess>("StudioLocal", _=>{});
        builder.Services.AddSingleton<IStudioIdentity,LocalStudioIdentity>();
#endif
    }

    public static void Restrict(WebApplication app)
    {
        var uri = new Uri(app.Configuration["PublicUrl"]!);
        app.Use(async (ctx,next) =>
        {
            if (ctx.Connection.RemoteIpAddress is not { } ip || !IPAddress.IsLoopback(ip)
                || ctx.Request.Host.Value != uri.Authority
                || (ctx.Request.Headers.TryGetValue("Origin",out var origin) && origin != uri.GetLeftPart(UriPartial.Authority))
                || ctx.Request.Headers["Sec-Fetch-Site"] == "cross-site")
            {
                ctx.Response.StatusCode = 403;
                return;
            }
            await next();
        });
    }

#if !STANDALONE
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name,"Local")], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),Scheme.Name)));
    }
#endif
}
