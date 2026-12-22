using RenderCantata.Web;
using RenderCantata.Web.Components;
#if !STANDALONE
using Microsoft.AspNetCore.Authentication.Negotiate;
#endif
using ModelContextProtocol.Server;
using TechnicalShell;

var builder = WebApplication.CreateBuilder(args);
var configurationPath = builder.Configuration["StudioConfig"];
if (!string.IsNullOrWhiteSpace(configurationPath))
{
    if (!Path.IsPathFullyQualified(configurationPath))
        throw new InvalidOperationException("StudioConfig requires an absolute path.");
    builder.Configuration.AddJsonFile(configurationPath,optional:false,reloadOnChange:false)
        .AddEnvironmentVariables().AddCommandLine(args);
}
builder.WebHost.UseStaticWebAssets();
ImageCatalog.Load(builder.Environment.ContentRootPath);
var local = builder.Configuration["Security:Mode"] switch
{
    "Local" => true,
    "Domain" or null => false,
    _ => throw new InvalidOperationException("Security:Mode must be Domain or Local.")
};
#if STANDALONE
if (!local || builder.Configuration.GetSection("Domain").Exists())
    throw new InvalidOperationException("Standalone builds accept only local configuration.");
#endif
if (local) LocalAccess.Configure(builder);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Encoder = StudioJson.Encoder);
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
    o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));
#if STUDIO_TRANSLATION
builder.Services.AddHttpClient("Translation").AddHttpMessageHandler(() => new TranslationJsonHandler());
#endif
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddScoped<UiText>();
builder.Services.AddSingleton(new ShellOptions
{
    AppName = "RenderCantata",
    StoragePrefix = "rendercantata.web",
    Navigation =
    [
        new("Генерация", "generate", "wand"),
        new("Работа", "work", "",
        [
            new("Изображения", "images", "",
            [
                new("Примеры", "", "palette"),
                new("Мини-гид", "guide", "book"),
                new("Очередь и журнал", "queue", "history"),
                new("Подключение MCP", "mcp-guide", "link")
            ])
        ]),
        new("Портфолио", "portfolio", "",
        [
            new("Модели", "models", "", [new("Все модели", "portfolio", "palette"), .. ImageCatalog.Models.Select(model =>
                new NavItem(model.Name, "portfolio/" + model.Id, model.Logo is null ? "palette" : "brand-" + model.Logo))])
        ]),
        new("Администрирование", "administration", "",
        [
            new("Доступ", "access", "", [
#if !STANDALONE
                new("Пользователи", "settings/users", "users"),
#endif
                new("Хранилище", "settings/storage", "database"), new("Чаты портфолио","settings/portfolio","palette")])
        ])
    ]
});
#if !STANDALONE
if (!local)
{
    builder.Services.AddSingleton<IStudioIdentity, WindowsStudioIdentity>();
    builder.Services.AddAuthentication(NegotiateDefaults.AuthenticationScheme).AddNegotiate(options =>
    {
        options.Events = new NegotiateEvents
        {
            OnAuthenticationFailed = context =>
            {
                if (context.Exception is InvalidOperationException &&
                    context.Exception.Message == "An anonymous request was received in between authentication handshake requests.")
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.Headers.WWWAuthenticate = NegotiateDefaults.AuthenticationScheme;
                    context.Response.Headers.Connection = "close";
                    context.HandleResponse();
                }
                return Task.CompletedTask;
            }
        };
    });
}
builder.Services.AddAuthorization();
#endif
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer().WithHttpTransport().WithTools<RenderCantataMcpTools>(
    new System.Text.Json.JsonSerializerOptions(ModelContextProtocol.McpJsonUtilities.DefaultOptions) { Encoder = StudioJson.Encoder })
    .WithRequestFilters(filters => filters.AddListToolsFilter(next => async (context, token) =>
    {
        var result = await next(context, token);
        McpBinarySchema.Annotate(result);
        return result;
    }));
builder.Services.AddSingleton<GenerationStore>();
builder.Services.AddSingleton<GenerationAccess>();
builder.Services.AddHttpClient("ComfyUI", client => client.BaseAddress = new Uri(builder.Configuration["ComfyUI:BaseUrl"]!));
builder.Services.AddHostedService<WorkflowWorker>();

var app = builder.Build();
if (local) LocalAccess.Restrict(app);
var publicUrl = builder.Configuration["PublicUrl"];
if (Uri.TryCreate(publicUrl, UriKind.Absolute, out var publicUri) && publicUri.Scheme == "https")
{
    app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/mcp") &&
            (!context.Request.IsHttps || context.Request.Host.Port.GetValueOrDefault(443) != publicUri.Port ||
             !string.Equals(context.Request.Host.Host, publicUri.Host, StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        if (!context.Request.IsHttps ||
            !string.Equals(context.Request.Host.Host, publicUri.Host, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status308PermanentRedirect;
            context.Response.Headers.Location = publicUri.GetLeftPart(UriPartial.Authority)
                + context.Request.PathBase + context.Request.Path + context.Request.QueryString;
            return;
        }
        await next();
    });
}
#if !STANDALONE
app.UseAuthentication();
app.Use(async (context, next) =>
{
    await next();
    var path = context.Request.Path;
    if (context.Response.StatusCode == StatusCodes.Status200OK &&
        (path == "/" || path.StartsWithSegments("/api/examples")) &&
        context.User.Identity is { IsAuthenticated: true } identity)
    {
        app.Logger.LogInformation("Windows sign-in {AuthenticationType} for {Login} from {ClientAddress}: {Path}",
            identity.AuthenticationType, identity.Name, context.Connection.RemoteIpAddress, path);
    }
});
app.UseAuthorization();
#endif
app.Use(async (context,next) =>
{
    if (context.Request.Path.StartsWithSegments("/settings/portfolio"))
    {
        using var os = context.RequestServices.GetRequiredService<GenerationStore>().Open();
        var access = context.RequestServices.GetRequiredService<GenerationAccess>();
        if (GenerationEndpoints.Principal(context.User,os,access) is not Guid id || !access.Authorize(os,id,administrator:true))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }
    await next();
});
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/mcp"))
    {
        if (context.Request.Headers.TryGetValue("Origin", out var origin) &&
            (publicUri is null || !string.Equals(origin.ToString(), publicUri.GetLeftPart(UriPartial.Authority),
                StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        var access = context.RequestServices.GetRequiredService<GenerationAccess>();
        using var os = context.RequestServices.GetRequiredService<GenerationStore>().Open();
        if (GenerationEndpoints.Principal(context.User, os, access) is null)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = 60L * 1024 * 1024;
        await McpUnicode.WriteAsync(context, next);
        return;
    }
    await next();
});
app.UseStaticFiles();
app.UseAntiforgery();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapGenerationEndpoints();
app.MapStorageEndpoints();
var mcp = app.MapMcp("/mcp");
var pages = app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
#if !STANDALONE
mcp.RequireAuthorization();
pages.RequireAuthorization();
app.MapGet("/mcp-guide/bridge", (IHostEnvironment environment) =>
{
    if (local || publicUri is null || publicUri.Scheme != "https") return Results.NotFound();
    var script = File.ReadAllText(Path.Combine(environment.ContentRootPath, "Connect-RenderCantataMcp.ps1"));
    var endpoint = new Uri(publicUri,"/mcp").AbsoluteUri.Replace("'", "''");
    return Results.File(System.Text.Encoding.UTF8.GetBytes(script.Replace("__STUDIO_MCP__",endpoint)),
        "application/octet-stream","Connect-RenderCantataMcp.ps1");
})
    .RequireAuthorization();
#endif
app.Run();
