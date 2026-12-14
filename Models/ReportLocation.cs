using System.ComponentModel.DataAnnotations;

namespace KnustHallMaintenance.Models;

/// <summary>
/// A place in a hall that has a printed QR code on it (a room door, a
/// washroom, a corridor). Scanning the code opens the report form with the
/// hall and location already filled in.
/// </summary>
public class ReportLocation
{
    public int Id { get; set; }

    /// <summary>
    /// Short random code printed in the QR URL (/r/{Code}). Random rather
    /// than the row id so printed codes don't reveal or depend on database ids.
    /// </summary>
    [Required]
    [MaxLength(12)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Hall { get; set; } = string.Empty;

    /// <summary>Room number ("B12") or a shared place ("Block A Washroom").</summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
