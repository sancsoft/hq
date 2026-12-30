using System.ComponentModel;

using HQ.Abstractions.Projects;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class ProjectActivityTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ProjectServiceV1 _projectService;

    public ProjectActivityTools(IHttpContextAccessor httpContextAccessor, ProjectServiceV1 projectService)
    {
        _httpContextAccessor = httpContextAccessor;
        _projectService = projectService;
    }

    [McpServerTool(Name = "get_project_activities", ReadOnly = true), Description("List the activities defined for a project. Activities are the work categories time entries are recorded against; use this to resolve activity names before summarizing time by activity. Omit projectId to list activities across all projects. Use search_projects first to resolve a project name to an id.")]
    public async Task<string> GetProjectActivities(
        [Description("Optional project id (GUID) to restrict to one project.")] string? projectId = null,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _projectService.GetProjectActivitiesV1(new GetProjectActivitiesV1.Request
        {
            ProjectId = McpToolSupport.ParseGuid(projectId, "projectId")
        }, ct));

        return McpToolSupport.ToJson(response.Records);
    }
}