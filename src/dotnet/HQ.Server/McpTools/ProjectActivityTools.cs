using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.Projects;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class ProjectActivityTools
{
    private readonly ProjectServiceV1 _projectService;

    public ProjectActivityTools(ProjectServiceV1 projectService)
    {
        _projectService = projectService;
    }

    [McpServerTool(Name = "get_project_activities", ReadOnly = true, UseStructuredContent = true), Description("List the activities defined for a project. Activities are the work categories time entries are recorded against; use this to resolve activity names before summarizing time by activity. Omit projectId to list activities across all projects. Use search_projects first to resolve a project name to an id.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<List<GetProjectActivitiesV1.Record>> GetProjectActivities(
        ClaimsPrincipal? user,
        [Description("Optional project id to restrict to one project.")] Guid? projectId = null,
        CancellationToken ct = default)
    {
        var response = McpToolSupport.Unwrap(await _projectService.GetProjectActivitiesV1(new GetProjectActivitiesV1.Request
        {
            ProjectId = projectId
        }, ct));

        return response.Records.ToList();
    }
}