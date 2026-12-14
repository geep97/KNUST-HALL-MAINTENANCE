using System.Globalization;
using KnustHallMaintenance.Data;
using KnustHallMaintenance.Models;
using KnustHallMaintenance.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace KnustHallMaintenance.Services;

public class InsightsService
{
    /// <summary>The periods the dashboard offers, in days (null = all time).</summary>
    public static readonly int?[] Periods = { 30, 90, 365, null };

    private readonly ApplicationDbContext _context;
    private readonly RepeatIssueService _repeatIssues;
    private readonly IUserService _userService;

    public InsightsService(
        ApplicationDbContext context,
        RepeatIssueService repeatIssues,
        IUserService userService)
    {
        _context = context;
        _repeatIssues = repeatIssues;
        _userService = userService;
    }

    public async Task<InsightsViewModel> GetAsync(int? days)
    {
        if (!Periods.Contains(days))
        {
            days = 90;
        }

        var now = DateTime.Now;
        DateTime? since = days.HasValue ? now.Date.AddDays(-days.Value + 1) : null;

        // Only the columns the dashboard needs; the dataset is a university's
        // complaints, small enough to aggregate in memory.
        var rows = await _context.Complaints
            .AsNoTracking()
            .Select(c => new Row(
                c.Hall,
                c.Category,
                c.Status,
                c.DateCreated,
                c.DateResolved,
                c.AssignedAt,
                c.DueAt,
                c.AssignedToId))
            .ToListAsync();

        var inPeriod = since.HasValue
            ? rows.Where(r => r.DateCreated >= since.Value).ToList()
            : rows;

        var resolved = inPeriod
            .Where(r => r.Status == ComplaintStatus.Resolved && r.DateResolved.HasValue)
            .ToList();

        var withDeadline = resolved.Where(r => r.DueAt.HasValue).ToList();

        var model = new InsightsViewModel
        {
            Days = days,
            PeriodLabel = days.HasValue ? $"Last {days} days" : "All time",
            Reported = inPeriod.Count,
            Resolved = resolved.Count,
            ResolvedWithDeadline = withDeadline.Count,
            ResolvedOnTime = withDeadline.Count(r => r.DateResolved <= r.DueAt),
            AverageFixHours = resolved.Count == 0
                ? null
                : resolved.Average(r => (r.DateResolved!.Value - r.DateCreated).TotalHours),

            OpenNow = rows.Count(r => r.Status != ComplaintStatus.Resolved),
            OverdueNow = rows.Count(r =>
                r.Status != ComplaintStatus.Resolved &&
                r.DueAt.HasValue &&
                r.DueAt.Value < now),

            // Every hall and category, zeros included, in a fixed order, so a
            // quiet hall is visible rather than missing from the chart.
            ByHall = KnustHalls.All
                .Select(h => new ChartBar(h, inPeriod.Count(r => r.Hall == h)))
                .Concat(inPeriod
                    .Where(r => !KnustHalls.IsValid(r.Hall))
                    .GroupBy(r => r.Hall)
                    .Select(g => new ChartBar(g.Key, g.Count())))
                .ToList(),

            ByCategory = Enum.GetValues<ComplaintCategory>()
                .Select(c => new ChartBar(c.ToString(), inPeriod.Count(r => r.Category == c)))
                .ToList(),

            Hotspots = await _repeatIssues.GetHotspotsAsync()
        };

        BuildTrend(model, inPeriod, since, now);

        model.Technicians = await BuildTechniciansAsync(inPeriod);

        return model;
    }

    private static void BuildTrend(
        InsightsViewModel model,
        List<Row> inPeriod,
        DateTime? since,
        DateTime now)
    {
        // Weekly buckets for the short periods, monthly otherwise.
        if (model.Days is <= 90)
        {
            model.TrendUnit = "week";

            var start = StartOfWeek(since!.Value);

            for (var week = start; week <= now; week = week.AddDays(7))
            {
                var end = week.AddDays(7);
                var count = inPeriod.Count(r => r.DateCreated >= week && r.DateCreated < end);

                model.Trend.Add(new ChartBar(
                    week.ToString("d MMM", CultureInfo.InvariantCulture),
                    count,
                    $"Week of {week.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}"));
            }

            return;
        }

        model.TrendUnit = "month";

        var firstMonth = since.HasValue
            ? new DateTime(since.Value.Year, since.Value.Month, 1)
            : inPeriod.Count == 0
                ? new DateTime(now.Year, now.Month, 1)
                : new DateTime(
                    inPeriod.Min(r => r.DateCreated).Year,
                    inPeriod.Min(r => r.DateCreated).Month,
                    1);

        // At least 6 months on screen so a new system still shows a trend line.
        var sixMonthsBack = new DateTime(now.Year, now.Month, 1).AddMonths(-5);

        if (firstMonth > sixMonthsBack)
        {
            firstMonth = sixMonthsBack;
        }

        for (var month = firstMonth; month <= now; month = month.AddMonths(1))
        {
            var end = month.AddMonths(1);
            var count = inPeriod.Count(r => r.DateCreated >= month && r.DateCreated < end);

            model.Trend.Add(new ChartBar(
                month.ToString("MMM yy", CultureInfo.InvariantCulture),
                count,
                month.ToString("MMMM yyyy", CultureInfo.InvariantCulture)));
        }
    }

    private async Task<List<TechnicianStats>> BuildTechniciansAsync(List<Row> inPeriod)
    {
        var roles = await _userService.GetPrimaryRolesAsync();

        var technicianIds = roles
            .Where(r => r.Value == UserRole.Maintenance)
            .Select(r => r.Key)
            .ToList();

        var technicians = await _context.Users
            .AsNoTracking()
            .Where(u => technicianIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName, u.Hall })
            .ToListAsync();

        return technicians
            .Select(t =>
            {
                // Credit goes to the technician the request is assigned to now.
                var theirs = inPeriod.Where(r => r.AssignedToId == t.Id).ToList();

                var done = theirs
                    .Where(r =>
                        r.Status == ComplaintStatus.Resolved &&
                        r.DateResolved.HasValue &&
                        r.AssignedAt.HasValue)
                    .ToList();

                var withDeadline = done.Where(r => r.DueAt.HasValue).ToList();

                return new TechnicianStats
                {
                    Id = t.Id,
                    Name = t.FullName,
                    Hall = t.Hall ?? string.Empty,
                    Assigned = theirs.Count,
                    Resolved = done.Count,
                    Open = theirs.Count(r => r.Status != ComplaintStatus.Resolved),
                    AverageFixHours = done.Count == 0
                        ? null
                        : done.Average(r => (r.DateResolved!.Value - r.AssignedAt!.Value).TotalHours),
                    ResolvedWithDeadline = withDeadline.Count,
                    ResolvedOnTime = withDeadline.Count(r => r.DateResolved <= r.DueAt)
                };
            })
            .OrderBy(t => t.Hall)
            .ThenByDescending(t => t.Assigned)
            .ThenBy(t => t.Name)
            .ToList();
    }

    private static DateTime StartOfWeek(DateTime date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7; // Monday-based weeks
        return date.Date.AddDays(-offset);
    }

    private record Row(
        string Hall,
        ComplaintCategory Category,
        ComplaintStatus Status,
        DateTime DateCreated,
        DateTime? DateResolved,
        DateTime? AssignedAt,
        DateTime? DueAt,
        int? AssignedToId);
}
