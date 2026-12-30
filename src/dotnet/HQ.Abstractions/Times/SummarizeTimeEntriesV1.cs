namespace HQ.Abstractions.Times;

public class SummarizeTimeEntriesV1
{
    public class Request
    {
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public Enumerations.Period? Period { get; set; }
        /// <summary>
        /// Dimensions to group by, in order (first dimension is primary).
        /// At least one, no duplicates.
        /// </summary>
        public List<GroupBy> GroupBy { get; set; } = new() { SummarizeTimeEntriesV1.GroupBy.Project };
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
        public List<GroupBy> GroupBy { get; set; } = new();
        public decimal TotalHours { get; set; }
        public decimal BillableHours { get; set; }
        public decimal AcceptedHours { get; set; }
        public List<Group> Groups { get; set; } = new();
    }

    public class Group
    {
        /// <summary>
        /// One entry per requested dimension, in the order requested.
        /// </summary>
        public List<GroupKey> Keys { get; set; } = new();
        public decimal Hours { get; set; }
        public decimal BillableHours { get; set; }
        public decimal AcceptedHours { get; set; }
        public int EntryCount { get; set; }
    }

    public class GroupKey
    {
        public GroupBy Dimension { get; set; }
        public Guid? Id { get; set; }
        public string Name { get; set; } = null!;
    }
}