using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.Times;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class TimeTools
{
    private readonly TimeEntryServiceV1 _timeEntryService;

    public TimeTools(TimeEntryServiceV1 timeEntryService)
    {
        _timeEntryService = timeEntryService;
    }

    [McpServerTool(Name = "summarize_time_entries", ReadOnly = true, UseStructuredContent = true), Description("Aggregate time entries grouped by one or more dimensions (Project, Client, Staff, ChargeCode, Day, Activity, Task), in the order given — e.g. [\"Client\", \"Project\"] for hours per project within each client, or [\"Staff\", \"Project\"]. Use this for 'how much time / what was most of the time spent on' questions. Resolve names with search_projects, search_clients, or search_staff first. Provide startDate and/or endDate, or a period (Week, LastWeek, Month, LastMonth, Quarter, Year, Today) — explicit dates take precedence; defaults to the current week. Activities are defined per project, so use a projectId filter to disambiguate same-named activities. Entries without an activity or task are grouped as 'Unassigned'. Optional invoiced/billable filters restrict to invoiced or billable entries only.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<SummarizeTimeEntriesV1.Response> SummarizeTimeEntries(
        ClaimsPrincipal? user,
        [Description("Dimensions to group by, in order (first dimension is primary). Each must be one of: Project, Client, Staff, ChargeCode, Day, Activity, Task. No duplicates. Defaults to [\"Project\"].")] string[]? groupBy = null,
        [Description("Start date in yyyy-MM-dd format.")] DateOnly? startDate = null,
        [Description("End date in yyyy-MM-dd format.")] DateOnly? endDate = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used only when neither startDate nor endDate is given.")] string? period = null,
        [Description("Optional project id to restrict to one project.")] Guid? projectId = null,
        [Description("Optional client id to restrict to one client.")] Guid? clientId = null,
        [Description("Optional staff id to restrict to one person.")] Guid? staffId = null,
        [Description("Optional charge code, e.g. 'P1'.")] string? chargeCode = null,
        [Description("Optional: true for invoiced entries only, false for not-yet-invoiced only.")] bool? invoiced = null,
        [Description("Optional: true for billable entries only, false for non-billable only.")] bool? billable = null,
        CancellationToken ct = default)
    {
        var parsedGroupBy = new List<SummarizeTimeEntriesV1.GroupBy>();
        foreach (var value in groupBy ?? ["Project"])
        {
            if (!Enum.TryParse<SummarizeTimeEntriesV1.GroupBy>(value, ignoreCase: true, out var dimension))
            {
                throw new McpException($"Parameter 'groupBy' entries must be one of: Project, Client, Staff, ChargeCode, Day, Activity, Task. Got '{value}'.");
            }

            if (parsedGroupBy.Contains(dimension))
            {
                throw new McpException($"Parameter 'groupBy' must not repeat a dimension. Got '{value}' twice.");
            }

            parsedGroupBy.Add(dimension);
        }

        return McpToolSupport.Unwrap(await _timeEntryService.SummarizeTimeEntriesV1(new SummarizeTimeEntriesV1.Request
        {
            StartDate = startDate,
            EndDate = endDate,
            Period = McpToolSupport.ParsePeriod(period),
            GroupBy = parsedGroupBy,
            ProjectId = projectId,
            ClientId = clientId,
            StaffId = staffId,
            ChargeCode = string.IsNullOrWhiteSpace(chargeCode) ? null : chargeCode,
            Invoiced = invoiced,
            Billable = billable
        }, ct));
    }

    [McpServerTool(Name = "list_time_entries", ReadOnly = true, UseStructuredContent = true), Description("List individual time entries with date, task, description, activity, charge code, and hours, for narrative answers like 'what did Joe do last week?'. Use search_staff, search_projects, or search_clients first to resolve names to ids. Provide startDate and/or endDate, or a period (explicit dates take precedence); defaults to the current week. Optional invoiced/billable filters restrict to invoiced or billable entries only. The response includes total (the full match count); to page, call again with skip increased by limit while skip + returned records < total. For large sets, prefer summarize_time_entries or export_time_entries instead of paging raw entries into context.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<GetTimesV1.Response> ListTimeEntries(
        ClaimsPrincipal? user,
        [Description("Start date in yyyy-MM-dd format.")] DateOnly? startDate = null,
        [Description("End date in yyyy-MM-dd format.")] DateOnly? endDate = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used only when neither startDate nor endDate is given.")] string? period = null,
        [Description("Optional project id to restrict to one project.")] Guid? projectId = null,
        [Description("Optional client id to restrict to one client.")] Guid? clientId = null,
        [Description("Optional staff id to restrict to one person.")] Guid? staffId = null,
        [Description("Optional: true for invoiced entries only, false for not-yet-invoiced only.")] bool? invoiced = null,
        [Description("Optional: true for billable entries only, false for non-billable only.")] bool? billable = null,
        [Description("Number of matching entries to skip (for paging). Defaults to 0.")] int skip = 0,
        [Description("Maximum number of entries to return. Defaults to 50, maximum 200.")] int limit = 50,
        CancellationToken ct = default)
    {
        var parsedPeriod = McpToolSupport.ParsePeriod(period);

        // Explicit dates take precedence over period: GetTimesV1 overwrites
        // StartDate/EndDate whenever Period is set. A single bound is honored
        // as an open-ended range. With neither dates nor a period the query
        // would scan every entry ever recorded, so default to the current week.
        if (startDate.HasValue || endDate.HasValue)
        {
            if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
            {
                throw new McpException("startDate must be on or before endDate.");
            }

            parsedPeriod = null;
        }
        else
        {
            parsedPeriod ??= Abstractions.Enumerations.Period.Week;
        }

        return McpToolSupport.Unwrap(await _timeEntryService.GetTimesV1(new GetTimesV1.Request
        {
            StartDate = startDate,
            EndDate = endDate,
            Period = parsedPeriod,
            ProjectId = projectId,
            ClientId = clientId,
            StaffId = staffId,
            Invoiced = invoiced,
            Billable = billable,
            Skip = Math.Max(skip, 0),
            Take = Math.Clamp(limit, 1, 200),
            SortBy = GetTimesV1.SortColumn.Date,
            SortDirection = Abstractions.Enumerations.SortDirection.Asc
        }, ct));
    }
}