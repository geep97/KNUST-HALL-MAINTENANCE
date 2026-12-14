using System.ComponentModel.DataAnnotations.Schema;

namespace KnustHallMaintenance.Models;

public class ComplaintUpdate
{
    public int Id { get; set; }

    public int ComplaintId { get; set; }
    public Complaint? Complaint { get; set; }

    // Exactly one author is set: a staff member (UpdatedBy) or the
    // student who raised the complaint (StudentAuthor).
    public int? UpdatedById { get; set; }
    public ApplicationUser? UpdatedBy { get; set; }

    public int? StudentAuthorId { get; set; }
    public Student? StudentAuthor { get; set; }

    public string Note { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;

    [NotMapped]
    public bool IsFromStudent => StudentAuthorId.HasValue;

    [NotMapped]
    public string AuthorName =>
        UpdatedBy?.FullName
        ?? StudentAuthor?.FullName
        ?? string.Empty;
}
