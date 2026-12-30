using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.ProjectStatusReports;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

public record ProjectStatusReportDetail(
    GetProjectStatusReportsV1.Record Report,
    GetProjectStatusReportTimeV1.Response Time,
    GetProjectStatusReportPointSummaryV1.Response PointSummary);

[McpServerToolType]
public class ProjectStatusReportTools
{
    private readonly ProjectStatusReportServiceV1 _psrService;

    public ProjectStatusReportTools(ProjectStatusReportServiceV1 psrService)
    {
        _psrService = psrService;
    }

    [McpServerTool(Name = "list_project_status_reports", ReadOnly = true, UseStructuredContent = true), Description("List weekly project status reports (PSRs), optionally filtered by search text, project, project manager, submission state, date range, period, or active-only (InProduction/Ongoing projects with a non-gray status). The response includes total (the full match count); to page, call again with skip increased by limit while skip + returned records < total. Use search_projects first to resolve a project name to an id.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<GetProjectStatusReportsV1.Response> ListProjectStatusReports(
        ClaimsPrincipal? user,
        [Description("Optional project id to restrict to one project.")] Guid? projectId = null,
        [Description("Optional project manager staff id.")] Guid? projectManagerId = null,
        [Description("Optional: true for submitted PSRs only, false for unsubmitted only.")] bool? isSubmitted = null,
        [Description("Optional start date in yyyy-MM-dd format.")] DateOnly? startDate = null,
        [Description("Optional end date in yyyy-MM-dd format.")] DateOnly? endDate = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used when startDate/endDate are not both given.")] string? period = null,
        [Description("Optional: true to return only PSRs for active projects (InProduction or Ongoing, non-gray).")] bool? activeOnly = null,
        [Description("Optional name, client name, charge code, or project manager name to search for.")] string? search = null,
        [Description("Number of matching results to skip (for paging). Defaults to 0.")] int skip = 0,
        [Description("Maximum number of results to return. Defaults to 25.")] int limit = 25,
        CancellationToken ct = default)
    {
        return McpToolSupport.Unwrap(await _psrService.GetProjectStatusReportsV1(new GetProjectStatusReportsV1.Request
        {
            ProjectId = projectId,
            ProjectManagerId = projectManagerId,
            IsSubmitted = isSubmitted,
            StartDate = startDate,
            EndDate = endDate,
            Period = McpToolSupport.ParsePeriod(period),
            ActiveOnly = activeOnly ?? false,
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            Skip = Math.Max(skip, 0),
            Take = Math.Clamp(limit, 1, 100)
        }, ct));
    }

    [McpServerTool(Name = "get_project_status_report", ReadOnly = true, UseStructuredContent = true), Description("Get one project status report in full: header (hours, booking, status, report text), its time entries, and the planning point summary by staff. Use list_project_status_reports first to find the report id.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<ProjectStatusReportDetail> GetProjectStatusReport(
        ClaimsPrincipal? user,
        [Description("Project status report id returned by list_project_status_reports.")] Guid projectStatusReportId,
        CancellationToken ct = default)
    {
        var reports = McpToolSupport.Unwrap(await _psrService.GetProjectStatusReportsV1(new GetProjectStatusReportsV1.Request
        {
            Id = projectStatusReportId
        }, ct));
        var report = reports.Records.SingleOrDefault();
        if (report == null)
        {
            throw new McpException($"Project status report {projectStatusReportId} was not found.");
        }

        var time = McpToolSupport.Unwrap(await _psrService.GetProjectStatusReportTimeV1(new GetProjectStatusReportTimeV1.Request
        {
            ProjectStatusReportId = projectStatusReportId
        }, ct));

        var pointSummary = McpToolSupport.Unwrap(await _psrService.GetProjectStatusReportPointSummaryV1(new GetProjectStatusReportPointSummaryV1.Request
        {
            ProjectStatusReportId = projectStatusReportId
        }, ct));

        return new ProjectStatusReportDetail(report, time, pointSummary);
    }
}