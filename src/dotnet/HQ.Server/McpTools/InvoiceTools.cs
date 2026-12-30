using System.ComponentModel;
using System.Security.Claims;

using HQ.Abstractions.Clients;
using HQ.Abstractions.Invoices;
using HQ.Server.Authorization;
using HQ.Server.Invoices;
using HQ.Server.Services;

using Microsoft.AspNetCore.Authorization;

using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

public record InvoiceListResponse(long? Total, List<GetInvoicesV1.Record> Records);

[McpServerToolType]
public class InvoiceTools
{
    private readonly InvoicesServiceV1 _invoicesService;
    private readonly ClientServiceV1 _clientService;

    public InvoiceTools(InvoicesServiceV1 invoicesService, ClientServiceV1 clientService)
    {
        _invoicesService = invoicesService;
        _clientService = clientService;
    }

    [McpServerTool(Name = "list_invoices", ReadOnly = true, UseStructuredContent = true), Description("List invoices, optionally filtered by search text, client, period, or date range. Returns records plus total (the full match count). Use search_clients first to resolve a client name to an id. To page, call again with skip increased by limit while skip + returned records < total.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<InvoiceListResponse> ListInvoices(
        ClaimsPrincipal? user,
        [Description("Optional search text, e.g. client name or invoice number.")] string? search = null,
        [Description("Optional client id to restrict to one client.")] Guid? clientId = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used only when neither startDate nor endDate is given.")] string? period = null,
        [Description("Optional start date in yyyy-MM-dd format.")] DateOnly? startDate = null,
        [Description("Optional end date in yyyy-MM-dd format.")] DateOnly? endDate = null,
        [Description("Number of matching results to skip (for paging). Defaults to 0.")] int skip = 0,
        [Description("Maximum number of results to return. Defaults to 25.")] int limit = 25,
        CancellationToken ct = default)
    {
        // Explicit dates take precedence over period: GetInvoicesV1
        // overwrites StartDate/EndDate whenever Period is set. A single
        // bound is honored as an open-ended range.
        var parsedPeriod = McpToolSupport.ParsePeriod(period);
        if (startDate.HasValue || endDate.HasValue)
        {
            parsedPeriod = null;
        }

        var response = McpToolSupport.Unwrap(await _invoicesService.GetInvoicesV1(new GetInvoicesV1.Request
        {
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            clientId = clientId,
            Period = parsedPeriod,
            StartDate = startDate,
            EndDate = endDate,
            Skip = Math.Max(skip, 0),
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return new InvoiceListResponse(Total: response.Total, Records: response.Records.ToList());
    }

    [McpServerTool(Name = "get_invoice_details", ReadOnly = true, UseStructuredContent = true), Description("Get one invoice in full: totals, hour breakdowns, and the per-charge-code breakdown. Use list_invoices first to find the invoice id.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<GetInvoiceDetailsV1.Response> GetInvoiceDetails(
        ClaimsPrincipal? user,
        [Description("Invoice id returned by list_invoices.")] Guid invoiceId,
        CancellationToken ct = default)
    {
        return McpToolSupport.Unwrap(await _invoicesService.GetInvoiceDetailsV1(new GetInvoiceDetailsV1.Request
        {
            Id = invoiceId
        }, ct));
    }

    [McpServerTool(Name = "get_client_invoice_summary", ReadOnly = true, UseStructuredContent = true), Description("Get invoiced totals for a client: month-to-date, last month, year-to-date, and all time. Use search_clients first to resolve a client name to an id.")]
    [Authorize(Policy = HQAuthorizationPolicies.Staff)]
    public async Task<GetClientInvoiceSummaryV1.Response> GetClientInvoiceSummary(
        ClaimsPrincipal? user,
        [Description("Client id returned by search_clients.")] Guid clientId,
        CancellationToken ct = default)
    {
        return McpToolSupport.Unwrap(await _clientService.GetClientInvoiceSummaryV1(new GetClientInvoiceSummaryV1.Request
        {
            Id = clientId
        }, ct)) ?? throw new McpException($"Client {clientId} was not found.");
    }
}