using System.Formats.Asn1;
using System.Globalization;

using CsvHelper;

using FluentResults;

using HQ.Abstractions;
using HQ.Abstractions.Enumerations;
using HQ.Abstractions.Projects;
using HQ.Abstractions.Staff;
using HQ.Server.Data;
using HQ.Server.Data.Models;

using Microsoft.EntityFrameworkCore;

namespace HQ.Server.Services;

public class ProjectServiceV1
{
    private readonly HQDbContext _context;
    private readonly ILogger<ProjectServiceV1> _logger;
    private readonly ChargeCodeServiceV1 _chargeCodeServiceV1;


    public ProjectServiceV1(ChargeCodeServiceV1 chargeCodeServiceV1, HQDbContext context, ILogger<ProjectServiceV1> logger)
    {
        _chargeCodeServiceV1 = chargeCodeServiceV1;
        _context = context;
        _logger = logger;
    }

    public async Task<Result<UpsertProjectV1.Response>> UpsertProjectV1(UpsertProjectV1.Request request, CancellationToken ct = default)
    {
        using (var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct))
        {
            try
            {
                var validationResult = Result.Merge(
                    Result.FailIf(string.IsNullOrEmpty(request.Name), "Name is required."),
                    Result.FailIf(
                        request.Type == ProjectType.Quote &&
                        (!request.QuoteId.HasValue || !await _context.Quotes.AnyAsync(t => t.Id == request.QuoteId.Value)),
                        "Invalid quote."
                    )
                );

                if (validationResult.IsFailed)
                {
                    return validationResult;
                }

                var project = await _context.Projects
                    .Include(t => t.ChargeCode)
                    .Include(p => p.Quote)
                    .FirstOrDefaultAsync(p => p.Id == request.Id);

                if (project == null)
                {
                    project = new Project();
                    _context.Projects.Add(project);
                }

                project.ClientId = request.ClientId;
                project.ProjectManagerId = request.ProjectManagerId;
                project.Name = request.Name;
                project.QuoteId = request.QuoteId;
                project.HourlyRate = request.HourlyRate;
                project.BookingHours = request.BookingHours;
                project.BookingPeriod = request.BookingPeriod;
                project.StartDate = request.StartDate;
                project.EndDate = request.EndDate;
                project.Type = request.Type;
                project.Status = request.Status;
                project.TotalHours = request.TotalHours;
                project.TimeEntryMaxHours = request.TimeEntryMaxHours ?? 4; // default to 4 hours
                project.TaskRequirement = request.TaskRequirement;

                switch (request.Type)
                {
                    case ProjectType.General:
                        if (project.ChargeCode == null)
                        {
                            project.ChargeCode = new();
                            project.ChargeCode.Activity = ChargeCodeActivity.General;

                            var latestGeneralNumber = _context.ChargeCodes
                                .Where(t => t.Code.StartsWith("S"))
                                .Select(t => t.Code.Substring(1))
                                .Select(Int32.Parse)
                                .DefaultIfEmpty(1000)
                                .Max();

                            var newGeneralNumber = latestGeneralNumber + 1;
                            project.ChargeCode.Code = "S" + newGeneralNumber;
                        }
                        break;
                    case ProjectType.Ongoing:
                        var latestProjectNumber = await _context.Projects.Where(t => t.Id != request.Id).MaxAsync((q) => (int?)q.ProjectNumber, ct) ?? 0;
                        var nextProjectNumber = latestProjectNumber + 1;

                        if (request.ProjectNumber.HasValue)
                        {
                            if (await _context.Projects.AnyAsync(t => t.ProjectNumber == request.ProjectNumber && t.Id != request.Id, ct))
                            {
                                return Result.Fail(new Error("This project number already exists."));
                            }
                            else
                            {
                                project.ProjectNumber = request.ProjectNumber.Value;
                            }
                        }
                        else
                        {
                            project.ProjectNumber = nextProjectNumber;
                        }

                        if (project.ChargeCode == null)
                        {
                            project.ChargeCode = new();
                            project.ChargeCode.Activity = ChargeCodeActivity.Project;
                        }

                        project.ChargeCode.Code = "P" + project.ProjectNumber!.Value;

                        break;
                    case ProjectType.Quote:
                        var quote = await _context.Quotes.FindAsync(request.QuoteId!.Value, ct);

                        if (project.ChargeCode == null)
                        {
                            project.ChargeCode = new();
                            project.ChargeCode.QuoteId = quote!.Id;
                            project.ChargeCode.Activity = ChargeCodeActivity.Quote;
                            project.ChargeCode.Code = "Q" + quote!.QuoteNumber;
                        }

                        if (await _context.Projects.AnyAsync(t => t.QuoteId == request.QuoteId && t.Id != request.Id, ct))
                        {
                            return Result.Fail(new Error("A project for that quote already exists."));
                        }

                        if (project.Quote != null)
                        {
                            project.Quote.Status = project.Status;
                        }

                        break;
                    case ProjectType.Service:
                        // project.ChargeCode = new();
                        // project.ChargeCode.Activity = ChargeCodeActivity.Service;
                        // TODO: Set to S number
                        break;
                }

                if (project.ChargeCode == null)
                {
                    return Result.Fail("Invalid charge code.");
                }

                project.ChargeCode.ProjectId = project.Id;
                project.ChargeCode.Billable = request.Billable;
                project.ChargeCode.Active = request.Status == ProjectStatus.InProduction || request.Status == ProjectStatus.Ongoing;

                await _context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                var response = new UpsertProjectV1.Response
                {
                    Id = project.Id,
                };

                return Result.Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while upserting the project");
                await transaction.RollbackAsync(ct);
                return Result.Fail(new Error("An error occurred while upserting the project.").CausedBy(ex));
            }
        }
    }



    public async Task<Result<DeleteProjectV1.Response?>> DeleteProjectV1(DeleteProjectV1.Request request, CancellationToken ct = default)
    {
        var project = await _context.Projects.FindAsync(request.Id, ct);
        if (project == null)
        {
            return Result.Ok<DeleteProjectV1.Response?>(null);
        }

        _context.Projects.Remove(project);

        await _context.SaveChangesAsync(ct);

        return new DeleteProjectV1.Response();
    }

    public async Task<Result<GetProjectsV1.Response>> GetProjectsV1(GetProjectsV1.Request request, CancellationToken ct = default)
    {
        var records = _context.Projects
            .Where(t => t.ChargeCode != null)
            .Include(t => t.Client)
            .Include(t => t.ProjectManager)
            .Include(t => t.Quote)
            .Include(t => t.ChargeCode)
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .AsQueryable();

        if (request.clientId.HasValue)
        {
            records = records.Where(t => t.ClientId == request.clientId);
        }

        if (!string.IsNullOrEmpty(request.Search))
        {
            records = records.Where(t =>
                t.Name.ToLower().Contains(request.Search.ToLower()) ||
                t.Client.Name.ToLower().Contains(request.Search.ToLower()) ||
                (t.ChargeCode != null ? t.ChargeCode.Code.ToLower().Contains(request.Search.ToLower()) : false)
            );
        }

        if (request.Id.HasValue)
        {
            records = records.Where(t => t.Id == request.Id.Value);
        }
        if (request.ProjectManagerId.HasValue)
        {
            records = records.Where(t => t.ProjectManager != null ? t.ProjectManager.Id.Equals(request.ProjectManagerId.Value) : false);
        }

        if (request.ProjectStatus.HasValue && request.ProjectStatus != null)
        {
            records = records.Where(t => t.Status == request.ProjectStatus);
        }
        if (request.CurrentOnly.HasValue)
        {
            if (request.CurrentOnly.Value)
            {
                records = records.Where(t => t.Status == ProjectStatus.InProduction || t.Status == ProjectStatus.Ongoing);
            }
        }
        var bookingStartDate = DateOnly.FromDateTime(DateTime.Today).GetPeriodStartDate(Period.Month);
        var bookingEndDate = DateOnly.FromDateTime(DateTime.Today).GetPeriodEndDate(Period.Month);


        var listRecord = records.ToList();

        var mapped = records.Select(t => new GetProjectsV1.Record()
        {
            Id = t.Id,
            ProjectNumber = t.ProjectNumber,
            ChargeCode = t.ChargeCode != null ? t.ChargeCode.Code : null,
            ClientId = t.ClientId,
            ClientName = t.Client.Name,
            ProjectManagerId = t.ProjectManagerId,
            ProjectManagerName = t.ProjectManager != null ? t.ProjectManager.Name : null,
            Name = t.Name,
            QuoteId = t.QuoteId,
            QuoteNumber = t.Quote != null ? t.Quote.QuoteNumber : null,
            HourlyRate = t.HourlyRate,
            BookingPeriod = t.BookingPeriod,
            ProjectBookingHours = t.BookingHours,
            TimeEntryMaxHours = t.TimeEntryMaxHours,
            StartDate = t.StartDate,
            EndDate = t.EndDate,
            BillingEmail = t.Client.BillingEmail,
            OfficialName = t.Client.OfficialName,
            Status = t.Quote != null ? (int)t.Quote.Status : 0,
            ProjectStatus = t.Status,
            Type = t.Type,
            Billable = t.ChargeCode!.Billable,
            ProjectTotalHours = t.TotalHours,
            TaskRequirement = t.TaskRequirement,

            BookingStartDate = t.ChargeCode!.Times.Where(x => x.Date >= bookingStartDate && x.Date <= bookingEndDate).Min(x => x.Date),
            BookingEndDate = t.ChargeCode!.Times.Where(x => x.Date >= bookingStartDate && x.Date <= bookingEndDate).Max(x => x.Date),
            BookingHours = t.ChargeCode!.Times.Where(x => x.Date >= bookingStartDate && x.Date <= bookingEndDate).Sum(x => x.HoursApproved ?? x.Hours),
            BookingAvailableHours = t.BookingHours - t.ChargeCode!.Times.Where(x => x.Date >= bookingStartDate && x.Date <= bookingEndDate).Sum(x => x.HoursApproved ?? x.Hours),
            BookingPercentComplete = t.BookingHours == 0 ? 0 : t.ChargeCode!.Times.Where(x => x.Date >= bookingStartDate && x.Date <= bookingEndDate).Sum(x => x.HoursApproved ?? x.Hours) / t.BookingHours,

            TotalHours = t.ChargeCode!.Times.Sum(x => x.HoursApproved ?? x.Hours),
            TotalAvailableHours = t.TotalHours != null ? t.TotalHours.Value - t.ChargeCode!.Times.Sum(x => x.HoursApproved ?? x.Hours) : null,
            TotalPercentComplete = !t.TotalHours.HasValue || t.TotalHours == 0 ? null : t.ChargeCode!.Times.Sum(x => x.HoursApproved ?? x.Hours) / t.TotalHours.Value,
            TotalPercentCompleteSort = !t.TotalHours.HasValue || t.TotalHours == 0 ? -1 : t.ChargeCode!.Times.Sum(x => x.HoursApproved ?? x.Hours) / t.TotalHours.Value,
            TotalStartDate = t.ChargeCode.Times.Min(t => t.Date),
            TotalEndDate = t.ChargeCode.Times.Max(t => t.Date),
        })
        .Select(t => new GetProjectsV1.Record()
        {
            Id = t.Id,
            ProjectNumber = t.ProjectNumber,
            ChargeCode = t.ChargeCode,
            ClientId = t.ClientId,
            ClientName = t.ClientName,
            ProjectManagerId = t.ProjectManagerId,
            ProjectManagerName = t.ProjectManagerName,
            Name = t.Name,
            QuoteId = t.QuoteId,
            QuoteNumber = t.QuoteNumber,
            HourlyRate = t.HourlyRate,
            BookingPeriod = t.BookingPeriod,
            ProjectBookingHours = t.ProjectBookingHours,
            TimeEntryMaxHours = t.TimeEntryMaxHours,
            StartDate = t.StartDate,
            EndDate = t.EndDate,
            BillingEmail = t.BillingEmail,
            OfficialName = t.OfficialName,
            Status = t.Status,
            ProjectStatus = t.ProjectStatus,
            Type = t.Type,
            Billable = t.Billable,
            ProjectTotalHours = t.ProjectTotalHours,
            TaskRequirement = t.TaskRequirement,

            BookingStartDate = t.BookingStartDate,
            BookingEndDate = t.BookingEndDate,
            BookingHours = t.BookingHours,
            BookingAvailableHours = t.BookingAvailableHours,
            BookingPercentComplete = t.BookingPercentComplete,

            TotalHours = t.TotalHours,
            TotalAvailableHours = t.TotalAvailableHours,
            TotalPercentComplete = t.TotalPercentComplete,
            TotalPercentCompleteSort = t.TotalPercentCompleteSort,
            TotalStartDate = t.TotalStartDate,
            TotalEndDate = t.TotalEndDate,

            SummaryHoursTotal = t.Type == ProjectType.Ongoing ? t.BookingHours : t.TotalHours,
            SummaryHoursAvailable = t.Type == ProjectType.Ongoing ? t.BookingAvailableHours : t.TotalAvailableHours,
            SummaryPercentComplete = t.Type == ProjectType.Ongoing ? t.BookingPercentComplete : t.TotalPercentComplete,
            SummaryPercentCompleteSort = t.Type == ProjectType.Ongoing ? t.BookingPercentComplete : t.TotalPercentCompleteSort,
        });

        IOrderedQueryable<GetProjectsV1.Record> sortedMapped = request.SortDirection == SortDirection.Asc
            ? request.SortBy switch
            {
                Abstractions.Projects.GetProjectsV1.SortColumn.ProjectName => mapped.OrderBy(t => t.Name.ToLower()),
                Abstractions.Projects.GetProjectsV1.SortColumn.ProjectManagerName => mapped.OrderBy(t => t.ProjectManagerName!.ToLower()),
                Abstractions.Projects.GetProjectsV1.SortColumn.StartDate => mapped.OrderBy(t => t.StartDate),
                Abstractions.Projects.GetProjectsV1.SortColumn.EndDate => mapped.OrderBy(t => t.EndDate),
                Abstractions.Projects.GetProjectsV1.SortColumn.ClientName => mapped.OrderBy(t => t.ClientName.ToLower()),
                Abstractions.Projects.GetProjectsV1.SortColumn.ChargeCode => mapped.OrderBy(t => t.ChargeCode!.ToLower()),
                Abstractions.Projects.GetProjectsV1.SortColumn.Status => mapped.OrderBy(t => t.ProjectStatus),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingPeriod => mapped.OrderBy(t => t.BookingPeriod),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingStartDate => mapped.OrderBy(t => t.BookingStartDate),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingEndDate => mapped.OrderBy(t => t.BookingEndDate),
                Abstractions.Projects.GetProjectsV1.SortColumn.TotalHours => mapped.OrderBy(t => t.TotalHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.TotalAvailableHours => mapped.OrderBy(t => t.TotalAvailableHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.ThisHours => mapped.OrderBy(t => t.ThisHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.ThisPendingHours => mapped.OrderBy(t => t.ThisPendingHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingHours => mapped.OrderBy(t => t.BookingHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingAvailableHours => mapped.OrderBy(t => t.BookingAvailableHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.TotalPercentComplete => mapped.OrderBy(t => t.TotalPercentCompleteSort),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingPercentComplete => mapped.OrderBy(t => t.BookingPercentComplete),
                Abstractions.Projects.GetProjectsV1.SortColumn.SummaryHoursTotal => mapped.OrderBy(t => t.SummaryHoursTotal),
                Abstractions.Projects.GetProjectsV1.SortColumn.SummaryHoursAvailable => mapped.OrderBy(t => t.SummaryHoursAvailable),
                Abstractions.Projects.GetProjectsV1.SortColumn.SummaryPercentComplete => mapped.OrderBy(t => t.SummaryPercentCompleteSort),
                _ => mapped.OrderBy(t => t.Id),
            }
            : request.SortBy switch
            {
                Abstractions.Projects.GetProjectsV1.SortColumn.ProjectName => mapped.OrderByDescending(t => t.Name.ToLower()),
                Abstractions.Projects.GetProjectsV1.SortColumn.ProjectManagerName => mapped.OrderByDescending(t => t.ProjectManagerName!.ToLower()),
                Abstractions.Projects.GetProjectsV1.SortColumn.StartDate => mapped.OrderByDescending(t => t.StartDate),
                Abstractions.Projects.GetProjectsV1.SortColumn.EndDate => mapped.OrderByDescending(t => t.EndDate),
                Abstractions.Projects.GetProjectsV1.SortColumn.ClientName => mapped.OrderByDescending(t => t.ClientName.ToLower()),
                Abstractions.Projects.GetProjectsV1.SortColumn.ChargeCode => mapped.OrderByDescending(t => t.ChargeCode!.ToLower()),
                Abstractions.Projects.GetProjectsV1.SortColumn.Status => mapped.OrderByDescending(t => t.ProjectStatus),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingPeriod => mapped.OrderByDescending(t => t.BookingPeriod),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingStartDate => mapped.OrderByDescending(t => t.BookingStartDate),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingEndDate => mapped.OrderByDescending(t => t.BookingEndDate),
                Abstractions.Projects.GetProjectsV1.SortColumn.TotalHours => mapped.OrderByDescending(t => t.TotalHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.TotalAvailableHours => mapped.OrderByDescending(t => t.TotalAvailableHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.ThisHours => mapped.OrderByDescending(t => t.ThisHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.ThisPendingHours => mapped.OrderByDescending(t => t.ThisPendingHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingHours => mapped.OrderByDescending(t => t.BookingHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingAvailableHours => mapped.OrderByDescending(t => t.BookingAvailableHours),
                Abstractions.Projects.GetProjectsV1.SortColumn.TotalPercentComplete => mapped.OrderByDescending(t => t.TotalPercentCompleteSort),
                Abstractions.Projects.GetProjectsV1.SortColumn.BookingPercentComplete => mapped.OrderByDescending(t => t.BookingPercentComplete),
                Abstractions.Projects.GetProjectsV1.SortColumn.SummaryHoursTotal => mapped.OrderByDescending(t => t.SummaryHoursTotal),
                Abstractions.Projects.GetProjectsV1.SortColumn.SummaryHoursAvailable => mapped.OrderByDescending(t => t.SummaryHoursAvailable),
                Abstractions.Projects.GetProjectsV1.SortColumn.SummaryPercentComplete => mapped.OrderByDescending(t => t.SummaryPercentCompleteSort),
                _ => mapped.OrderByDescending(t => t.Id),
            };

        mapped = sortedMapped.ThenBy(t => t.Id);

        if (request.Skip.HasValue)
        {
            mapped = mapped.Skip(request.Skip.Value);
        }

        if (request.Take.HasValue)
        {
            mapped = mapped.Take(request.Take.Value);
        }

        var total = await records.CountAsync(ct);

        var response = new GetProjectsV1.Response()
        {
            Records = await mapped.ToListAsync(ct),
            Total = total
        };

        return response;
    }

    public async Task<Result<ImportProjectsV1.Response>> ImportProjectsV1(ImportProjectsV1.Request request, CancellationToken ct = default)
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

        var allProjects = await _context.Projects.ToListAsync(ct);
        var projectsById = allProjects.ToDictionary(t => t.Id);

        var records = csv.GetRecords<UpsertProjectV1.Request>()
            .OrderByDescending(t => t.Id.HasValue)
            .ToList();

        var created = 0;
        var updated = 0;

        foreach (var record in records)
        {
            // TODO: Validate

            Project project;
            if (record.Id.HasValue && projectsById.ContainsKey(record.Id.Value))
            {
                project = projectsById[record.Id.Value];
                updated++;
            }
            else
            {
                project = new();
                _context.Projects.Add(project);

                created++;
            }

            project.ClientId = record.ClientId;
            project.ProjectManagerId = record.ProjectManagerId;
            project.Name = record.Name;
            project.QuoteId = record.QuoteId;
            project.HourlyRate = record.HourlyRate;
            project.BookingHours = record.BookingHours;
            project.BookingPeriod = record.BookingPeriod;
            project.StartDate = record.StartDate;
            project.EndDate = record.EndDate;

            projectsById[project.Id] = project;
        }

        await _context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new ImportProjectsV1.Response()
        {
            Created = created,
            Updated = updated
        };
    }

    public async Task<Result<DeleteProjectActivityV1.Response?>> DeleteProjectActivityV1(DeleteProjectActivityV1.Request request, CancellationToken ct = default)
    {
        if (await _context.Times.AnyAsync(t => t.ActivityId == request.Id))
        {
            return Result.Fail("Activity has time associated with it, unable to delete");
        }
        var projectActivity = await _context.ProjectActivities.SingleOrDefaultAsync(t => t.ProjectId == request.ProjectId && t.Id == request.Id, ct);
        if (projectActivity != null)
        {
            _context.ProjectActivities.Remove(projectActivity);
            await _context.SaveChangesAsync(ct);
        }
        return new DeleteProjectActivityV1.Response();
    }
    public async Task<Result<GetProjectActivitiesV1.Response>> GetProjectActivitiesV1(GetProjectActivitiesV1.Request request, CancellationToken ct = default)
    {
        var records = _context.ProjectActivities.Where(t => request.ProjectId == null || t.ProjectId == request.ProjectId)
            .Select(t => new GetProjectActivitiesV1.Record()
            {
                Id = t.Id,
                Name = t.Name,
                Sequence = t.Sequence,
                ProjectId = t.ProjectId
            })
            .OrderBy(t => t.Name);
        return new GetProjectActivitiesV1.Response()
        {
            Records = await records.ToListAsync(ct)
        };
    }

    public async Task<Result<UpsertProjectActivityV1.Response>> UpsertProjectActivityV1(UpsertProjectActivityV1.Request request, CancellationToken ct = default)
    {
        var validationResult = Result.Merge(
            Result.FailIf(string.IsNullOrEmpty(request.Name), "Name is required."),
            Result.FailIf(await _context.ProjectActivities.AnyAsync(t => t.ProjectId == request.ProjectId && t.Name == request.Name, ct), "Name must be unique.")
        );

        if (validationResult.IsFailed)
        {
            return validationResult;
        }

        var activity = await _context.ProjectActivities.FindAsync(request.Id);
        if (activity == null)
        {
            activity = new();
            _context.ProjectActivities.Add(activity);
        }

        activity.Name = request.Name;
        activity.ProjectId = request.ProjectId;
        activity.Sequence = request.Sequence;

        await _context.SaveChangesAsync(ct);

        return new UpsertProjectActivityV1.Response()
        {
            Id = activity.Id
        };
    }

    public async Task<Result<AddProjectMemberV1.Response>> AddProjectMemberV1(AddProjectMemberV1.Request request, CancellationToken ct = default)
    {
        var projectMember = await _context.ProjectMembers.SingleOrDefaultAsync(t => t.ProjectId == request.ProjectId && t.StaffId == request.StaffId, ct);
        if (projectMember == null)
        {
            projectMember = new ProjectMember()
            {
                ProjectId = request.ProjectId,
                StaffId = request.StaffId
            };

            _context.ProjectMembers.Add(projectMember);
            await _context.SaveChangesAsync(ct);
        }

        return new AddProjectMemberV1.Response()
        {
            Id = projectMember.Id
        };
    }

    public async Task<Result<RemoveProjectMemberV1.Response>> RemoveProjectMemberV1(RemoveProjectMemberV1.Request request, CancellationToken ct = default)
    {
        var projectMember = await _context.ProjectMembers.SingleOrDefaultAsync(t => t.ProjectId == request.ProjectId && t.StaffId == request.StaffId, ct);
        if (projectMember != null)
        {
            _context.ProjectMembers.Remove(projectMember);
            await _context.SaveChangesAsync(ct);
        }

        return new RemoveProjectMemberV1.Response();
    }

    public async Task<Result<GetProjectRosterV1.Response>> GetProjectRosterV1(GetProjectRosterV1.Request request, CancellationToken ct = default)
    {
        var project = await _context.Projects
            .AsNoTracking()
            .Include(t => t.ProjectManager)
            .SingleOrDefaultAsync(t => t.Id == request.ProjectId, ct);

        if (project == null)
        {
            return Result.Fail($"Project {request.ProjectId} was not found.");
        }

        var members = await _context.ProjectMembers
            .AsNoTracking()
            .Include(t => t.Staff)
            .Where(t => t.ProjectId == request.ProjectId)
            .Select(t => new GetProjectRosterV1.Record()
            {
                StaffId = t.StaffId,
                Name = t.Staff.Name,
                FirstName = t.Staff.FirstName,
                LastName = t.Staff.LastName,
                Email = t.Staff.Email,
                StartDate = t.Staff.StartDate,
                EndDate = t.Staff.EndDate,
                IsProjectManager = project.ProjectManagerId.HasValue && project.ProjectManagerId.Value == t.StaffId,
                IsMember = true
            })
            .ToListAsync(ct);

        // The project manager is not necessarily rostered, but the roster
        // tools should still surface them.
        if (project.ProjectManagerId.HasValue && members.All(m => m.StaffId != project.ProjectManagerId.Value))
        {
            var manager = await _context.Staff
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == project.ProjectManagerId.Value, ct);

            if (manager != null)
            {
                members.Add(new GetProjectRosterV1.Record()
                {
                    StaffId = manager.Id,
                    Name = manager.Name,
                    FirstName = manager.FirstName,
                    LastName = manager.LastName,
                    Email = manager.Email,
                    StartDate = manager.StartDate,
                    EndDate = manager.EndDate,
                    IsProjectManager = true,
                    IsMember = false
                });
            }
        }

        return new GetProjectRosterV1.Response()
        {
            ProjectId = project.Id,
            ProjectName = project.Name,
            ProjectManagerId = project.ProjectManagerId,
            ProjectManagerName = project.ProjectManager?.Name,
            Members = members.OrderBy(m => m.Name).ToList()
        };
    }

    public async Task<Result<GetStaffProjectsV1.Response>> GetStaffProjectsV1(GetStaffProjectsV1.Request request, CancellationToken ct = default)
    {
        var staff = await _context.Staff
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.StaffId, ct);

        if (staff == null)
        {
            return Result.Fail($"Staff member {request.StaffId} was not found.");
        }

        // Roster membership and project management are independent
        // relationships: a person can manage projects they are not
        // rostered on. Return the union, flagged by IsMember.
        var memberProjects = await _context.ProjectMembers
            .AsNoTracking()
            .Include(t => t.Project)
            .ThenInclude(t => t.Client)
            .Include(t => t.Project)
            .ThenInclude(t => t.ProjectManager)
            .Where(t => t.StaffId == request.StaffId)
            .Select(t => new GetStaffProjectsV1.Record()
            {
                ProjectId = t.ProjectId,
                ProjectNumber = t.Project.ProjectNumber,
                Name = t.Project.Name,
                ClientId = t.Project.ClientId,
                ClientName = t.Project.Client.Name,
                ProjectManagerId = t.Project.ProjectManagerId,
                ProjectManagerName = t.Project.ProjectManager != null ? t.Project.ProjectManager.Name : null,
                Status = t.Project.Status,
                StartDate = t.Project.StartDate,
                EndDate = t.Project.EndDate,
                IsProjectManager = t.Project.ProjectManagerId.HasValue && t.Project.ProjectManagerId.Value == request.StaffId,
                IsMember = true
            })
            .ToListAsync(ct);

        var managedProjects = await _context.Projects
            .AsNoTracking()
            .Include(t => t.Client)
            .Include(t => t.ProjectManager)
            .Where(t => t.ProjectManagerId == request.StaffId)
            .Select(t => new GetStaffProjectsV1.Record()
            {
                ProjectId = t.Id,
                ProjectNumber = t.ProjectNumber,
                Name = t.Name,
                ClientId = t.ClientId,
                ClientName = t.Client.Name,
                ProjectManagerId = t.ProjectManagerId,
                ProjectManagerName = t.ProjectManager != null ? t.ProjectManager.Name : null,
                Status = t.Status,
                StartDate = t.StartDate,
                EndDate = t.EndDate,
                IsProjectManager = true,
                IsMember = false
            })
            .ToListAsync(ct);

        var projects = memberProjects
            .Concat(managedProjects.Where(p => memberProjects.All(m => m.ProjectId != p.ProjectId)))
            .OrderBy(p => p.Name)
            .ToList();

        return new GetStaffProjectsV1.Response()
        {
            StaffId = staff.Id,
            StaffName = staff.Name,
            Projects = projects
        };
    }
}