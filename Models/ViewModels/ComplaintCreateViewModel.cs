using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace KnustHallMaintenance.Models.ViewModels;

public class ComplaintCreateViewModel
{
    [Required(ErrorMessage = "Please select a complaint category.")]
    public ComplaintCategory Category { get; set; }

    [Required(ErrorMessage = "Please describe the issue.")]
    [StringLength(
        2000,
        ErrorMessage = "The description cannot exceed 2000 characters."
    )]
    public string Description { get; set; } = string.Empty;

    public string? Hall { get; set; }

    public string? RoomNumber { get; set; }

    /// <summary>
    /// Set when the student arrived by scanning a QR code. Only the code is
    /// posted back; the hall and location are looked up again on submit, so
    /// they can't be edited in the browser.
    /// </summary>
    public string? LocationCode { get; set; }

    public bool IsFromQr => !string.IsNullOrEmpty(LocationCode);

    public List<IFormFile> Photos { get; set; } = new();
}