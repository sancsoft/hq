using CsvHelper;

using HQ.Abstractions.Enumerations;

namespace HQ.Server;

// Dedicated CSV shape for the time export, replacing the previous
// ExportTimeClassMap over GetTimesV1.Record (whose other members are not exported).
[CsvRecord]
public partial class ExportTimeCsvRecord
{
    [CsvColumn("Date")]
    public DateOnly Date { get; set; }

    [CsvColumn("Staff")]
    public string? StaffName { get; set; }

    [CsvColumn("Client")]
    public string? ClientName { get; set; }

    [CsvColumn("Project")]
    public string? ProjectName { get; set; }

    [CsvColumn("ChargeCode")]
    public string ChargeCode { get; set; } = null!;

    [CsvColumn("Billable"), CsvBooleanValues("Y", "N")]
    public bool Billable { get; set; }

    [CsvColumn("Activity")]
    public string? ActivityName { get; set; }

    [CsvColumn("Task")]
    public string? Task { get; set; }

    [CsvColumn("Hours")]
    public decimal Hours { get; set; }

    [CsvColumn("AcceptedHours")]
    public decimal? BillableHours { get; set; }

    [CsvColumn("InvoicedHours")]
    public decimal? InvoicedHours { get; set; }

    [CsvColumn("Invoice")]
    public string? InvoiceNumber { get; set; }

    [CsvColumn("AcceptedBy")]
    public string? HoursApprovedBy { get; set; }

    [CsvColumn("Description")]
    public string? Description { get; set; }

    [CsvColumn("Status")]
    public TimeStatus Status { get; set; }
}