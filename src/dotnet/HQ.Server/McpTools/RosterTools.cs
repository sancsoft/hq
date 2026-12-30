using System.ComponentModel;

using HQ.Abstractions.Projects;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class RosterTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ProjectServiceV1 _projectService;

    public RosterTools(IHttpContextAccessor httpContextAccessor, ProjectServiceV1 projectService)
    {
        _httpContextAccessor = httpContextAccessor;
        _projectService = projectService;
    }

    [McpServerTool(Name = "get_project_roster", ReadOnly = true), Description("List the staff on a project: roster members plus the project manager (who may not be rostered). Each entry has isProjectManager and isMember flags. Use search_projects first to resolve a project name to an id.")]
    public async Task<string> GetProjectRoster(
        [Description("Project id (GUID) returned by search_projects.")] string projectId,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _projectService.GetProjectRosterV1(new GetProjectRosterV1.Request
        {
            ProjectId = McpToolSupport.RequireGuid(projectId, "projectId")
        }, ct));

        return McpToolSupport.ToJson(response);
    }

    [McpServerTool(Name = "get_staff_projects", ReadOnly = true), Description("List the projects a staff member is involved with: projects they are rostered on plus projects they manage (which may not be rostered). Each entry has isProjectManager and isMember flags. Use search_staff first to resolve a person by name to an id.")]
    public async Task<string> GetStaffProjects(
        [Description("Staff id (GUID) returned by search_staff.")] string staffId,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _projectService.GetStaffProjectsV1(new GetStaffProjectsV1.Request
        {
            StaffId = McpToolSupport.RequireGuid(staffId, "staffId")
        }, ct));

        return McpToolSupport.ToJson(response);
    }
}