using System.Text.RegularExpressions;

namespace KnustHallMaintenance.Helpers;

public static class LocationHelper
{
    // Room codes look like "B12" or "A03"; anything else ("Block A Washroom")
    // is a shared place and is shown as written.
    private static readonly Regex RoomCode = new(
        @"^[A-Za-z]{0,3}\d{1,4}[A-Za-z]?$",
        RegexOptions.Compiled);

    /// <summary>"Room B12" for a room, the name itself for a shared place.</summary>
    public static string Display(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            return string.Empty;
        }

        return RoomCode.IsMatch(location)
            ? $"Room {location}"
            : location;
    }
}
