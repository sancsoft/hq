using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.ChargeCodes;
using HQ.Server.Authorization;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

public record ChargeCodeListResponse(long? Total, List<GetChargeCodesV1.Record> Records);

[McpServerToolType]
public class ChargeCodeTools
{
    private readonly ChargeCodeServiceV1 _chargeCodeService;

    public ChargeCodeTools(ChargeCodeServiceV1 chargeCodeService)
    {
        _chargeCodeService = chargeCodeService;
    }

    [McpServerTool(Name = "list_charge_codes", ReadOnly = true, UseStructuredContent = true), Description("List charge codes, optionally filtered by search text, project, client, billable/active state, or staff member (which surfaces codes for projects the person is rostered on first). Returns records plus total (the full match count). Use search_projects / search_clients / search_staff first to resolve ids. Charge codes are what time entries are recorded against. To page, call again with skip increased by limit while skip + returned records < total.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<ChargeCodeListResponse> ListChargeCodes(
        ClaimsPrincipal? user,
        [Description("Optional code or name text to search for.")] string? search = null,
        [Description("Optional project id to restrict to one project.")] Guid? projectId = null,
        [Description("Optional client id to restrict to one client.")] Guid? clientId = null,
        [Description("Optional: true for billable codes only, false for non-billable only.")] bool? billable = null,
        [Description("Optional: true for active codes only, false for inactive only.")] bool? active = null,
        [Description("Optional staff id; codes for projects the person is rostered on are listed first.")] Guid? staffId = null,
        [Description("Number of matching results to skip (for paging). Defaults to 0.")] int skip = 0,
        [Description("Maximum number of results to return. Defaults to 25.")] int limit = 25,
        CancellationToken ct = default)
    {
        var response = McpToolSupport.Unwrap(await _chargeCodeService.GetChargeCodesV1(new GetChargeCodesV1.Request
        {
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            ProjectId = projectId,
            ClientId = clientId,
            Billable = billable,
            Active = active,
            StaffId = staffId,
            Skip = Math.Max(skip, 0),
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return new ChargeCodeListResponse(Total: response.Total, Records: response.Records.ToList());
    }
}