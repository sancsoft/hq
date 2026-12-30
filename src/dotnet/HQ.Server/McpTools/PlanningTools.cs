using System.ComponentModel;

using HQ.Abstractions.Plan;
using HQ.Abstractions.Points;
using HQ.Abstractions.Staff;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class PlanningTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly PlanServiceV1 _planService;
    private readonly PointServiceV1 _pointService;

    public PlanningTools(IHttpContextAccessor httpContextAccessor, PlanServiceV1 planService, PointServiceV1 pointService)
    {
        _httpContextAccessor = httpContextAccessor;
        _planService = planService;
        _pointService = pointService;
    }

    [McpServerTool(Name = "get_plan", ReadOnly = true), Description("Get a staff member's free-text plan for a date. Use search_staff first to resolve a person by name; use get_current_user for 'my' plan.")]
    public async Task<string> GetPlan(
        [Description("Staff id (GUID) returned by search_staff.")] string staffId,
        [Description("Date in yyyy-MM-dd format.")] string date,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _planService.GetPlanV1(new GetPlanV1.Request
        {
            StaffId = McpToolSupport.RequireGuid(staffId, "staffId"),
            Date = McpToolSupport.RequireDate(date, "date")
        }, ct));

        return McpToolSupport.ToJson(response);
    }

    [McpServerTool(Name = "get_previous_plan", ReadOnly = true), Description("Get a staff member's most recent plan before a given date, for follow-up questions like 'what was my plan last week?'. Use search_staff first to resolve a person by name; use get_current_user for 'my' plan.")]
    public async Task<string> GetPreviousPlan(
        [Description("Staff id (GUID) returned by search_staff.")] string staffId,
        [Description("Date in yyyy-MM-dd format; the previous plan is the latest one dated before this.")] string date,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _planService.PreviousPlanV1(new PreviousPlanV1.Request
        {
            StaffId = McpToolSupport.RequireGuid(staffId, "staffId"),
            Date = McpToolSupport.RequireDate(date, "date")
        }, ct));

        return McpToolSupport.ToJson(response);
    }

    [McpServerTool(Name = "get_planning_points", ReadOnly = true), Description("Get planning points (charge code / project assignments) for a date, optionally for one staff member. Omit staffId to see everyone's points for the date. Optional filters: search matches staff or project names, isCompleted restricts to completed/uncompleted points, projectManagerId restricts to points on projects managed by that person.")]
    public async Task<string> GetPlanningPoints(
        [Description("Date in yyyy-MM-dd format.")] string date,
        [Description("Optional staff id (GUID) to restrict to one person.")] string? staffId = null,
        [Description("Optional name or partial name to search staff or projects by.")] string? search = null,
        [Description("Optional: true for completed points only, false for uncompleted only.")] bool? isCompleted = null,
        [Description("Optional project manager staff id (GUID) to restrict to their projects.")] string? projectManagerId = null,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _pointService.GetPointSummaryV1(new GetPointSummaryV1.Request
        {
            Date = McpToolSupport.RequireDate(date, "date"),
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            IsCompleted = isCompleted,
            ProjectManagerId = McpToolSupport.ParseGuid(projectManagerId, "projectManagerId")
        }, ct));

        var parsedStaffId = McpToolSupport.ParseGuid(staffId, "staffId");
        if (parsedStaffId.HasValue)
        {
            response.Staff = response.Staff
                .Where(s => s.StaffId == parsedStaffId.Value)
                .ToList();
        }

        return McpToolSupport.ToJson(response);
    }
}