using System.ComponentModel;

using HQ.Abstractions.Clients;
using HQ.Abstractions.Invoices;
using HQ.Server.Invoices;
using HQ.Server.Services;

using Microsoft.AspNetCore.Http;

using ModelContextProtocol.Server;

namespace HQ.Server.McpTools;

[McpServerToolType]
public class InvoiceTools
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly InvoicesServiceV1 _invoicesService;
    private readonly ClientServiceV1 _clientService;

    public InvoiceTools(IHttpContextAccessor httpContextAccessor, InvoicesServiceV1 invoicesService, ClientServiceV1 clientService)
    {
        _httpContextAccessor = httpContextAccessor;
        _invoicesService = invoicesService;
        _clientService = clientService;
    }

    [McpServerTool(Name = "list_invoices", ReadOnly = true), Description("List invoices, optionally filtered by search text, client, period, or date range. Use search_clients first to resolve a client name to an id.")]
    public async Task<string> ListInvoices(
        [Description("Optional search text, e.g. client name or invoice number.")] string? search = null,
        [Description("Optional client id (GUID) to restrict to one client.")] string? clientId = null,
        [Description("Period name: Week, LastWeek, Month, LastMonth, Quarter, Year, or Today. Used when startDate/endDate are not both given.")] string? period = null,
        [Description("Optional start date in yyyy-MM-dd format.")] string? startDate = null,
        [Description("Optional end date in yyyy-MM-dd format.")] string? endDate = null,
        [Description("Maximum number of results to return. Defaults to 25.")] int limit = 25,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _invoicesService.GetInvoicesV1(new GetInvoicesV1.Request
        {
            Search = string.IsNullOrWhiteSpace(search) ? null : search,
            clientId = McpToolSupport.ParseGuid(clientId, "clientId"),
            Period = McpToolSupport.ParsePeriod(period),
            StartDate = McpToolSupport.ParseDate(startDate, "startDate"),
            EndDate = McpToolSupport.ParseDate(endDate, "endDate"),
            Take = Math.Clamp(limit, 1, 100)
        }, ct));

        return McpToolSupport.ToJson(response.Records);
    }

    [McpServerTool(Name = "get_invoice_details", ReadOnly = true), Description("Get one invoice in full: totals, hour breakdowns, and the per-charge-code breakdown. Use list_invoices first to find the invoice id.")]
    public async Task<string> GetInvoiceDetails(
        [Description("Invoice id (GUID) returned by list_invoices.")] string invoiceId,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _invoicesService.GetInvoiceDetailsV1(new GetInvoiceDetailsV1.Request
        {
            Id = McpToolSupport.RequireGuid(invoiceId, "invoiceId")
        }, ct));

        return McpToolSupport.ToJson(response);
    }

    [McpServerTool(Name = "get_client_invoice_summary", ReadOnly = true), Description("Get invoiced totals for a client: month-to-date, last month, year-to-date, and all time. Use search_clients first to resolve a client name to an id.")]
    public async Task<string> GetClientInvoiceSummary(
        [Description("Client id (GUID) returned by search_clients.")] string clientId,
        CancellationToken ct = default)
    {
        McpToolSupport.RequireStaffRole(_httpContextAccessor);

        var response = McpToolSupport.Unwrap(await _clientService.GetClientInvoiceSummaryV1(new GetClientInvoiceSummaryV1.Request
        {
            Id = McpToolSupport.RequireGuid(clientId, "clientId")
        }, ct));

        return McpToolSupport.ToJson(response);
    }
}