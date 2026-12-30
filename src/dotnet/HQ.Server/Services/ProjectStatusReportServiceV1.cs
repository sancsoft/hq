using System.Formats.Asn1;
using System.Globalization;


using DocumentFormat.OpenXml.Bibliography;

using FluentResults;

using Hangfire;

using HQ.Abstractions;
using HQ.Abstractions.Enumerations;
using HQ.Abstractions.ProjectStatusReports;
using HQ.Server.Data;
using HQ.Server.Data.Models;

using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;

namespace HQ.Server.Services;

public class ProjectStatusReportServiceV1
{
    private readonly HQDbContext _context;
    private readonly ILogger<ProjectStatusReportServiceV1> _logger;
    private readonly IBackgroundJobClient _backgroundJobClient;

    public ProjectStatusReportServiceV1(HQDbContext context, ILogger<ProjectStatusReportServiceV1> logger, IBackgroundJobClient backgroundJobClient)
    {
        _context = context;
        _logger = logger;
        _backgroundJobClient = backgroundJobClient;
    }

    public async Task BackgroundGenerateWeeklyProjectStatusReportsV1(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lastWeekStart = today.GetPeriodStartDate(Period.LastWeek);
        var thisWeekStart = today.GetPeriodStartDate(Period.Week);

        _logger.LogInformation("Generating weekly project status reports for week of {WeekOf}.", lastWeekStart);
        _logger.LogInformation("Generating weekly project status reports for week of {WeekOf}.", thisWeekStart);

        var generatePsrResponse = await GenerateWeeklyProjectStatusReportsV1(new()
        {
            ForDate = lastWeekStart
        }, ct);
        _logger.LogInformation("Created {CreateCount} PSRs for last week, skipped {SkipCount}.", generatePsrResponse.Value.Created, generatePsrResponse.Value.Skipped);

        var generatePsrResponseThisWeek = await GenerateWeeklyProjectStatusReportsV1(new()
        {
            ForDate = thisWeekStart
        }, ct);
        _logger.LogInformation("Created {CreateCount} PSRs for this week, skipped {SkipCount}.", generatePsrResponseThisWeek.Value.Created, generatePsrResponseThisWeek.Value.Skipped);
    }

    public async Task BackgroundAutoSubmitWeeklyProjectStatusReportsV1(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lastWeekStart = today.GetPeriodStartDate(Period.LastWeek);

        _logger.LogInformation("Automatically submitting weekly project status reports for week of {WeekOf}.", lastWeekStart);
        var submitPsrResponse = await AutoSubmitWeeklyProjectStatusReportsV1(new()
        {
            ForDate = lastWeekStart
        }, ct);
        _logger.LogInformation("Submitted {SubmittedCount} PSRs for last week.", submitPsrResponse.Value.Submitted);
    }

    public async Task<Result<AutoSubmitWeeklyProjectStatusReportsV1.Response>> AutoSubmitWeeklyProjectStatusReportsV1(AutoSubmitWeeklyProjectStatusReportsV1.Request request, CancellationToken ct = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        int submittedCount = 0;

        DateOnly startDate = request.ForDate.GetPeriodStartDate(Period.Week);
        DateOnly endDate = request.ForDate.GetPeriodEndDate(Period.Week);


        var projectStatusReports = await _context.ProjectStatusReports
            .Include(t => t.Project)
            .Where(t =>
                t.StartDate == startDate &&
                t.Project.BookingHours == 0 &&
                (t.Project.Type == ProjectType.Ongoing || t.Project.Type == ProjectType.General || t.Project.Type == ProjectType.Service) &&
                !t.Project.ChargeCode!.Times.Where(t => t.Date >= startDate && t.Date <= endDate).Any() &&
                !t.SubmittedAt.HasValue
            )
            .ToListAsync(ct);

        foreach (var psr in projectStatusReports)
        {
            psr.SubmittedAt = DateTime.UtcNow;
            psr.Report = @"No planned activities.";

            submittedCount++;
        }

        await _context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new AutoSubmitWeeklyProjectStatusReportsV1.Response()
        {
            Submitted = submittedCount
        };
    }

    public async Task<Result<GenerateWeeklyProjectStatusReportsV1.Response>> GenerateWeeklyProjectStatusReportsV1(GenerateWeeklyProjectStatusReportsV1.Request request, CancellationToken ct = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        int createdCount = 0;
        int skippedCount = 0;

        DateOnly startDate = request.ForDate.GetPeriodStartDate(Period.Week);
        DateOnly endDate = request.ForDate.GetPeriodEndDate(Period.Week);

        var projects = await _context.Projects
            .Where(t =>
                (t.ChargeCode != null && t.ChargeCode.Active && (t.Status == ProjectStatus.InProduction || t.Status == ProjectStatus.Ongoing)) ||
                (t.ChargeCode != null && t.ChargeCode.Times.Any(x => x.Date >= startDate && x.Date <= endDate)))
            .ToListAsync(ct);

        foreach (var project in projects)
        {
            if (await _context.ProjectStatusReports.AnyAsync(t => t.ProjectId == project.Id && t.StartDate == startDate && t.EndDate == endDate, ct))
            {
                skippedCount++;
                continue;
            }

            var psr = new ProjectStatusReport();
            psr.StartDate = startDate;
            psr.EndDate = endDate;
            psr.ProjectId = project.Id;
            psr.ProjectManagerId = project.ProjectManagerId;
            psr.BookingPeriod = project.BookingPeriod;
            psr.Status = project.Status;
            psr.ColorStatus = project.ColorStatus;

            switch (project.BookingPeriod)
            {
                case Period.Year:
                    psr.BookingStartDate = new DateOnly(startDate.Year, 1, 1);
                    psr.BookingEndDate = new DateOnly(startDate.Year, 1, 1).AddYears(1).AddDays(-1);
                    break;
                case Period.Quarter:
                    var quarter = (startDate.Month + 2) / 3;
                    psr.BookingStartDate = new DateOnly(startDate.Year, (quarter - 1) * 3 + 1, 1);
                    psr.BookingEndDate = psr.BookingStartDate.AddMonths(3).AddDays(-1);
                    break;
                case Period.Month:
                    psr.BookingStartDate = new DateOnly(startDate.Year, startDate.Month, 1);
                    psr.BookingEndDate = new DateOnly(startDate.Year, startDate.Month, 1).AddMonths(1).AddDays(-1);
                    break;
                case Period.Week:
                default:
                    psr.BookingStartDate = psr.StartDate;
                    psr.BookingEndDate = psr.EndDate;
                    break;
            }

            _context.ProjectStatusReports.Add(psr);
            createdCount++;
        }

        await _context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new GenerateWeeklyProjectStatusReportsV1.Response()
        {
            Created = createdCount,
            Skipped = skippedCount
        };
    }

    public async Task<Result<UpdateProjectStatusReportColorStatusV1.Response>> UpdateProjectStatusReportColorStatusV1(UpdateProjectStatusReportColorStatusV1.Request request, CancellationToken ct = default)
    {
        var projectStatusReport = await _context.ProjectStatusReports.Include(t => t.Project).SingleOrDefaultAsync(t => t.Id == request.ProjectStatusReportId, ct);
        if (projectStatusReport == null)
        {
            return Result.Fail("Unable to find project status report.");
        }

        projectStatusReport.ColorStatus = request.ProjectColorStatus;
        projectStatusReport.Project.ColorStatus = request.ProjectColorStatus;

        await _context.SaveChangesAsync(ct);

        return new UpdateProjectStatusReportColorStatusV1.Response()
        {
            ProjectStatusReportId = projectStatusReport.Id
        };
    }

    public async Task<Result<GetProjectStatusReportsV1.Response>> GetProjectStatusReportsV1(GetProjectStatusReportsV1.Request request, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var thisWeekStart = today.GetPeriodStartDate(Period.Week);

        var records = _context.ProjectStatusReports
            .AsNoTracking()
            .Include(t => t.Project).ThenInclude(t => t.ChargeCode)
            .Include(t => t.Project).ThenInclude(t => t.Client)
            .Include(t => t.ProjectManager)
            .OrderByDescending(t => t.CreatedAt)
            .AsQueryable();

        if (request.Period.HasValue && request.Period == Period.Custom)
        {
            if (request.StartDate.HasValue && request.EndDate.HasValue && request.StartDate.Value > request.EndDate.Value)
            {
                return Result.Fail("Invalid date range.");
            }
        }
        else if (request.Period.HasValue)
        {
            request.StartDate = DateOnly.FromDateTime(DateTime.Today).GetPeriodStartDate(request.Period.Value);
            request.EndDate = DateOnly.FromDateTime(DateTime.Today).GetPeriodEndDate(request.Period.Value);
        }
        if (!string.IsNullOrEmpty(request.Search))
        {
            records = records.Where(t =>
                t.Project.Name.ToLower().Contains(request.Search.ToLower()) ||
                t.Project.Client.Name!.ToLower().Contains(request.Search.ToLower()) ||
                t.Project.ChargeCode!.Code.ToLower().Contains(request.Search.ToLower()) ||
                t.Project.ProjectManager!.Name.ToLower().Contains(request.Search.ToLower())
            );
        }

        if (request.ActiveOnly)
        {
            records = records.Where(t => (t.Project.Status == ProjectStatus.InProduction || t.Project.Status == ProjectStatus.Ongoing) && t.ColorStatus != ProjectColorStatus.Gray);
        }

        if (request.Id.HasValue)
        {
            records = records.Where(t => t.Id == request.Id.Value);
        }

        if (request.ProjectId.HasValue)
        {
            records = records.Where(t => t.ProjectId == request.ProjectId.Value);
        }

        if (request.ProjectManagerId.HasValue)
        {
            records = records.Where(t => t.Project.ProjectManagerId == request.ProjectManagerId.Value);
        }

        if (request.StartDate.HasValue)
        {
            records = records.Where(t => t.StartDate >= request.StartDate || (request.StartDate.Value >= t.StartDate && request.StartDate.Value <= t.EndDate));
        }

        if (request.EndDate.HasValue)
        {
            records = records.Where(t => t.EndDate <= request.EndDate || (request.EndDate.Value >= t.StartDate && request.EndDate.Value <= t.EndDate));
        }
        var mapped = records
            .Select(t => new
            {
                Row = t,
                Previous = _context.ProjectStatusReports.Where(x => x.ProjectId == t.ProjectId && x.StartDate < t.StartDate).OrderByDescending(x => x.StartDate).FirstOrDefault(),
                BookingTimesInRange = t.Project.ChargeCode!.Times.Where(x => x.Status != TimeStatus.Unsubmitted && x.Date >= t.BookingStartDate && x.Date <= t.BookingEndDate && x.Date <= t.EndDate),
                TotalTimesInRange = t.Project.ChargeCode!.Times
            .Where(x => x.Status != TimeStatus.Unsubmitted
                     && x.Date <= t.EndDate)
            })
            .Select(t => new GetProjectStatusReportsV1.Record()
            {
                Id = t.Row.Id,
                Report = t.Row.Report,
                SubmittedAt = t.Row.SubmittedAt,
                StartDate = t.Row.StartDate,
                EndDate = t.Row.EndDate,
                ChargeCode = t.Row.Project.ChargeCode != null ? t.Row.Project.ChargeCode.Code : null,
                ProjectName = t.Row.Project.Name,
                ProjectId = t.Row.Project.Id,
                ClientId = t.Row.Project.Client.Id,
                ClientName = t.Row.Project.Client.Name,
                ProjectManagerId = t.Row.ProjectManagerId,
                ProjectManagerName = t.Row.Project.ProjectManager != null ? t.Row.Project.ProjectManager.Name : null,
                Status = t.Row.Project.Status,
                IsLate = t.Row.SubmittedAt == null,
                ProjectType = t.Row.Project.Type,
                ColorStatus = t.Row.ColorStatus,
                AllocatedPoints = t.Row.Project.ChargeCode != null ? _context.Points.Count(x => x.ChargeCodeId == t.Row.Project.ChargeCode.Id && x.Date >= t.Row.StartDate && x.Date <= t.Row.EndDate) : 0,
                UtilizedPoints = t.Row.Project.ChargeCode != null ? _context.Times.Where(x => x.ChargeCodeId == t.Row.Project.ChargeCode.Id && x.Date >= t.Row.StartDate && x.Date <= t.Row.EndDate && x.Status != TimeStatus.Unsubmitted).Sum(x => x.HoursApproved ?? x.Hours) / 4m : 0m,

                ThisHours = t.Row.Project.ChargeCode!.Times.Where(x => x.Status != TimeStatus.Unsubmitted && x.Date >= t.Row.StartDate && x.Date <= t.Row.EndDate).Sum(x => x.HoursApproved ?? x.Hours),
                ThisPendingHours = t.Row.Project.ChargeCode!.Times.Where(x => x.Status != TimeStatus.Unsubmitted && x.Status != TimeStatus.Accepted && x.Status != TimeStatus.Rejected && x.Date >= t.Row.StartDate && x.Date <= t.Row.EndDate).Sum(x => x.HoursApproved ?? x.Hours),

                LastId = t.Previous != null ? t.Previous.Id : null,
                LastHours = t.Previous != null && t.Previous.Project.ChargeCode != null ? t.Previous.Project.ChargeCode.Times.Where(x => x.Status != TimeStatus.Unsubmitted && x.Date >= t.Previous.StartDate && x.Date <= t.Previous.EndDate).Sum(x => x.HoursApproved ?? x.Hours) : null,

                BookingPeriod = t.Row.BookingPeriod,
                BookingStartDate = t.BookingTimesInRange.Min(x => x.Date),
                BookingEndDate = t.BookingTimesInRange.Max(x => x.Date),
                BookingHours = t.BookingTimesInRange.Sum(x => x.HoursApproved ?? x.Hours),
                BookingAvailableHours = t.Row.Project.BookingHours - t.BookingTimesInRange.Sum(x => x.HoursApproved ?? x.Hours),
                BookingPercentComplete = t.Row.Project.BookingHours == 0 ? 0 : t.BookingTimesInRange.Sum(x => x.HoursApproved ?? x.Hours) / t.Row.Project.BookingHours,

                TotalHours = t.TotalTimesInRange.Sum(x => x.HoursApproved ?? x.Hours),
                TotalAvailableHours = t.Row.Project.TotalHours != null ? t.Row.Project.TotalHours.Value - t.TotalTimesInRange.Sum(x => x.HoursApproved ?? x.Hours) : null,
                TotalPercentComplete = !t.Row.Project.TotalHours.HasValue || t.Row.Project.TotalHours == 0 ? null : t.TotalTimesInRange.Sum(x => x.HoursApproved ?? x.Hours) / t.Row.Project.TotalHours.Value,
                TotalPercentCompleteSort = !t.Row.Project.TotalHours.HasValue || t.Row.Project.TotalHours == 0 ? -1 : t.TotalTimesInRange.Sum(x => x.HoursApproved ?? x.Hours) / t.Row.Project.TotalHours.Value,
                TotalStartDate = t.TotalTimesInRange.Min(t => t.Date),
                TotalEndDate = t.TotalTimesInRange.Max(t => t.Date),
            })
            .Select(t => new GetProjectStatusReportsV1.Record()
            {
                Id = t.Id,
                Report = t.Report,
                SubmittedAt = t.SubmittedAt,
                StartDate = t.StartDate,
                EndDate = t.EndDate,
                ChargeCode = t.ChargeCode,
                ProjectName = t.ProjectName,
                ProjectId = t.ProjectId,
                ClientId = t.ClientId,
                ClientName = t.ClientName,
                ProjectManagerId = t.ProjectManagerId,
                ProjectManagerName = t.ProjectManagerName,
                Status = t.Status,
                IsLate = t.IsLate,
                ProjectType = t.ProjectType,
                ColorStatus = t.ColorStatus,
                AllocatedPoints = t.AllocatedPoints,
                UtilizedPoints = t.UtilizedPoints,

                ThisHours = t.ThisHours,
                ThisPendingHours = t.ThisPendingHours,

                LastId = t.LastId,
                LastHours = t.LastHours,

                BookingPeriod = t.BookingPeriod,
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

                SummaryHoursTotal = t.ProjectType == ProjectType.Ongoing ? t.BookingHours : t.TotalHours,
                SummaryHoursAvailable = t.ProjectType == ProjectType.Ongoing ? t.BookingAvailableHours : t.TotalAvailableHours,
                SummaryPercentComplete = t.ProjectType == ProjectType.Ongoing ? t.BookingPercentComplete : t.TotalPercentComplete,
                SummaryPercentCompleteSort = t.ProjectType == ProjectType.Ongoing ? t.BookingPercentComplete : t.TotalPercentCompleteSort,
                IsCurrentPsrPeriod = thisWeekStart == t.StartDate
            });

        if (request.IsSubmitted != null)
        {
            if (request.IsSubmitted == true)
            {
                mapped = mapped.Where(t => t.SubmittedAt != null && t.ThisPendingHours == 0);
            }
            else
            {
                mapped = mapped.Where(t => t.SubmittedAt == null || t.ThisPendingHours > 0);
            }
        }

        var totalHours = await mapped.SumAsync(t => t.TotalHours, ct);
        var total = await mapped.CountAsync(ct);

        var sorted = request.SortDirection == SortDirection.Asc
            ? request.SortBy switch
            {
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.StartDate => mapped.OrderBy(t => t.StartDate),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.EndDate => mapped.OrderBy(t => t.EndDate),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ChargeCode => mapped.OrderBy(t => t.ChargeCode!.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ProjectName => mapped.OrderBy(t => t.ProjectName.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ClientName => mapped.OrderBy(t => t.ClientName.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ProjectManagerName => mapped.OrderBy(t => t.ProjectManagerName!.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.Status => mapped.OrderBy(t => t.Status),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingPeriod => mapped.OrderBy(t => t.BookingPeriod),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingStartDate => mapped.OrderBy(t => t.BookingStartDate),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingEndDate => mapped.OrderBy(t => t.BookingEndDate),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.TotalHours => mapped.OrderBy(t => t.TotalHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.TotalAvailableHours => mapped.OrderBy(t => t.TotalAvailableHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ThisHours => mapped.OrderBy(t => t.ThisHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ThisPendingHours => mapped.OrderBy(t => t.ThisPendingHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.LastHours => mapped.OrderBy(t => t.LastHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingHours => mapped.OrderBy(t => t.BookingHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingAvailableHours => mapped.OrderBy(t => t.BookingAvailableHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.TotalPercentComplete => mapped.OrderBy(t => t.TotalPercentCompleteSort),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingPercentComplete => mapped.OrderBy(t => t.BookingPercentComplete),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.SummaryHoursTotal => mapped.OrderBy(t => t.SummaryHoursTotal),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.SummaryHoursAvailable => mapped.OrderBy(t => t.SummaryHoursAvailable),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.SummaryPercentComplete => mapped.OrderBy(t => t.SummaryPercentCompleteSort),
                _ => mapped.OrderBy(t => t.Id),
            }
            : request.SortBy switch
            {
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.StartDate => mapped.OrderByDescending(t => t.StartDate),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.EndDate => mapped.OrderByDescending(t => t.EndDate),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ChargeCode => mapped.OrderByDescending(t => t.ChargeCode!.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ProjectName => mapped.OrderByDescending(t => t.ProjectName.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ClientName => mapped.OrderByDescending(t => t.ClientName.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ProjectManagerName => mapped.OrderByDescending(t => t.ProjectManagerName!.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.Status => mapped.OrderByDescending(t => t.Status),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingPeriod => mapped.OrderByDescending(t => t.BookingPeriod),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingStartDate => mapped.OrderByDescending(t => t.BookingStartDate),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingEndDate => mapped.OrderByDescending(t => t.BookingEndDate),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.TotalHours => mapped.OrderByDescending(t => t.TotalHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.TotalAvailableHours => mapped.OrderByDescending(t => t.TotalAvailableHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ThisHours => mapped.OrderByDescending(t => t.ThisHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.ThisPendingHours => mapped.OrderByDescending(t => t.ThisPendingHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.LastHours => mapped.OrderByDescending(t => t.LastHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingHours => mapped.OrderByDescending(t => t.BookingHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingAvailableHours => mapped.OrderByDescending(t => t.BookingAvailableHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.TotalPercentComplete => mapped.OrderByDescending(t => t.TotalPercentCompleteSort),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.BookingPercentComplete => mapped.OrderByDescending(t => t.BookingPercentComplete),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.SummaryHoursTotal => mapped.OrderByDescending(t => t.SummaryHoursTotal),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.SummaryHoursAvailable => mapped.OrderByDescending(t => t.SummaryHoursAvailable),
                Abstractions.ProjectStatusReports.GetProjectStatusReportsV1.SortColumn.SummaryPercentComplete => mapped.OrderByDescending(t => t.SummaryPercentCompleteSort),
                _ => mapped.OrderByDescending(t => t.Id),
            };

        sorted = sorted
            .ThenBy(t => t.StartDate)
            .ThenBy(t => t.ClientName.ToLower())
            .ThenBy(t => t.ProjectName.ToLower())
            .ThenBy(t => t.Id);

        mapped = sorted;

        if (request.Skip.HasValue)
        {
            mapped = mapped.Skip(request.Skip.Value);
        }

        if (request.Take.HasValue)
        {
            mapped = mapped.Take(request.Take.Value);
        }

        var response = new GetProjectStatusReportsV1.Response()
        {
            Records = await mapped.ToListAsync(ct),
            Total = total,
            TotalHours = totalHours,
        };

        return response;
    }

    public async Task<Result<GetProjectStatusReportTimeV1.Response>> GetProjectStatusReportTimeV1(GetProjectStatusReportTimeV1.Request request, CancellationToken ct = default)
    {
        var project = await _context.ProjectStatusReports
        .Where(t => t.Id == request.ProjectStatusReportId)
        .Select(psr => psr.Project)
        .FirstOrDefaultAsync();

        var records = _context.ProjectStatusReports
            .AsNoTracking()
            .Where(t => t.Id == request.ProjectStatusReportId)
            .SelectMany(t => t.Project.ChargeCode!.Times.Where(x => x.Date >= t.StartDate && x.Date <= t.EndDate && x.Status != TimeStatus.Unsubmitted))
            .AsQueryable();

        if (!string.IsNullOrEmpty(request.Search))
        {
            records = records.Where(t =>
                t.Staff.Name.ToLower().Contains(request.Search.ToLower()) ||
                t.ChargeCode.Code.ToLower().Contains(request.Search.ToLower()) ||
                t.Notes != null && t.Notes.ToLower().Contains(request.Search.ToLower())
            );
        }
        if (request.ProjectManagerId.HasValue)
        {
            records = records.Where(t => t.StaffId.Equals(request.ProjectManagerId));
        }
        if (request.ActivityId.HasValue)
        {
            records = records.Where(t => t.ActivityId.Equals(request.ActivityId));
        }


        var mapped = records
            .Select(t => new GetProjectStatusReportTimeV1.Record()
            {
                Id = t.Id,
                Status = t.Status,
                RejectionNotes = t.RejectionNotes,
                Task = t.Task,
                Hours = t.Hours,
                BillableHours = t.HoursApproved.HasValue ? t.HoursApproved.Value : t.Hours,
                ChargeCode = t.ChargeCode.Code,
                ChargeCodeId = t.ChargeCodeId,
                Date = t.Date,
                Description = t.Notes,
                StaffId = t.Staff.Id,
                StaffName = t.Staff.Name,
                ActivityId = t.ActivityId,
                ActivityName = t.Activity != null ? t.Activity.Name : null,
                CreatedAt = t.CreatedAt,
            });

        var total = await mapped.CountAsync(ct);
        var staff = mapped.GroupBy(t => new { t.StaffId, t.StaffName })
            .Select(t => new GetProjectStatusReportTimeV1.StaffRecord()
            {
                Id = t.Key.StaffId,
                Name = t.Key.StaffName,
                TotalHours = t.Sum(t => t.Hours)
            })
            .OrderBy(t => t.Name);


        var sorted = request.SortDirection == SortDirection.Asc
            ? request.SortBy switch
            {
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.BillableHours => mapped.OrderBy(t => t.BillableHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.Hours => mapped.OrderBy(t => t.Hours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.Date => mapped.OrderBy(t => t.Date),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.ChargeCode => mapped.OrderBy(t => t.ChargeCode.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.StaffName => mapped.OrderBy(t => t.StaffName.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.Activity => mapped.OrderBy(t => t.ActivityName!.ToLower()),
                _ => mapped.OrderBy(t => t.Id),
            }
            : request.SortBy switch
            {
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.BillableHours => mapped.OrderByDescending(t => t.BillableHours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.Hours => mapped.OrderByDescending(t => t.Hours),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.Date => mapped.OrderByDescending(t => t.Date),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.ChargeCode => mapped.OrderByDescending(t => t.ChargeCode.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.StaffName => mapped.OrderByDescending(t => t.StaffName.ToLower()),
                Abstractions.ProjectStatusReports.GetProjectStatusReportTimeV1.SortColumn.Activity => mapped.OrderByDescending(t => t.ActivityName!.ToLower()),
                _ => mapped.OrderByDescending(t => t.Id),
            };

        sorted = sorted
            .ThenBy(t => t.Date)
            .ThenBy(t => t.StaffName.ToLower())
            .ThenBy(t => t.CreatedAt);

        var response = new GetProjectStatusReportTimeV1.Response()
        {
            Records = await sorted.ToListAsync(ct),
            Staff = await staff.ToListAsync(ct),
            ProjectId = project != null ? project.Id : null,
            Total = total
        };

        return response;
    }

    public async Task<Result<ApproveProjectStatusReportTimeRequestV1.Response>> ApproveProjectStatusReportTimeRequestV1(ApproveProjectStatusReportTimeRequestV1.Request request, CancellationToken ct = default)
    {
        if (request.TimeIds == null || request.TimeIds.Count == 0)
        {
            return new ApproveProjectStatusReportTimeRequestV1.Response()
            {
                Approved = 0
            };
        }

        var timeIds = request.TimeIds.Distinct().ToList();

        // Resolve the PSR's date range and charge code once, then update Times
        // directly instead of joining through Project -> ChargeCode.
        var psr = await _context.ProjectStatusReports
            .AsNoTracking()
            .Where(t => t.Id == request.ProjectStatusReportId)
            .Select(t => new
            {
                t.StartDate,
                t.EndDate,
                ChargeCodeId = t.Project.ChargeCode == null ? (Guid?)null : t.Project.ChargeCode.Id
            })
            .FirstOrDefaultAsync(ct);

        if (psr == null || !psr.ChargeCodeId.HasValue)
        {
            return new ApproveProjectStatusReportTimeRequestV1.Response()
            {
                Approved = 0
            };
        }

        var acceptedAt = DateTime.UtcNow;

        // Single set-based update: only entries in the PSR period, on the
        // PSR's charge code, and in an acceptable status are touched.
        var approvedCount = await _context.Times
            .Where(x => x.ChargeCodeId == psr.ChargeCodeId.Value
                && x.Date >= psr.StartDate && x.Date <= psr.EndDate
                && timeIds.Contains(x.Id)
                && (x.Status == TimeStatus.Unsubmitted || x.Status == TimeStatus.Resubmitted || x.Status == TimeStatus.Submitted))
            .ExecuteUpdateAsync(t => t
                .SetProperty(x => x.Status, TimeStatus.Accepted)
                .SetProperty(x => x.AcceptedAt, acceptedAt)
                .SetProperty(x => x.AcceptedById, request.AcceptedById)
                // If the approved hours haven't been modified, use the time hours
                .SetProperty(x => x.HoursApproved, x => x.HoursApproved ?? x.Hours)
            , ct);

        return new ApproveProjectStatusReportTimeRequestV1.Response()
        {
            Approved = approvedCount
        };
    }

    public async Task<Result<RejectProjectStatusReportTimeV1.Response>> RejectProjectStatusReportTimeV1(RejectProjectStatusReportTimeV1.Request request, CancellationToken ct = default)
    {
        var time = await _context.ProjectStatusReports
            .Where(t => t.Id == request.ProjectStatusReportId)
            .SelectMany(t => t.Project.ChargeCode!.Times.Where(x => x.Date >= t.StartDate && x.Date <= t.EndDate && request.TimeId == x.Id))
            .SingleOrDefaultAsync(ct);

        if (time == null)
        {
            return Result.Fail("Unable to find time entry.");
        }

        time.Status = TimeStatus.Rejected;
        time.RejectionNotes = request.Notes;
        time.RejectedAt = DateTime.UtcNow;
        time.RejectedById = request.RejectedById;

        await _context.SaveChangesAsync(ct);

        _backgroundJobClient.Enqueue<EmailMessageService>(t => t.SendRejectTimeEntryEmail(time.Id, CancellationToken.None));

        return new RejectProjectStatusReportTimeV1.Response();
    }

    public async Task<Result<UnapproveProjectStatusReportTimeV1.Response>> UnapproveProjectStatusReportTimeV1(UnapproveProjectStatusReportTimeV1.Request request, CancellationToken ct = default)
    {
        var time = await _context.ProjectStatusReports
            .Where(t => t.Id == request.ProjectStatusReportId)
            .SelectMany(t => t.Project.ChargeCode!.Times.Where(x => x.Date >= t.StartDate && x.Date <= t.EndDate && request.TimeId == x.Id))
            .SingleOrDefaultAsync(ct);

        if (time == null)
        {
            return Result.Fail("Unable to find time entry.");
        }
        // This is TEMPORARY for making rejected time change to Pending

        // if(time.Status != TimeStatus.Accepted)
        // {
        //     return Result.Fail("Time entry is not accepted.");
        // }

        time.Status = TimeStatus.Submitted;

        await _context.SaveChangesAsync(ct);

        return new UnapproveProjectStatusReportTimeV1.Response();
    }

    public async Task<Result<UpdateProjectStatusReportTimeV1.Response>> UpdateProjectStatusReportTimeV1(UpdateProjectStatusReportTimeV1.Request request, CancellationToken ct = default)
    {
        var time = await _context.ProjectStatusReports
            .Where(t => t.Id == request.ProjectStatusReportId)
            .SelectMany(t => t.Project.ChargeCode!.Times.Where(x => x.Date >= t.StartDate && x.Date <= t.EndDate && request.TimeId == x.Id))
            .SingleOrDefaultAsync(ct);

        if (time == null)
        {
            return Result.Fail("Unable to find time entry.");
        }

        time.HoursApproved = request.BillableHours;
        time.Notes = request.Notes;
        time.Task = request.Task;
        time.ActivityId = request.ActivityId;
        // Only update the charge code when a valid id is provided so that the
        // association is never cleared (e.g. when the charge code is not in the
        // list of active charge codes and the client could not resolve its id).
        if (request.ChargeCodeId != Guid.Empty)
        {
            time.ChargeCodeId = request.ChargeCodeId;
        }

        await _context.SaveChangesAsync(ct);

        return new UpdateProjectStatusReportTimeV1.Response();
    }

    public async Task<Result<UpdateProjectStatusReportMarkdownV1.Response>> UpdateProjectStatusReportMarkdownV1(UpdateProjectStatusReportMarkdownV1.Request request, CancellationToken ct = default)
    {
        var psr = await _context.ProjectStatusReports.FindAsync(request.ProjectStatusReportId);
        if (psr == null)
        {
            return Result.Fail("Unable to find project status report.");
        }

        psr.Report = request.Report;

        await _context.SaveChangesAsync(ct);

        return new UpdateProjectStatusReportMarkdownV1.Response()
        {
            ProjectStatusReportId = psr.Id
        };
    }

    public async Task<Result<SubmitProjectStatusReportV1.Response>> SubmitProjectStatusReportV1(SubmitProjectStatusReportV1.Request request, CancellationToken ct = default)
    {
        var psr = await _context.ProjectStatusReports.FindAsync(request.ProjectStatusReportId);
        if (psr == null)
        {
            return Result.Fail("Unable to find project status report.");
        }

        if (psr.SubmittedAt.HasValue)
        {
            return Result.Fail("Project status report has already been submitted.");
        }
        if (DateOnly.FromDateTime(DateTime.Now).GetPeriodStartDate(Period.Week) == psr.StartDate)
        {
            return Result.Fail("Cannot submit project status report for current period");
        }

        psr.SubmittedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(ct);

        return new SubmitProjectStatusReportV1.Response()
        {
            ProjectStatusReportId = psr.Id,
            SubmittedAt = psr.SubmittedAt.Value
        };
    }

    public async Task<Result<PreviousProjectStatusReportV1.Response>> GetPreviousProjectStatusReportV1(PreviousProjectStatusReportV1.Request request, CancellationToken ct = default)
    {
        var psr = await _context.ProjectStatusReports.FindAsync(request.ProjectStatusReportId);

        if (psr == null)
        {
            return Result.Fail("Unable to find project status report.");
        }
        var previousPsr = await _context.ProjectStatusReports.AsNoTracking().Where(t => t.ProjectId == psr.ProjectId && t.StartDate < psr.StartDate).OrderByDescending(t => t.StartDate).FirstOrDefaultAsync();

        if (previousPsr == null)
        {
            return Result.Fail("Unable to find previous project status report.");
        }

        return new PreviousProjectStatusReportV1.Response()
        {
            ProjectStatusReportId = previousPsr.Id,
            Report = previousPsr.Report
        };
    }

    public async Task<Result<GetProjectStatusReportPointSummaryV1.Response>> GetProjectStatusReportPointSummaryV1(GetProjectStatusReportPointSummaryV1.Request request, CancellationToken ct = default)
    {
        var psr = await _context.ProjectStatusReports
            .AsNoTracking()
            .Include(t => t.Project)
            .ThenInclude(t => t.ChargeCode)
            .SingleOrDefaultAsync(t => t.Id == request.ProjectStatusReportId, ct);

        if (psr == null)
        {
            return Result.Fail("Unable to find project status report.");
        }

        if (psr.Project?.ChargeCode == null)
        {
            return Result.Fail("Project has no charge code.");
        }

        var startDate = psr.StartDate;
        var endDate = psr.EndDate;
        var chargeCodeId = psr.Project.ChargeCode.Id;

        var allocatedPoints = await _context.Points
            .AsNoTracking()
            .Where(t => t.ChargeCodeId == chargeCodeId && t.Date >= startDate && t.Date <= endDate)
            .GroupBy(t => t.StaffId)
            .Select(t => new
            {
                StaffId = t.Key,
                AllocatedPoints = t.Count(),
            })
            .ToDictionaryAsync(t => t.StaffId, ct);

        var utilizedPoints = await _context.Times
            .AsNoTracking()
            .Where(t => t.ChargeCodeId == chargeCodeId && t.Date >= startDate && t.Date <= endDate && t.Status != TimeStatus.Unsubmitted)
            .GroupBy(t => t.StaffId)
            .Select(t => new
            {
                StaffId = t.Key,
                UtilizedPoints = t.Sum(x => (x.Hours)) / 4m
            })
            .ToDictionaryAsync(t => t.StaffId, ct);

        var allStaffIds = allocatedPoints.Keys.Union(utilizedPoints.Keys).ToList();

        var staffRecords = await _context.Staff
            .AsNoTracking()
            .Where(t => allStaffIds.Contains(t.Id))
            .Select(t => new GetProjectStatusReportPointSummaryV1.PointSummaryStaffRecord()
            {
                StaffId = t.Id,
                StaffName = t.Name,
                AllocatedPoints = allocatedPoints.ContainsKey(t.Id) ? allocatedPoints[t.Id].AllocatedPoints : 0,
                UtilizedPoints = utilizedPoints.ContainsKey(t.Id) ? utilizedPoints[t.Id].UtilizedPoints : 0,
            })
            .OrderBy(t => t.StaffName)
            .ToListAsync(ct);

        return new GetProjectStatusReportPointSummaryV1.Response()
        {
            Staff = staffRecords,
        };
    }
}