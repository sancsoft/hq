using System.ComponentModel;

using HQ.Abstractions.ChargeCodes;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class ChargeCodeTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ChargeCodeServiceV1 _chargeCodeService;

    public ChargeCodeTools(IHttpContextAccessor httpContextAccessor, ChargeCodeServiceV1 chargeCodeService)
    {
        _httpContextAccessor = httpContextAccessor;
        _chargeCodeService = chargeCodeService;
    }

    [McpServerTool(Name = "list_charge_codes", ReadOnly = true), Description("List charge codes, optionally filtered by search text, project, client, billable/active state, or staff member (which surfaces codes for projects the person is rostered on first). Use search_projects / search_clients / search_staff first to resolve ids. Charge codes are what time entries are recorded against.")]
    public async Task<string> ListChargeCodes(
        [Description("Optional code or name text to search for.")] string? search = null,
        [Description("Optional project id (GUID) to restrict to one project.")] string? projectId = null,
        [Description("Optional client id (GUID) to restrict to one client.")] string? clientId = null,
        [Description("Optional: true for billable codes only, false for non-billable only.")] bool? billable = null,
        [Description("Optional: true for active codes only, false for inactive only.")] bool? active = null,
        [Description("Optional staff id (GUID); codes for projects the person is rostered on are listed first.")] string? staffId = null,
        [Description("Maximum number of results to return. Defaults to 25.")] int limit = 25,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _chargeCodeService.GetChargeCodesV1(new GetChargeCodesV1.Request
        {
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            ProjectId = McpToolSupport.ParseGuid(projectId, "projectId"),
            ClientId = McpToolSupport.ParseGuid(clientId, "clientId"),
            Billable = billable,
            Active = active,
            StaffId = McpToolSupport.ParseGuid(staffId, "staffId"),
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return McpToolSupport.ToJson(response.Records);
    }
}