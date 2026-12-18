using System.Security.Claims;
using DevExpress.ExpressApp;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using Microsoft.AspNetCore.Mvc;

namespace RenderCantata.Web;

public sealed record UpdateUser(string DisplayName, bool Administrator, bool Active);
