using System.ComponentModel;
using System.Security.Claims;

using HQ.Server.Authorization;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

public record CurrentUserResult(
    Guid? StaffId,
    string? Name,
    string? Email,
    string[] Roles);

[McpServerToolType]
public class CurrentUserTool
{
    [McpServerTool(Name = "get_current_user", ReadOnly = true, UseStructuredContent = true), Description("Returns the currently authenticated user's HQ staff id, name, email, and roles. Use this to resolve 'me' / 'my' before calling tools that take a staff id.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public CurrentUserResult GetCurrentUser(ClaimsPrincipal? user)
    {
        var principal = user!;
        return new CurrentUserResult(
            StaffId: principal.GetStaffId(),
            Name: principal.FindFirstValue(ClaimTypes.Name) ?? principal.FindFirstValue("name") ?? principal.FindFirstValue("preferred_username"),
            Email: principal.FindFirstValue(ClaimTypes.Email),
            Roles: principal.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray());
    }
}