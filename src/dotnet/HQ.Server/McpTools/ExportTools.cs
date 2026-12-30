using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.Times;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class ExportTools
{
    private readonly TimeEntryServiceV1 _timeEntryService;

    public ExportTools(TimeEntryServiceV1 timeEntryService)
    {
        _timeEntryService = timeEntryService;
    }

    [McpServerTool(Name = "export_time_entries", ReadOnly = true), Description("Export time entries as a CSV file. Returns the file as an embedded resource (downloadable by the client) plus a short text summary. Filters mirror list_time_entries, plus activity, task, and entry status. Provide startDate and/or endDate, or a period (explicit dates take precedence); defaults to the current week.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<IEnumerable<ContentBlock>> ExportTimeEntries(
        ClaimsPrincipal? user,
        [Description("Start date in yyyy-MM-dd format.")] DateOnly? startDate = null,
        [Description("End date in yyyy-MM-dd format.")] DateOnly? endDate = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used only when neither startDate nor endDate is given.")] string? period = null,
        [Description("Optional staff id to restrict to one person.")] Guid? staffId = null,
        [Description("Optional client id to restrict to one client.")] Guid? clientId = null,
        [Description("Optional project id to restrict to one project.")] Guid? projectId = null,
        [Description("Optional charge code, e.g. 'P1'.")] string? chargeCode = null,
        [Description("Optional activity name to restrict to one activity.")] string? activity = null,
        [Description("Optional task text to restrict to one task.")] string? task = null,
        [Description("Optional entry status: Unsubmitted, Accepted, Rejected, Resubmitted, or Submitted.")] string? status = null,
        [Description("Optional: true for invoiced entries only, false for not-yet-invoiced only.")] bool? invoiced = null,
        [Description("Optional: true for billable entries only, false for non-billable only.")] bool? billable = null,
        CancellationToken ct = default)
    {
        var parsedPeriod = McpToolSupport.ParsePeriod(period);

        // Explicit dates take precedence over period: ExportTimesV1 (via
        // GetTimesV1) overwrites StartDate/EndDate whenever Period is set.
        // A single bound is honored as an open-ended range. With neither
        // dates nor a period the export would include every time entry ever
        // recorded, so default to the current week.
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

        Abstractions.Enumerations.TimeStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<Abstractions.Enumerations.TimeStatus>(status, ignoreCase: true, out var parsed))
            {
                throw new McpException($"Parameter 'status' must be one of: Unsubmitted, Accepted, Rejected, Resubmitted, Submitted. Got '{status}'.");
            }

            parsedStatus = parsed;
        }

        var response = McpToolSupport.Unwrap(await _timeEntryService.ExportTimesV1(new ExportTimesV1.Request
        {
            StartDate = startDate,
            EndDate = endDate,
            Period = parsedPeriod,
            StaffId = staffId,
            ClientId = clientId,
            ProjectId = projectId,
            ChargeCode = string.IsNullOrWhiteSpace(chargeCode) ? null : chargeCode,
            Activity = string.IsNullOrWhiteSpace(activity) ? null : activity,
            Task = string.IsNullOrWhiteSpace(task) ? null : task,
            TimeStatus = parsedStatus,
            Invoiced = invoiced,
            Billable = billable,
            // Match the Angular time list default: newest entries first.
            SortBy = ExportTimesV1.SortColumn.Date,
            SortDirection = Abstractions.Enumerations.SortDirection.Desc
        }, ct));

        using var source = response.File;
        using var copy = new MemoryStream();
        await response.File.CopyToAsync(copy, ct);
        var bytes = copy.ToArray();
        return new ContentBlock[]
        {
            new TextContentBlock { Text = $"Time entries exported as {response.FileName}." },
            new EmbeddedResourceBlock
            {
                Resource = BlobResourceContents.FromBytes(bytes, $"hq://exports/{response.FileName}", response.ContentType)
            }
        };
    }
}