using HQ.Abstractions.Enumerations;

namespace HQ.Abstractions.Projects;

public class GetStaffProjectsV1
{
    public class Request
    {
        public Guid StaffId { get; set; }
    }

    public class Response
    {
        public Guid StaffId { get; set; }
        public string? StaffName { get; set; }
        public List<Record> Projects { get; set; } = new();
    }

    public class Record
    {
        public Guid ProjectId { get; set; }
        public int? ProjectNumber { get; set; }
        public string Name { get; set; } = null!;
        public Guid ClientId { get; set; }
        public string ClientName { get; set; } = null!;
        public Guid? ProjectManagerId { get; set; }
        public string? ProjectManagerName { get; set; }
        public ProjectStatus Status { get; set; }
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public bool IsProjectManager { get; set; }
        /// <summary>
        /// True when the person is in the project's ProjectMembers roster.
        /// Projects the person manages are included even when not rostered, with this false.
        /// </summary>
        public bool IsMember { get; set; }
    }
}