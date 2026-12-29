using CsvHelper;

using HQ.Abstractions.Clients;
using HQ.Abstractions.Enumerations;
using HQ.Abstractions.Holiday;
using HQ.Abstractions.Projects;
using HQ.Abstractions.Quotes;
using HQ.Abstractions.Staff;
using HQ.Abstractions.Users;

namespace HQ.Server;

// CsvHelper 34 dropped ClassMap; these maps register the DTOs it reads/writes.
// Import maps mark every column optional to preserve the previous
// MissingFieldFound/HeaderValidated = null behaviour (missing columns use defaults).
// Optional is about a missing header column, not an empty field, so it is
// needed for nullable members too: nullability only makes an empty field
// read as null. Every member needs a stand-in here, since members without
// one are mapped as required.

[CsvRecordMap(typeof(UpsertClientV1.Request))]
public partial class UpsertClientCsvMap
{
    [CsvColumn(Optional = true)] public Guid? Id { get; set; }
    [CsvColumn(Optional = true)] public string Name { get; set; } = null!;
    [CsvColumn(Optional = true)] public string? OfficialName { get; set; }
    [CsvColumn(Optional = true)] public string? BillingEmail { get; set; }
    [CsvColumn(Optional = true)] public decimal? HourlyRate { get; set; }
}

[CsvRecordMap(typeof(UpsertHolidayV1.Request))]
public partial class UpsertHolidayCsvMap
{
    [CsvColumn(Optional = true)] public Guid? Id { get; set; }
    [CsvColumn(Optional = true)] public string Name { get; set; } = null!;
    [CsvColumn(Optional = true)] public Jurisdiciton Jurisdiciton { get; set; }
    [CsvColumn(Optional = true)] public DateOnly Date { get; set; }
}

[CsvRecordMap(typeof(UpsertProjectV1.Request))]
public partial class UpsertProjectCsvMap
{
    [CsvColumn(Optional = true)] public Guid? Id { get; set; }
    [CsvColumn(Optional = true)] public Guid ClientId { get; set; }
    [CsvColumn(Optional = true)] public Guid? ProjectManagerId { get; set; }
    [CsvColumn(Optional = true)] public string Name { get; set; } = null!;
    [CsvColumn(Optional = true)] public Guid? QuoteId { get; set; }
    [CsvColumn(Optional = true)] public decimal HourlyRate { get; set; }
    [CsvColumn(Optional = true)] public decimal BookingHours { get; set; }
    [CsvColumn(Optional = true)] public Period BookingPeriod { get; set; }
    [CsvColumn(Optional = true)] public DateOnly? StartDate { get; set; }
    [CsvColumn(Optional = true)] public DateOnly? EndDate { get; set; }
    [CsvColumn(Optional = true)] public ProjectType Type { get; set; }
    [CsvColumn(Optional = true)] public bool Billable { get; set; }
    [CsvColumn(Optional = true)] public ProjectStatus Status { get; set; }
    [CsvColumn(Optional = true)] public Decimal? TimeEntryMaxHours { get; set; }
    [CsvColumn(Optional = true)] public decimal? TotalHours { get; set; }
    [CsvColumn(Optional = true)] public int? ProjectNumber { get; set; }
    [CsvColumn(Optional = true)] public TaskRequirement TaskRequirement { get; set; }
}

[CsvRecordMap(typeof(ImportQuotesV1.Record))]
public partial class ImportQuotesCsvMap
{
    [CsvColumn(Optional = true)] public Guid? Id { get; set; }
    [CsvColumn(Optional = true)] public Guid ClientId { get; set; }
    [CsvColumn(Optional = true)] public string Name { get; set; } = null!;
    [CsvColumn(Optional = true)] public string? Description { get; set; }
    [CsvColumn(Optional = true)] public decimal Value { get; set; }
    [CsvColumn(Optional = true)] public ProjectStatus Status { get; set; }
    [CsvColumn(Optional = true)] public DateOnly Date { get; set; }
    [CsvColumn(Optional = true)] public int? QuoteNumber { get; set; }
    [CsvColumn(Optional = true)] public string? ClientName { get; set; }
}

[CsvRecordMap(typeof(UpsertStaffV1.Request))]
public partial class UpsertStaffCsvMap
{
    [CsvColumn(Optional = true)] public Guid? Id { get; set; }
    [CsvColumn(Optional = true)] public string Name { get; set; } = null!;
    [CsvColumn(Optional = true)] public int WorkHours { get; set; }
    [CsvColumn(Optional = true)] public int VacationHours { get; set; }
    [CsvColumn(Optional = true)] public Jurisdiciton Jurisdiciton { get; set; }
    [CsvColumn(Optional = true)] public DateOnly? StartDate { get; set; }
    [CsvColumn(Optional = true)] public DateOnly? EndDate { get; set; }
    [CsvColumn(Optional = true)] public string? FirstName { get; set; }
    [CsvColumn(Optional = true)] public string? LastName { get; set; }
    [CsvColumn(Optional = true)] public bool CreateUser { get; set; }
    [CsvColumn(Optional = true)] public string Email { get; set; } = null!;
    [CsvColumn(Optional = true)] public DateOnly? TimeEntryCutOffDate { get; set; }
}

// CsvHelper 34 maps must be assembly-accessible, so this record (previously
// nested in UserServiceV1) lives at top level in this assembly.
internal class ImportUserRecord : UpsertUserV1.Request
{
    public string? StaffName { get; set; }
}

[CsvRecordMap(typeof(ImportUserRecord))]
public partial class ImportUserCsvMap
{
    [CsvColumn(Optional = true)] public Guid? Id { get; set; }
    [CsvColumn(Optional = true)] public string? FirstName { get; set; }
    [CsvColumn(Optional = true)] public string? LastName { get; set; }
    [CsvColumn(Optional = true)] public string Email { get; set; } = null!;
    [CsvColumn(Optional = true)] public Guid? StaffId { get; set; }
    [CsvColumn(Optional = true)] public bool Enabled { get; set; }
    [CsvColumn(Optional = true)] public bool IsStaff { get; set; }
    [CsvColumn(Optional = true)] public bool IsManager { get; set; }
    [CsvColumn(Optional = true)] public bool IsPartner { get; set; }
    [CsvColumn(Optional = true)] public bool IsExecutive { get; set; }
    [CsvColumn(Optional = true)] public bool IsAdministrator { get; set; }
    [CsvColumn(Optional = true)] public string? StaffName { get; set; }
}