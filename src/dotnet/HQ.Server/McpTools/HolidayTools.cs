using System.ComponentModel;

using HQ.Abstractions.Holiday;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class HolidayTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly HolidayServiceV1 _holidayService;

    public HolidayTools(IHttpContextAccessor httpContextAccessor, HolidayServiceV1 holidayService)
    {
        _httpContextAccessor = httpContextAccessor;
        _holidayService = holidayService;
    }

    [McpServerTool(Name = "list_holidays", ReadOnly = true), Description("List holidays, optionally filtered by search text, a specific date, upcoming-only, or jurisdiction. Use this to answer 'is X a holiday?' or to check upcoming holidays when planning work.")]
    public async Task<string> ListHolidays(
        [Description("Optional name text to search for.")] string? search = null,
        [Description("Optional date in yyyy-MM-dd format; returns holidays on that date.")] string? date = null,
        [Description("Optional: true to return only upcoming holidays.")] bool? upcomingOnly = null,
        [Description("Optional jurisdiction: USA or Colombia.")] string? jurisdiction = null,
        [Description("Maximum number of results to return. Defaults to 25.")] int limit = 25,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        Abstractions.Enumerations.Jurisdiciton? parsedJurisdiction = null;
        if (!string.IsNullOrWhiteSpace(jurisdiction))
        {
            if (!Enum.TryParse<Abstractions.Enumerations.Jurisdiciton>(jurisdiction, ignoreCase: true, out var parsed))
            {
                throw new ArgumentException($"Parameter 'jurisdiction' must be one of: USA, Colombia. Got '{jurisdiction}'.");
            }

            parsedJurisdiction = parsed;
        }

        var response = McpToolSupport.Unwrap(await _holidayService.GetHolidayV1(new GetHolidayV1.Request
        {
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            Date = McpToolSupport.ParseDate(date, "date"),
            UpcomingOnly = upcomingOnly,
            Jurisdiciton = parsedJurisdiction,
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return McpToolSupport.ToJson(response.Records);
    }
}