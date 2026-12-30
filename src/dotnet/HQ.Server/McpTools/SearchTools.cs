using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.Clients;
using HQ.Abstractions.Projects;
using HQ.Abstractions.Staff;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

public record StaffSearchResult(
    Guid Id,
    string Name,
    string? FirstName,
    string? LastName,
    string? Email,
    DateOnly? StartDate,
    DateOnly? EndDate);

public record ProjectSearchResult(
    Guid Id,
    int? ProjectNumber,
    string Name,
    Guid ClientId,
    string ClientName,
    Guid? ProjectManagerId,
    string? ProjectManagerName,
    string? ChargeCode,
    int Status,
    DateOnly? StartDate,
    DateOnly? EndDate);

public record StaffSearchResponse(long? Total, List<StaffSearchResult> Records);

public record ClientSearchResponse(long? Total, List<GetClientsV1.Record> Records);

public record ProjectSearchResponse(long? Total, List<ProjectSearchResult> Records);

[McpServerToolType]
public class SearchTools
{
    private readonly StaffServiceV1 _staffService;
    private readonly ClientServiceV1 _clientService;
    private readonly ProjectServiceV1 _projectService;

    public SearchTools(StaffServiceV1 staffService, ClientServiceV1 clientService, ProjectServiceV1 projectService)
    {
        _staffService = staffService;
        _clientService = clientService;
        _projectService = projectService;
    }

    [McpServerTool(Name = "search_staff", ReadOnly = true, UseStructuredContent = true), Description("Search staff members by name (partial match). Returns matching staff with their ids, plus total (the full match count). Call this before tools that take a staffId when the user refers to a person by name, e.g. 'Joe'. Optional filters: currentOnly restricts to staff whose employment is current; status filters by today's plan status, e.g. 'WFH', 'Vacation', 'In The Office'. To page, call again with skip increased by limit while skip + returned records < total.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<StaffSearchResponse> SearchStaff(
        ClaimsPrincipal? user,
        [Description("Name or partial name to search for, e.g. 'Joe'.")] string query,
        [Description("Optional: true to return only staff whose employment is current (not ended).")] bool? currentOnly = null,
        [Description("Optional today's plan status, e.g. 'In The Office', 'At The Client', 'WFH', 'Vacation', 'Sick', 'Holiday'.")] string? status = null,
        [Description("Number of matching results to skip (for paging). Defaults to 0.")] int skip = 0,
        [Description("Maximum number of results to return. Defaults to 10.")] int limit = 10,
        CancellationToken ct = default)
    {
        var response = McpToolSupport.Unwrap(await _staffService.GetStaffV1(new GetStaffV1.Request
        {
            Search = query,
            CurrentOnly = currentOnly,
            Status = string.IsNullOrWhiteSpace(status) ? null : status,
            Skip = Math.Max(skip, 0),
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return new StaffSearchResponse(
            Total: response.Total,
            Records: response.Records.Select(r => new StaffSearchResult(
                Id: r.Id,
                Name: r.Name,
                FirstName: r.FirstName,
                LastName: r.LastName,
                Email: r.Email,
                StartDate: r.StartDate,
                EndDate: r.EndDate)).ToList());
    }

    [McpServerTool(Name = "search_clients", ReadOnly = true, UseStructuredContent = true), Description("Search clients by name (partial match). Returns matching clients with their ids, plus total (the full match count). Call this before tools that take a clientId when the user refers to a client by name, e.g. 'Acme Corp'. To page, call again with skip increased by limit while skip + returned records < total.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<ClientSearchResponse> SearchClients(
        ClaimsPrincipal? user,
        [Description("Name or partial name to search for, e.g. 'Acme Corp'.")] string query,
        [Description("Number of matching results to skip (for paging). Defaults to 0.")] int skip = 0,
        [Description("Maximum number of results to return. Defaults to 10.")] int limit = 10,
        CancellationToken ct = default)
    {
        var response = McpToolSupport.Unwrap(await _clientService.GetClientsV1(new GetClientsV1.Request
        {
            Search = query,
            Skip = Math.Max(skip, 0),
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return new ClientSearchResponse(Total: response.Total, Records: response.Records.ToList());
    }

    [McpServerTool(Name = "search_projects", ReadOnly = true, UseStructuredContent = true), Description("Search projects by project name, client name, or charge code (partial match), optionally filtered by client id, project manager id, project status, and/or current-only. Returns matching projects with their ids, client, and project manager, plus total (the full match count). Call this before tools that take a projectId when the user refers to a project by name, e.g. 'Project Alpha' or 'Project Beta'. Use search_clients / search_staff first to resolve client or project-manager ids. To page, call again with skip increased by limit while skip + returned records < total.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<ProjectSearchResponse> SearchProjects(
        ClaimsPrincipal? user,
        [Description("Optional name, client name, or charge code to search for, e.g. 'Project Alpha'. Omit to list projects matching only the filters.")] string? query = null,
        [Description("Optional client id to restrict to one client.")] Guid? clientId = null,
        [Description("Optional project manager staff id to restrict to projects they manage.")] Guid? projectManagerId = null,
        [Description("Optional project status: Unknown, Draft, WaitingForSale, WaitingForClient, WaitingForStaff, InProduction, Ongoing, Completed, Closed, or Lost.")] string? projectStatus = null,
        [Description("Optional: true to return only current projects (not ended).")] bool? currentOnly = null,
        [Description("Number of matching results to skip (for paging). Defaults to 0.")] int skip = 0,
        [Description("Maximum number of results to return. Defaults to 10.")] int limit = 10,
        CancellationToken ct = default)
    {
        Abstractions.Enumerations.ProjectStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(projectStatus))
        {
            if (!Enum.TryParse<Abstractions.Enumerations.ProjectStatus>(projectStatus, ignoreCase: true, out var status))
            {
                throw new McpException($"Parameter 'projectStatus' must be one of: Unknown, Draft, WaitingForSale, WaitingForClient, WaitingForStaff, InProduction, Ongoing, Completed, Closed, Lost. Got '{projectStatus}'.");
            }

            parsedStatus = status;
        }

        var response = McpToolSupport.Unwrap(await _projectService.GetProjectsV1(new GetProjectsV1.Request
        {
            Search = string.IsNullOrWhiteSpace(query) ? null : query,
            clientId = clientId,
            ProjectManagerId = projectManagerId,
            ProjectStatus = parsedStatus,
            CurrentOnly = currentOnly,
            Skip = Math.Max(skip, 0),
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return new ProjectSearchResponse(
            Total: response.Total,
            Records: response.Records.Select(r => new ProjectSearchResult(
                Id: r.Id,
                ProjectNumber: r.ProjectNumber,
                Name: r.Name,
                ClientId: r.ClientId,
                ClientName: r.ClientName,
                ProjectManagerId: r.ProjectManagerId,
                ProjectManagerName: r.ProjectManagerName,
                ChargeCode: r.ChargeCode,
                Status: r.Status,
                StartDate: r.StartDate,
                EndDate: r.EndDate)).ToList());
    }
}