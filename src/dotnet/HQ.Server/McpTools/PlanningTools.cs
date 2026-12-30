using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.Plan;
using HQ.Abstractions.Points;
using HQ.Abstractions.Staff;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class PlanningTools
{
    private readonly PlanServiceV1 _planService;
    private readonly PointServiceV1 _pointService;

    public PlanningTools(PlanServiceV1 planService, PointServiceV1 pointService)
    {
        _planService = planService;
        _pointService = pointService;
    }

    [McpServerTool(Name = "get_plan", ReadOnly = true, UseStructuredContent = true), Description("Get a staff member's free-text plan for a date. Use search_staff first to resolve a person by name; use get_current_user for 'my' plan.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<GetPlanV1.Response> GetPlan(
        ClaimsPrincipal? user,
        [Description("Staff id returned by search_staff.")] Guid staffId,
        [Description("Date in yyyy-MM-dd format.")] DateOnly date,
        CancellationToken ct = default)
    {
        return McpToolSupport.Unwrap(await _planService.GetPlanV1(new GetPlanV1.Request
        {
            StaffId = staffId,
            Date = date
        }, ct));
    }

    [McpServerTool(Name = "get_previous_plan", ReadOnly = true, UseStructuredContent = true), Description("Get a staff member's most recent plan before a given date, for follow-up questions like 'what was my plan last week?'. Use search_staff first to resolve a person by name; use get_current_user for 'my' plan.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<PreviousPlanV1.Response> GetPreviousPlan(
        ClaimsPrincipal? user,
        [Description("Staff id returned by search_staff.")] Guid staffId,
        [Description("Date in yyyy-MM-dd format; the previous plan is the latest one dated before this.")] DateOnly date,
        CancellationToken ct = default)
    {
        return McpToolSupport.Unwrap(await _planService.PreviousPlanV1(new PreviousPlanV1.Request
        {
            StaffId = staffId,
            Date = date
        }, ct));
    }

    [McpServerTool(Name = "get_planning_points", ReadOnly = true, UseStructuredContent = true), Description("Get planning points (charge code / project assignments) for a date, optionally for one staff member. Omit staffId to see everyone's points for the date. Optional filters: search matches staff or project names, isCompleted restricts to completed/uncompleted points, projectManagerId restricts to points on projects managed by that person.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<GetPointSummaryV1.Response> GetPlanningPoints(
        ClaimsPrincipal? user,
        [Description("Date in yyyy-MM-dd format.")] DateOnly date,
        [Description("Optional staff id to restrict to one person.")] Guid? staffId = null,
        [Description("Optional name or partial name to search staff or projects by.")] string? search = null,
        [Description("Optional: true for completed points only, false for uncompleted only.")] bool? isCompleted = null,
        [Description("Optional project manager staff id to restrict to their projects.")] Guid? projectManagerId = null,
        CancellationToken ct = default)
    {
        var response = McpToolSupport.Unwrap(await _pointService.GetPointSummaryV1(new GetPointSummaryV1.Request
        {
            Date = date,
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            IsCompleted = isCompleted,
            ProjectManagerId = projectManagerId
        }, ct));

        if (staffId.HasValue)
        {
            response.Staff = response.Staff
                .Where(s => s.StaffId == staffId.Value)
                .ToList();

            // The service computes these from the unfiltered set, so recompute
            // them to match the filtered Staff list.
            response.TotalPoints = response.Staff.Sum(t => t.Points.Where(x => x.ChargeCodeId.HasValue).Count());
            response.EmptyPoints = response.Staff.Count * 10 - response.TotalPoints;
        }

        return response;
    }
}