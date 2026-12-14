namespace KnustHallMaintenance.Models;

/// <summary>
/// The single list of hall names used across the app. Complaints, students and
/// staff are matched on these exact strings, so every part of the system must
/// draw hall names from here.
/// </summary>
public static class KnustHalls
{
    public static readonly IReadOnlyList<string> All = new[]
    {
        "Unity Hall",
        "Independence Hall",
        "Republic Hall",
        "Queen Elizabeth II Hall",
        "Africa Hall",
        "University Hall"
    };

    public static bool IsValid(string? hall) =>
        hall != null && All.Contains(hall);
}
