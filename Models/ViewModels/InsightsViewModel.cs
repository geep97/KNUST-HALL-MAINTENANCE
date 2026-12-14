using KnustHallMaintenance.Services;

namespace KnustHallMaintenance.Models.ViewModels;

public class InsightsViewModel
{
    /// <summary>Selected period in days; null means all time.</summary>
    public int? Days { get; set; }

    public string PeriodLabel { get; set; } = string.Empty;

    // Headline figures (complaints reported within the period)
    public int Reported { get; set; }
    public int Resolved { get; set; }
    public int ResolvedWithDeadline { get; set; }
    public int ResolvedOnTime { get; set; }

    /// <summary>Share of resolved requests (that had a deadline) fixed on time; null when none.</summary>
    public double? OnTimeRate =>
        ResolvedWithDeadline == 0
            ? null
            : (double)ResolvedOnTime / ResolvedWithDeadline;

    /// <summary>Average hours from report to resolution; null when nothing was resolved.</summary>
    public double? AverageFixHours { get; set; }

    // Current state (not limited by the period)
    public int OpenNow { get; set; }
    public int OverdueNow { get; set; }

    public List<ChartBar> ByHall { get; set; } = new();
    public List<ChartBar> ByCategory { get; set; } = new();

    /// <summary>Reports per week (short periods) or per month (long ones).</summary>
    public List<ChartBar> Trend { get; set; } = new();
    public string TrendUnit { get; set; } = "month";

    public List<TechnicianStats> Technicians { get; set; } = new();

    public List<RepeatHotspot> Hotspots { get; set; } = new();
}

public record ChartBar(string Label, int Value, string? Detail = null);

public class TechnicianStats
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Hall { get; set; } = string.Empty;
    public int Assigned { get; set; }
    public int Resolved { get; set; }
    public int Open { get; set; }
    public double? AverageFixHours { get; set; }
    public int ResolvedWithDeadline { get; set; }
    public int ResolvedOnTime { get; set; }

    public double? OnTimeRate =>
        ResolvedWithDeadline == 0
            ? null
            : (double)ResolvedOnTime / ResolvedWithDeadline;
}
