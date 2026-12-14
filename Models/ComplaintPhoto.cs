namespace KnustHallMaintenance.Models;

public enum PhotoKind
{
    /// <summary>Taken by the student when reporting the problem.</summary>
    Report = 0,

    /// <summary>Taken by the technician as proof the repair was done.</summary>
    Completion = 1
}

public class ComplaintPhoto
{
    public int Id { get; set; }

    public int ComplaintId { get; set; }
    public Complaint Complaint { get; set; } = null!;

    public string PhotoPath { get; set; } = string.Empty;

    public PhotoKind Kind { get; set; } = PhotoKind.Report;

    public DateTime UploadedAt { get; set; } = DateTime.Now;
}
