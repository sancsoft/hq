using System.Formats.Asn1;
using System.Globalization;

using CsvHelper;

using FluentResults;

using HQ.Abstractions;
using HQ.Abstractions.Clients;
using HQ.Abstractions.Enumerations;
using HQ.Abstractions.Projects;
using HQ.Server.Data;
using HQ.Server.Data.Models;

using Microsoft.EntityFrameworkCore;

namespace HQ.Server.Services;

public class ClientServiceV1
{
    private readonly HQDbContext _context;

    public ClientServiceV1(HQDbContext context)
    {
        _context = context;
    }

    public async Task<Result<UpsertClientV1.Response>> UpsertClientV1(UpsertClientV1.Request request, CancellationToken ct = default)
    {
        var validationResult = Result.Merge(
            Result.FailIf(string.IsNullOrEmpty(request.Name), "Name is required."),
            Result.FailIf(await _context.Clients.AnyAsync(t => t.Id != request.Id && t.Name == request.Name, ct), "Name must be unique.")
        );

        if (validationResult.IsFailed)
        {
            return validationResult;
        }

        var client = await _context.Clients.FindAsync(request.Id);
        if (client == null)
        {
            client = new();
            _context.Clients.Add(client);
        }

        client.Name = request.Name;
        client.OfficialName = request.OfficialName;
        client.BillingEmail = request.BillingEmail;
        client.HourlyRate = request.HourlyRate;

        await _context.SaveChangesAsync(ct);

        return new UpsertClientV1.Response()
        {
            Id = client.Id
        };
    }

    public async Task<Result<DeleteClientV1.Response?>> DeleteClientV1(DeleteClientV1.Request request, CancellationToken ct = default)
    {
        var client = await _context.Clients.FindAsync(request.Id, ct);
        if (client == null)
        {
            return Result.Ok<DeleteClientV1.Response?>(null);
        }

        _context.Clients.Remove(client);

        await _context.SaveChangesAsync(ct);

        return new DeleteClientV1.Response();
    }

    public async Task<Result<GetClientsV1.Response>> GetClientsV1(GetClientsV1.Request request, CancellationToken ct = default)
    {
        var records = _context.Clients
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .AsQueryable();

        if (!string.IsNullOrEmpty(request.Search))
        {
            records = records.Where(t =>
                t.Name.ToLower().Contains(request.Search.ToLower()) ||
                t.OfficialName != null && t.OfficialName.ToLower().Contains(request.Search.ToLower()) ||
                t.BillingEmail != null && t.BillingEmail.ToLower().Contains(request.Search.ToLower())
            );
        }

        if (request.Id.HasValue)
        {
            records = records.Where(t => t.Id == request.Id.Value);
        }

        var total = await records.CountAsync(ct);

        IOrderedQueryable<Client> sortedRecords = request.SortDirection == SortDirection.Asc
            ? request.SortBy switch
            {
                Abstractions.Clients.GetClientsV1.SortColumn.CreatedAt => records.OrderBy(t => t.CreatedAt),
                Abstractions.Clients.GetClientsV1.SortColumn.Name => records.OrderBy(t => t.Name.ToLower()),
                Abstractions.Clients.GetClientsV1.SortColumn.HourlyRate => records.OrderBy(t => t.HourlyRate),
                Abstractions.Clients.GetClientsV1.SortColumn.BillingEmail => records.OrderBy(t => t.BillingEmail!.ToLower()),
                Abstractions.Clients.GetClientsV1.SortColumn.OfficialName => records.OrderBy(t => t.OfficialName!.ToLower()),
                _ => records.OrderBy(t => t.Id),
            }
            : request.SortBy switch
            {
                Abstractions.Clients.GetClientsV1.SortColumn.CreatedAt => records.OrderByDescending(t => t.CreatedAt),
                Abstractions.Clients.GetClientsV1.SortColumn.Name => records.OrderByDescending(t => t.Name.ToLower()),
                Abstractions.Clients.GetClientsV1.SortColumn.HourlyRate => records.OrderByDescending(t => t.HourlyRate),
                Abstractions.Clients.GetClientsV1.SortColumn.BillingEmail => records.OrderByDescending(t => t.BillingEmail!.ToLower()),
                Abstractions.Clients.GetClientsV1.SortColumn.OfficialName => records.OrderByDescending(t => t.OfficialName!.ToLower()),
                _ => records.OrderByDescending(t => t.Id),
            };

        records = sortedRecords.ThenBy(t => t.Id);

        if (request.Skip.HasValue)
        {
            records = records.Skip(request.Skip.Value);
        }

        if (request.Take.HasValue)
        {
            records = records.Take(request.Take.Value);
        }

        var mapped = records.Select(t => new GetClientsV1.Record()
        {
            Id = t.Id,
            Name = t.Name,
            OfficialName = t.OfficialName,
            BillingEmail = t.BillingEmail,
            HourlyRate = t.HourlyRate,
        });

        var response = new GetClientsV1.Response()
        {
            Records = await mapped.ToListAsync(ct),
            Total = total
        };

        return response;
    }

    public async Task<Result<ImportClientsV1.Response>> ImportClientsV1(ImportClientsV1.Request request, CancellationToken ct = default)
    {
        var options = new CsvReaderOptions
        {
            FormatProvider = CultureInfo.InvariantCulture,
            HasHeader = true,
            TrimWhitespace = true,
        };

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        using var reader = new StreamReader(request.File);
        using var csv = CsvReader.Create(reader, options, leaveOpen: false);

        var allClients = await _context.Clients.ToListAsync(ct);
        var clientsById = allClients.ToDictionary(t => t.Id);

        var records = csv.GetRecords<UpsertClientV1.Request>()
            .OrderByDescending(t => t.Id.HasValue)
            .ToList();

        var created = 0;
        var updated = 0;

        foreach (var record in records)
        {
            // TODO: Validate

            Client client;
            if (record.Id.HasValue && clientsById.ContainsKey(record.Id.Value))
            {
                client = clientsById[record.Id.Value];
                updated++;
            }
            else
            {
                client = new();
                _context.Clients.Add(client);

                created++;
            }

            client.Name = record.Name;
            client.OfficialName = record.OfficialName;
            client.BillingEmail = record.BillingEmail;
            client.HourlyRate = record.HourlyRate;

            clientsById[client.Id] = client;
        }

        await _context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new ImportClientsV1.Response()
        {
            Created = created,
            Updated = updated
        };
    }

    public async Task<Result<GetClientInvoiceSummaryV1.Response?>> GetClientInvoiceSummaryV1(GetClientInvoiceSummaryV1.Request request, CancellationToken ct = default)
    {
        var currentMonthStartDate = DateOnly.FromDateTime(DateTime.Today).GetPeriodStartDate(Period.Month);
        var lastMonthStartDate = DateOnly.FromDateTime(DateTime.Today).GetPeriodStartDate(Period.LastMonth);
        var lastMonthEndDate = DateOnly.FromDateTime(DateTime.Today).GetPeriodEndDate(Period.LastMonth);
        var currentYearStartDate = DateOnly.FromDateTime(DateTime.Today).GetPeriodStartDate(Period.Year);

        var response = await _context.Clients
            .Where(t => t.Id == request.Id)
            .Select(client => new GetClientInvoiceSummaryV1.Response()
            {
                MonthToDate = client.Invoices.Where(t => t.Date >= currentMonthStartDate).Sum(t => t.Total),
                LastMonthToDate = client.Invoices.Where(t => t.Date >= lastMonthStartDate && t.Date <= lastMonthEndDate).Sum(t => t.Total),
                YearToDate = client.Invoices.Where(t => t.Date >= currentYearStartDate).Sum(t => t.Total),
                AllTimeToDate = client.Invoices.Sum(t => t.Total)
            })
            .SingleOrDefaultAsync(ct);

        return response;
    }
}