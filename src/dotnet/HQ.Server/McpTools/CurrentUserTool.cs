using System.ComponentModel;
using System.Security.Claims;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class CurrentUserTool
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserTool(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    [McpServerTool(Name = "get_current_user", ReadOnly = true), Description("Returns the currently authenticated user's HQ staff id, name, email, and roles. Use this to resolve 'me' / 'my' before calling tools that take a staff id.")]
    public string GetCurrentUser()
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var user = _httpContextAccessor.HttpContext!.User;
        return McpToolSupport.ToJson(new
        {
            StaffId = user.GetStaffId(),
            Name = user.FindFirstValue(ClaimTypes.Name) ?? user.FindFirstValue("name") ?? user.FindFirstValue("preferred_username"),
            Email = user.FindFirstValue(ClaimTypes.Email),
            Roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray()
        });
    }
}