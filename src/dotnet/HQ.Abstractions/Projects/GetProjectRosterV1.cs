namespace HQ.Abstractions.Projects;

public class GetProjectRosterV1
{
    public class Request
    {
        public Guid ProjectId { get; set; }
    }

    public class Response
    {
        public Guid ProjectId { get; set; }
        public string ProjectName { get; set; } = null!;
        public Guid? ProjectManagerId { get; set; }
        public string? ProjectManagerName { get; set; }
        public List<Record> Members { get; set; } = new();
    }

    public class Record
    {
        public Guid StaffId { get; set; }
        public string Name { get; set; } = null!;
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Email { get; set; }
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public bool IsProjectManager { get; set; }
        /// <summary>
        /// True when the person is in the project's ProjectMembers roster.
        /// The project manager is included even when not rostered, with this false.
        /// </summary>
        public bool IsMember { get; set; }
    }
}