using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.Projects;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class RosterTools
{
    private readonly ProjectServiceV1 _projectService;

    public RosterTools(ProjectServiceV1 projectService)
    {
        _projectService = projectService;
    }

    [McpServerTool(Name = "get_project_roster", ReadOnly = true, UseStructuredContent = true), Description("List the staff on a project: roster members plus the project manager (who may not be rostered). Each entry has isProjectManager and isMember flags. Use search_projects first to resolve a project name to an id.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<GetProjectRosterV1.Response> GetProjectRoster(
        ClaimsPrincipal? user,
        [Description("Project id returned by search_projects.")] Guid projectId,
        CancellationToken ct = default)
    {
        return McpToolSupport.Unwrap(await _projectService.GetProjectRosterV1(new GetProjectRosterV1.Request
        {
            ProjectId = projectId
        }, ct));
    }

    [McpServerTool(Name = "get_staff_projects", ReadOnly = true, UseStructuredContent = true), Description("List the projects a staff member is involved with: projects they are rostered on plus projects they manage (which may not be rostered). Each entry has isProjectManager and isMember flags. Use search_staff first to resolve a person by name to an id.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<GetStaffProjectsV1.Response> GetStaffProjects(
        ClaimsPrincipal? user,
        [Description("Staff id returned by search_staff.")] Guid staffId,
        CancellationToken ct = default)
    {
        return McpToolSupport.Unwrap(await _projectService.GetStaffProjectsV1(new GetStaffProjectsV1.Request
        {
            StaffId = staffId
        }, ct));
    }
}