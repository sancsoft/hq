namespace HQ.Abstractions.Times;

public class SummarizeTimeEntriesV1
{
    public class Request
    {
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public Enumerations.Period? Period { get; set; }
        public GroupBy GroupBy { get; set; } = GroupBy.Project;
        public Guid? ProjectId { get; set; }
        public Guid? ClientId { get; set; }
        public Guid? StaffId { get; set; }
        public string? ChargeCode { get; set; }
        public bool? Invoiced { get; set; }
        public bool? Billable { get; set; }
    }

    public enum GroupBy
    {
        Project = 1,
        Client = 2,
        Staff = 3,
        ChargeCode = 4,
        Day = 5,
        Activity = 6,
        Task = 7
    }

    public class Response
    {
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        public GroupBy GroupBy { get; set; }
        public decimal TotalHours { get; set; }
        public decimal BillableHours { get; set; }
        public decimal AcceptedHours { get; set; }
        public List<Group> Groups { get; set; } = new();
    }

    public class Group
    {
        public Guid? Id { get; set; }
        public string Name { get; set; } = null!;
        public decimal Hours { get; set; }
        public decimal BillableHours { get; set; }
        public decimal AcceptedHours { get; set; }
        public int EntryCount { get; set; }
    }
}