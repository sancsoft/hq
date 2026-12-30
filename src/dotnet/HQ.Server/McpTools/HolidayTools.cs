using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.Holiday;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class HolidayTools
{
    private readonly HolidayServiceV1 _holidayService;

    public HolidayTools(HolidayServiceV1 holidayService)
    {
        _holidayService = holidayService;
    }

    [McpServerTool(Name = "list_holidays", ReadOnly = true, UseStructuredContent = true), Description("List holidays, optionally filtered by search text, a specific date, upcoming-only, or jurisdiction. Use this to answer 'is X a holiday?' or to check upcoming holidays when planning work.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<List<GetHolidayV1.Record>> ListHolidays(
        ClaimsPrincipal? user,
        [Description("Optional name text to search for.")] string? search = null,
        [Description("Optional date in yyyy-MM-dd format; returns holidays on that date.")] DateOnly? date = null,
        [Description("Optional: true to return only upcoming holidays.")] bool? upcomingOnly = null,
        [Description("Optional jurisdiction: USA or Colombia.")] string? jurisdiction = null,
        [Description("Maximum number of results to return. Defaults to 25.")] int limit = 25,
        CancellationToken ct = default)
    {
        Abstractions.Enumerations.Jurisdiciton? parsedJurisdiction = null;
        if (!string.IsNullOrWhiteSpace(jurisdiction))
        {
            if (!Enum.TryParse<Abstractions.Enumerations.Jurisdiciton>(jurisdiction, ignoreCase: true, out var parsed))
            {
                throw new McpException($"Parameter 'jurisdiction' must be one of: USA, Colombia. Got '{jurisdiction}'.");
            }

            parsedJurisdiction = parsed;
        }

        var response = McpToolSupport.Unwrap(await _holidayService.GetHolidayV1(new GetHolidayV1.Request
        {
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            Date = date,
            UpcomingOnly = upcomingOnly,
            Jurisdiciton = parsedJurisdiction,
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return response.Records.ToList();
    }
}