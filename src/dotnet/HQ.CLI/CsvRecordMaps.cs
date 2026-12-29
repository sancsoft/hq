using CsvHelper;

using HQ.Abstractions.ChargeCodes;
using HQ.Abstractions.Clients;
using HQ.Abstractions.Projects;
using HQ.Abstractions.Quotes;
using HQ.Abstractions.Staff;
using HQ.Abstractions.Times;

namespace HQ.CLI;

// CsvHelper 34 dropped ClassMap; these maps register the record types
// OutputHelper writes as CSV. A map class only carries attributes for the
// members it lists; members without a stand-in are mapped as usual (by
// property name, in declaration order), so these maps stay empty except
// where a member needs an attribute.
[CsvRecordMap(typeof(GetQuotesV1.Record))]
public partial class GetQuotesCsvMap
{
}

[CsvRecordMap(typeof(GetStaffV1.Record))]
public partial class GetStaffCsvMap
{
}

[CsvRecordMap(typeof(GetClientsV1.Record))]
public partial class GetClientsCsvMap
{
}

[CsvRecordMap(typeof(GetTimesV1.Record))]
public partial class GetTimesCsvMap
{
}

[CsvRecordMap(typeof(GetChargeCodesV1.Record))]
public partial class GetChargeCodesCsvMap
{
    // A List<T> member cannot be written as a CSV field; omit it, as CsvHelper 33 did.
    [CsvIgnore] public List<GetChargeCodesV1.Activity>? Activities { get; set; }
}

[CsvRecordMap(typeof(GetProjectsV1.Record))]
public partial class GetProjectsCsvMap
{
}