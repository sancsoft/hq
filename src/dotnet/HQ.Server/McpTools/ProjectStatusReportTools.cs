using System.ComponentModel;

using HQ.Abstractions.ProjectStatusReports;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class ProjectStatusReportTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ProjectStatusReportServiceV1 _psrService;

    public ProjectStatusReportTools(IHttpContextAccessor httpContextAccessor, ProjectStatusReportServiceV1 psrService)
    {
        _httpContextAccessor = httpContextAccessor;
        _psrService = psrService;
    }

    [McpServerTool(Name = "list_project_status_reports", ReadOnly = true), Description("List weekly project status reports (PSRs), optionally filtered by search text, project, project manager, submission state, date range, period, or active-only (InProduction/Ongoing projects with a non-gray status). Use search_projects first to resolve a project name to an id.")]
    public async Task<string> ListProjectStatusReports(
        [Description("Optional project id (GUID) to restrict to one project.")] string? projectId = null,
        [Description("Optional project manager staff id (GUID).")] string? projectManagerId = null,
        [Description("Optional: true for submitted PSRs only, false for unsubmitted only.")] bool? isSubmitted = null,
        [Description("Optional start date in yyyy-MM-dd format.")] string? startDate = null,
        [Description("Optional end date in yyyy-MM-dd format.")] string? endDate = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used when startDate/endDate are not both given.")] string? period = null,
        [Description("Optional: true to return only PSRs for active projects (InProduction or Ongoing, non-gray).")] bool? activeOnly = null,
        [Description("Optional name, client name, charge code, or project manager name to search for.")] string? search = null,
        [Description("Maximum number of results to return. Defaults to 25.")] int limit = 25,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _psrService.GetProjectStatusReportsV1(new GetProjectStatusReportsV1.Request
        {
            ProjectId = McpToolSupport.ParseGuid(projectId, "projectId"),
            ProjectManagerId = McpToolSupport.ParseGuid(projectManagerId, "projectManagerId"),
            IsSubmitted = isSubmitted,
            StartDate = McpToolSupport.ParseDate(startDate, "startDate"),
            EndDate = McpToolSupport.ParseDate(endDate, "endDate"),
            Period = McpToolSupport.ParsePeriod(period),
            ActiveOnly = activeOnly ?? false,
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return McpToolSupport.ToJson(response);
    }

    [McpServerTool(Name = "get_project_status_report", ReadOnly = true), Description("Get one project status report in full: header (hours, booking, status, report text), its time entries, and the planning point summary by staff. Use list_project_status_reports first to find the report id.")]
    public async Task<string> GetProjectStatusReport(
        [Description("Project status report id (GUID) returned by list_project_status_reports.")] string projectStatusReportId,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var id = McpToolSupport.RequireGuid(projectStatusReportId, "projectStatusReportId");

        var reports = McpToolSupport.Unwrap(await _psrService.GetProjectStatusReportsV1(new GetProjectStatusReportsV1.Request
        {
            Id = id
        }, ct));
        var report = reports.Records.SingleOrDefault();
        if (report == null)
        {
            throw new InvalidOperationException($"Project status report {id} was not found.");
        }

        var time = McpToolSupport.Unwrap(await _psrService.GetProjectStatusReportTimeV1(new GetProjectStatusReportTimeV1.Request
        {
            ProjectStatusReportId = id
        }, ct));

        var pointSummary = McpToolSupport.Unwrap(await _psrService.GetProjectStatusReportPointSummaryV1(new GetProjectStatusReportPointSummaryV1.Request
        {
            ProjectStatusReportId = id
        }, ct));

        return McpToolSupport.ToJson(new
        {
            Report = report,
            Time = time,
            PointSummary = pointSummary
        });
    }
}