using KnustHallMaintenance.Data;
using KnustHallMaintenance.Models;
using Microsoft.EntityFrameworkCore;

namespace KnustHallMaintenance.Services;

/// <summary>
/// Spots places that keep breaking: the same kind of problem reported at the
/// same hall location again and again. Those usually need a proper fix (new
/// pipework, rewiring) rather than another quick repair.
/// </summary>
public class RepeatIssueService
{
    public static readonly TimeSpan Window = TimeSpan.FromDays(60);

    /// <summary>Reports of one kind at one place within the window that make it a repeat problem.</summary>
    public const int Threshold = 3;

    private readonly ApplicationDbContext _context;

    public RepeatIssueService(ApplicationDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Other reports of the same problem at the same place within the window
    /// either side of this complaint, oldest first. A repeat problem when
    /// <c>related.Count + 1 >= Threshold</c>.
    /// </summary>
    public Task<List<Complaint>> GetRelatedAsync(Complaint complaint)
    {
        var from = complaint.DateCreated - Window;
        var to = complaint.DateCreated + Window;

        return _context.Complaints
            .AsNoTracking()
            .Where(c =>
                c.Id != complaint.Id &&
                c.Hall == complaint.Hall &&
                c.RoomNumber == complaint.RoomNumber &&
                c.Category == complaint.Category &&
                c.DateCreated >= from &&
                c.DateCreated <= to)
            .OrderBy(c => c.DateCreated)
            .ToListAsync();
    }

    /// <summary>
    /// Places with at least <see cref="Threshold"/> reports of one kind in the
    /// last <see cref="Window"/>, worst first. Pass a hall to limit to it.
    /// </summary>
    public async Task<List<RepeatHotspot>> GetHotspotsAsync(string? hall = null)
    {
        var since = DateTime.Now - Window;

        var query = _context.Complaints
            .Where(c => c.DateCreated >= since);

        if (!string.IsNullOrWhiteSpace(hall))
        {
            query = query.Where(c => c.Hall == hall);
        }

        var groups = await query
            .GroupBy(c => new { c.Hall, c.RoomNumber, c.Category })
            .Where(g => g.Count() >= Threshold)
            .Select(g => new RepeatHotspot(
                g.Key.Hall,
                g.Key.RoomNumber,
                g.Key.Category,
                g.Count(),
                g.Count(c => c.Status != ComplaintStatus.Resolved),
                g.Max(c => c.DateCreated),
                g.OrderByDescending(c => c.DateCreated).Select(c => c.Id).First()))
            .ToListAsync();

        return groups
            .OrderByDescending(h => h.ReportCount)
            .ThenByDescending(h => h.LastReported)
            .ToList();
    }

    /// <summary>Which of these complaints sit in a current hotspot.</summary>
    public static HashSet<int> MarkRepeats(
        IEnumerable<Complaint> complaints,
        IEnumerable<RepeatHotspot> hotspots)
    {
        var since = DateTime.Now - Window;

        var keys = hotspots
            .Select(h => (h.Hall, h.Location, h.Category))
            .ToHashSet();

        return complaints
            .Where(c =>
                c.DateCreated >= since &&
                keys.Contains((c.Hall, c.RoomNumber, c.Category)))
            .Select(c => c.Id)
            .ToHashSet();
    }
}

public record RepeatHotspot(
    string Hall,
    string Location,
    ComplaintCategory Category,
    int ReportCount,
    int OpenCount,
    DateTime LastReported,
    int LatestComplaintId);
