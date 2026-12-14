using System.Security.Claims;
using KnustHallMaintenance.Models;
using KnustHallMaintenance.Models.ViewModels;
using KnustHallMaintenance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KnustHallMaintenance.Controllers;

[Authorize(Roles = "Student")]
public class ComplaintsController : Controller
{
    private readonly IComplaintService _service;
    private readonly PhotoStorage _photos;
    private readonly ReportLocationService _locations;
    private readonly ILogger<ComplaintsController> _logger;

    public ComplaintsController(
        IComplaintService service,
        PhotoStorage photos,
        ReportLocationService locations,
        ILogger<ComplaintsController> logger)
    {
        _service = service;
        _photos = photos;
        _locations = locations;
        _logger = logger;
    }

    private int CurrentUserId =>
        int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!
        );

    private string CurrentStudentHall =>
        User.FindFirstValue("Hall") ?? string.Empty;

    private string CurrentStudentRoom =>
        User.FindFirstValue("RoomNumber") ?? string.Empty;

    public async Task<IActionResult> MyComplaints()
    {
        var complaints =
            await _service.GetForStudentAsync(CurrentUserId);

        return View(complaints);
    }

    /// <summary>
    /// The URL printed in each QR code. Kept short so the code stays easy to
    /// scan; a signed-out student is sent to log in and brought back here.
    /// </summary>
    [HttpGet("/r/{code}")]
    public IActionResult FromQr(string code)
    {
        return RedirectToAction(
            nameof(Create),
            new { location = code });
    }

    [HttpGet]
    public async Task<IActionResult> Create(string? location)
    {
        var model = new ComplaintCreateViewModel();

        if (!string.IsNullOrWhiteSpace(location))
        {
            var place = await _locations.FindByCodeAsync(location);

            if (place == null)
            {
                TempData["Error"] =
                    "That QR code is no longer in use. You can still report the issue for your own room below.";
            }
            else
            {
                model.LocationCode = place.Code;
            }
        }

        await FillLocationAsync(model);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        ComplaintCreateViewModel model)
    {
        if (!await FillLocationAsync(model))
        {
            ModelState.AddModelError(
                string.Empty,
                "That QR location is no longer in use. Please scan the code again or report for your own room.");
        }

        if (!Enum.IsDefined(model.Category))
        {
            ModelState.AddModelError(
                nameof(model.Category),
                "Please select a valid complaint category.");
        }

        var uploadedPhotos =
            Request.HasFormContentType
                ? Request.Form.Files
                    .Where(f => string.Equals(
                        f.Name,
                        "Photos",
                        StringComparison.OrdinalIgnoreCase))
                    .ToList()
                : new List<IFormFile>();

        foreach (var error in await _photos.ValidateAsync(uploadedPhotos))
        {
            ModelState.AddModelError("Photos", error);
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        List<SavedPhoto> saved = new();

        try
        {
            saved = await _photos.SaveAsync(uploadedPhotos);

            var complaint = new Complaint
            {
                StudentId = CurrentUserId,
                Category = model.Category,
                Description = model.Description,
                Hall = model.Hall!,
                RoomNumber = model.RoomNumber!,
                PhotoPath = saved.FirstOrDefault()?.WebPath
            };

            foreach (var photo in saved)
            {
                complaint.Photos.Add(new ComplaintPhoto
                {
                    PhotoPath = photo.WebPath,
                    Kind = PhotoKind.Report,
                    UploadedAt = DateTime.Now
                });
            }

            await _service.CreateAsync(complaint);

            TempData["Success"] =
                $"Your request for {model.Hall} · {model.RoomNumber} has been submitted.";

            return RedirectToAction(nameof(MyComplaints));
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to submit complaint for student {StudentId}",
                CurrentUserId);

            _photos.Delete(saved);

            ModelState.AddModelError(
                string.Empty,
                "There was a problem submitting the request.");

            return View(model);
        }
    }

    public async Task<IActionResult> Details(int id)
    {
        var complaint =
            await _service.GetByIdAsync(id);

        if (complaint == null ||
            complaint.StudentId != CurrentUserId)
        {
            return NotFound();
        }

        return View(complaint);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmResolution(
        int complaintId,
        bool confirmed,
        string? note)
    {
        if (note?.Length > 2000)
        {
            TempData["Error"] =
                "Your note is too long. Please keep it under 2000 characters.";

            return RedirectToAction(
                nameof(Details),
                new { id = complaintId }
            );
        }

        var success =
            await _service.ConfirmResolutionAsync(
                complaintId,
                CurrentUserId,
                confirmed,
                note);

        if (!success)
        {
            return NotFound();
        }

        TempData["Success"] = confirmed
            ? "Thank you. The maintenance request has been confirmed as resolved."
            : "The request has been reopened and sent back to the maintenance team.";

        return RedirectToAction(
            nameof(Details),
            new { id = complaintId }
        );
    }

    /// <summary>
    /// Sets the hall and location from the scanned QR code, or from the
    /// student's own room. Never trusts hall/room values posted by the browser.
    /// Returns false when a posted QR code no longer exists.
    /// </summary>
    private async Task<bool> FillLocationAsync(
        ComplaintCreateViewModel model)
    {
        if (!string.IsNullOrEmpty(model.LocationCode))
        {
            var place = await _locations.FindByCodeAsync(model.LocationCode);

            if (place != null)
            {
                model.LocationCode = place.Code;
                model.Hall = place.Hall;
                model.RoomNumber = place.Name;
                return true;
            }

            model.LocationCode = null;
            model.Hall = CurrentStudentHall;
            model.RoomNumber = CurrentStudentRoom;
            return false;
        }

        model.Hall = CurrentStudentHall;
        model.RoomNumber = CurrentStudentRoom;
        return true;
    }
}
