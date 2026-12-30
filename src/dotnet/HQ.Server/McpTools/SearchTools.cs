using System.ComponentModel;

using HQ.Abstractions.Clients;
using HQ.Abstractions.Projects;
using HQ.Abstractions.Staff;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class SearchTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly StaffServiceV1 _staffService;
    private readonly ClientServiceV1 _clientService;
    private readonly ProjectServiceV1 _projectService;

    public SearchTools(IHttpContextAccessor httpContextAccessor, StaffServiceV1 staffService, ClientServiceV1 clientService, ProjectServiceV1 projectService)
    {
        _httpContextAccessor = httpContextAccessor;
        _staffService = staffService;
        _clientService = clientService;
        _projectService = projectService;
    }

    [McpServerTool(Name = "search_staff", ReadOnly = true), Description("Search staff members by name (partial match). Returns matching staff with their ids. Call this before tools that take a staffId when the user refers to a person by name, e.g. 'Joe'. Optional filters: currentOnly restricts to staff whose employment is current; status filters by today's plan status, e.g. 'WFH', 'Vacation', 'In The Office'.")]
    public async Task<string> SearchStaff(
        [Description("Name or partial name to search for, e.g. 'Joe'.")] string query,
        [Description("Optional: true to return only staff whose employment is current (not ended).")] bool? currentOnly = null,
        [Description("Optional today's plan status, e.g. 'In The Office', 'At The Client', 'WFH', 'Vacation', 'Sick', 'Holiday'.")] string? status = null,
        [Description("Maximum number of results to return. Defaults to 10.")] int limit = 10,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _staffService.GetStaffV1(new GetStaffV1.Request
        {
            Search = query,
            CurrentOnly = currentOnly,
            Status = string.IsNullOrWhiteSpace(status) ? null : status,
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return McpToolSupport.ToJson(response.Records.Select(r => new
        {
            r.Id,
            r.Name,
            r.FirstName,
            r.LastName,
            r.Email,
            r.StartDate,
            r.EndDate
        }));
    }

    [McpServerTool(Name = "search_clients", ReadOnly = true), Description("Search clients by name (partial match). Returns matching clients with their ids. Call this before tools that take a clientId when the user refers to a client by name, e.g. 'Acme Corp'.")]
    public async Task<string> SearchClients(
        [Description("Name or partial name to search for, e.g. 'Acme Corp'.")] string query,
        [Description("Maximum number of results to return. Defaults to 10.")] int limit = 10,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _clientService.GetClientsV1(new GetClientsV1.Request
        {
            Search = query,
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return McpToolSupport.ToJson(response.Records);
    }

    [McpServerTool(Name = "search_projects", ReadOnly = true), Description("Search projects by project name, client name, or charge code (partial match), optionally filtered by client id, project manager id, project status, and/or current-only. Returns matching projects with their ids, client, and project manager. Call this before tools that take a projectId when the user refers to a project by name, e.g. 'Project Alpha' or 'Project Beta'. Use search_clients / search_staff first to resolve client or project-manager ids.")]
    public async Task<string> SearchProjects(
        [Description("Optional name, client name, or charge code to search for, e.g. 'Project Alpha'. Omit to list projects matching only the filters.")] string? query = null,
        [Description("Optional client id (GUID) to restrict to one client.")] string? clientId = null,
        [Description("Optional project manager staff id (GUID) to restrict to projects they manage.")] string? projectManagerId = null,
        [Description("Optional project status: Unknown, Draft, WaitingForSale, WaitingForClient, WaitingForStaff, InProduction, Ongoing, Completed, Closed, or Lost.")] string? projectStatus = null,
        [Description("Optional: true to return only current projects (not ended).")] bool? currentOnly = null,
        [Description("Maximum number of results to return. Defaults to 10.")] int limit = 10,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        Abstractions.Enumerations.ProjectStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(projectStatus))
        {
            if (!Enum.TryParse<Abstractions.Enumerations.ProjectStatus>(projectStatus, ignoreCase: true, out var status))
            {
                throw new ArgumentException($"Parameter 'projectStatus' must be one of: Unknown, Draft, WaitingForSale, WaitingForClient, WaitingForStaff, InProduction, Ongoing, Completed, Closed, Lost. Got '{projectStatus}'.");
            }

            parsedStatus = status;
        }

        var response = McpToolSupport.Unwrap(await _projectService.GetProjectsV1(new GetProjectsV1.Request
        {
            Search = string.IsNullOrWhiteSpace(query) ? null : query,
            clientId = McpToolSupport.ParseGuid(clientId, "clientId"),
            ProjectManagerId = McpToolSupport.ParseGuid(projectManagerId, "projectManagerId"),
            ProjectStatus = parsedStatus,
            CurrentOnly = currentOnly,
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return McpToolSupport.ToJson(response.Records.Select(r => new
        {
            r.Id,
            r.ProjectNumber,
            r.Name,
            r.ClientId,
            r.ClientName,
            r.ProjectManagerId,
            r.ProjectManagerName,
            r.ChargeCode,
            r.Status,
            r.StartDate,
            r.EndDate
        }));
    }
}