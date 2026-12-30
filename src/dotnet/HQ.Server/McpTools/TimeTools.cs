using System.ComponentModel;

using HQ.Abstractions.Times;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class TimeTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly TimeEntryServiceV1 _timeEntryService;

    public TimeTools(IHttpContextAccessor httpContextAccessor, TimeEntryServiceV1 timeEntryService)
    {
        _httpContextAccessor = httpContextAccessor;
        _timeEntryService = timeEntryService;
    }

    [McpServerTool(Name = "summarize_time_entries", ReadOnly = true), Description("Aggregate time entries by project, client, staff, charge code, day, activity, or task. Use this for 'how much time / what was most of the time spent on' questions. Resolve names with search_projects, search_clients, or search_staff first. Provide either startDate+endDate or a period (Week, LastWeek, Month, LastMonth, Quarter, Year, Today); defaults to the current week. Activities are defined per project, so use a projectId filter to disambiguate same-named activities. Entries without an activity or task are grouped as 'Unassigned'. Optional invoiced/billable filters restrict to invoiced or billable entries only.")]
    public async Task<string> SummarizeTimeEntries(
        [Description("Group results by: Project, Client, Staff, ChargeCode, Day, Activity, or Task. Defaults to Project.")] string groupBy = "Project",
        [Description("Start date in yyyy-MM-dd format.")] string? startDate = null,
        [Description("End date in yyyy-MM-dd format.")] string? endDate = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used when startDate/endDate are not both given.")] string? period = null,
        [Description("Optional project id (GUID) to restrict to one project.")] string? projectId = null,
        [Description("Optional client id (GUID) to restrict to one client.")] string? clientId = null,
        [Description("Optional staff id (GUID) to restrict to one person.")] string? staffId = null,
        [Description("Optional charge code, e.g. 'P1'.")] string? chargeCode = null,
        [Description("Optional: true for invoiced entries only, false for not-yet-invoiced only.")] bool? invoiced = null,
        [Description("Optional: true for billable entries only, false for non-billable only.")] bool? billable = null,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        if (!Enum.TryParse<SummarizeTimeEntriesV1.GroupBy>(groupBy, ignoreCase: true, out var parsedGroupBy))
        {
            throw new ArgumentException($"Parameter 'groupBy' must be one of: Project, Client, Staff, ChargeCode, Day, Activity, Task. Got '{groupBy}'.");
        }

        var response = McpToolSupport.Unwrap(await _timeEntryService.SummarizeTimeEntriesV1(new SummarizeTimeEntriesV1.Request
        {
            StartDate = McpToolSupport.ParseDate(startDate, "startDate"),
            EndDate = McpToolSupport.ParseDate(endDate, "endDate"),
            Period = McpToolSupport.ParsePeriod(period),
            GroupBy = parsedGroupBy,
            ProjectId = McpToolSupport.ParseGuid(projectId, "projectId"),
            ClientId = McpToolSupport.ParseGuid(clientId, "clientId"),
            StaffId = McpToolSupport.ParseGuid(staffId, "staffId"),
            ChargeCode = string.IsNullOrWhiteSpace(chargeCode) ? null : chargeCode,
            Invoiced = invoiced,
            Billable = billable
        }, ct));

        return McpToolSupport.ToJson(response);
    }

    [McpServerTool(Name = "list_time_entries", ReadOnly = true), Description("List individual time entries with date, task, description, activity, charge code, and hours, for narrative answers like 'what did Joe do last week?'. Use search_staff, search_projects, or search_clients first to resolve names to ids. Provide either startDate+endDate or a period; defaults to the current week. Optional invoiced/billable filters restrict to invoiced or billable entries only.")]
    public async Task<string> ListTimeEntries(
        [Description("Start date in yyyy-MM-dd format.")] string? startDate = null,
        [Description("End date in yyyy-MM-dd format.")] string? endDate = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used when startDate/endDate are not both given.")] string? period = null,
        [Description("Optional project id (GUID) to restrict to one project.")] string? projectId = null,
        [Description("Optional client id (GUID) to restrict to one client.")] string? clientId = null,
        [Description("Optional staff id (GUID) to restrict to one person.")] string? staffId = null,
        [Description("Optional: true for invoiced entries only, false for not-yet-invoiced only.")] bool? invoiced = null,
        [Description("Optional: true for billable entries only, false for non-billable only.")] bool? billable = null,
        [Description("Maximum number of entries to return. Defaults to 50, maximum 200.")] int limit = 50,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var parsedStart = McpToolSupport.ParseDate(startDate, "startDate");
        var parsedEnd = McpToolSupport.ParseDate(endDate, "endDate");
        var parsedPeriod = McpToolSupport.ParsePeriod(period);

        // GetTimesV1 with no period and no range returns every time entry
        // ever recorded, so fall back to the current week.
        if (!parsedPeriod.HasValue && !(parsedStart.HasValue && parsedEnd.HasValue))
        {
            parsedPeriod = Abstractions.Enumerations.Period.Week;
        }

        // GetTimesV1 only derives a range from Period when StartDate/EndDate
        // are unset, and only validates ranges for Custom periods.
        if (parsedStart.HasValue && parsedEnd.HasValue && parsedStart.Value > parsedEnd.Value)
        {
            throw new ArgumentException("startDate must be on or before endDate.");
        }

        var response = McpToolSupport.Unwrap(await _timeEntryService.GetTimesV1(new GetTimesV1.Request
        {
            StartDate = parsedStart,
            EndDate = parsedEnd,
            Period = parsedPeriod,
            ProjectId = McpToolSupport.ParseGuid(projectId, "projectId"),
            ClientId = McpToolSupport.ParseGuid(clientId, "clientId"),
            StaffId = McpToolSupport.ParseGuid(staffId, "staffId"),
            Invoiced = invoiced,
            Billable = billable,
            Take = Math.Clamp(limit, 1, 200),
            SortBy = GetTimesV1.SortColumn.Date,
            SortDirection = Abstractions.Enumerations.SortDirection.Asc
        }, ct));

        return McpToolSupport.ToJson(response);
    }
}