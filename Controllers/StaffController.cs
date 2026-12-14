using System.Security.Claims;
using KnustHallMaintenance.Models;
using KnustHallMaintenance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KnustHallMaintenance.Controllers;

[Authorize(Roles = "HallStaff,Maintenance")]
public class StaffController : Controller
{
    private readonly IComplaintService _complaintService;
    private readonly IUserService _userService;
    private readonly ComplaintSlaService _slaService;
    private readonly RepeatIssueService _repeatIssues;
    private readonly PhotoStorage _photos;
    private readonly ILogger<StaffController> _logger;

    public StaffController(
        IComplaintService complaintService,
        IUserService userService,
        ComplaintSlaService slaService,
        RepeatIssueService repeatIssues,
        PhotoStorage photos,
        ILogger<StaffController> logger)
    {
        _complaintService = complaintService;
        _userService = userService;
        _slaService = slaService;
        _repeatIssues = repeatIssues;
        _photos = photos;
        _logger = logger;
    }

    private int CurrentUserId =>
        int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!
        );

    public async Task<IActionResult> Index(
        ComplaintStatus? status,
        ComplaintCategory? category)
    {
        var isMaintenance =
            User.IsInRole(nameof(UserRole.Maintenance));

        List<Complaint> complaints;
        List<RepeatHotspot> hotspots;

        if (isMaintenance)
        {
            complaints =
                await _complaintService.GetAssignedToAsync(
                    CurrentUserId,
                    status,
                    category);

            hotspots =
                await _repeatIssues.GetHotspotsAsync(
                    User.FindFirstValue("Hall"));
        }
        else
        {
            var hall =
                User.FindFirstValue("Hall");

            if (string.IsNullOrWhiteSpace(hall))
            {
                return Forbid();
            }

            complaints =
                await _complaintService.GetForHallAsync(
                    hall,
                    status,
                    category);

            hotspots =
                await _repeatIssues.GetHotspotsAsync(hall);
        }

        ViewBag.Hotspots = isMaintenance
            ? new List<RepeatHotspot>()
            : hotspots;

        ViewBag.RepeatIds =
            RepeatIssueService.MarkRepeats(complaints, hotspots);

        ViewBag.StatusFilter = status;
        ViewBag.CategoryFilter = category;
        ViewBag.IsMaintenance = isMaintenance;

        ViewBag.SubmittedCount =
            complaints.Count(
                c => c.Status == ComplaintStatus.Submitted);

        ViewBag.AssignedCount =
            complaints.Count(
                c => c.Status == ComplaintStatus.Assigned);

        ViewBag.InProgressCount =
            complaints.Count(
                c => c.Status == ComplaintStatus.InProgress);

        ViewBag.ResolvedCount =
            complaints.Count(
                c => c.Status == ComplaintStatus.Resolved);

        ViewBag.OverdueCount =
            complaints.Count(
                c => _slaService.IsOverdue(c));

        ViewBag.NeedsAttentionCount =
            complaints.Count(
                c => _slaService.NeedsAttention(c));

        var overdueComplaints =
            complaints
                .Where(c => _slaService.IsOverdue(c))
                .OrderBy(c => c.DueAt)
                .ToList();

        var attentionComplaints =
            complaints
                .Where(c =>
                    !_slaService.IsOverdue(c) &&
                    _slaService.NeedsAttention(c))
                .OrderBy(c => c.LastActivityAt)
                .ToList();

        ViewBag.OverdueComplaints =
            overdueComplaints;

        ViewBag.AttentionComplaints =
            attentionComplaints;

        foreach (var complaint in complaints)
        {
            ViewData[$"Overdue_{complaint.Id}"] =
                _slaService.IsOverdue(complaint);

            ViewData[$"NeedsAttention_{complaint.Id}"] =
                _slaService.NeedsAttention(complaint);
        }

        return View(complaints);
    }

    public async Task<IActionResult> Details(int id)
    {
        var complaint =
            await _complaintService.GetByIdAsync(id);

        if (complaint == null)
        {
            return NotFound();
        }

        if (User.IsInRole(nameof(UserRole.Maintenance)) &&
            complaint.AssignedToId != CurrentUserId)
        {
            return Forbid();
        }

        if (User.IsInRole(nameof(UserRole.HallStaff)))
        {
            var hall =
                User.FindFirstValue("Hall");

            if (string.IsNullOrWhiteSpace(hall) ||
                !string.Equals(
                    hall,
                    complaint.Hall,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Forbid();
            }
        }

        ViewBag.IsMaintenance =
            User.IsInRole(nameof(UserRole.Maintenance));

        ViewBag.IsOverdue =
            _slaService.IsOverdue(complaint);

        ViewBag.NeedsAttention =
            _slaService.NeedsAttention(complaint);

        ViewBag.MaintenanceStaff =
            await _userService.GetMaintenanceStaffAsync(
                complaint.Hall);

        ViewBag.RelatedComplaints =
            await _repeatIssues.GetRelatedAsync(complaint);

        return View(complaint);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "HallStaff")]
    public async Task<IActionResult> Assign(
        int complaintId,
        int assignToId)
    {
        var assigned =
            await _complaintService.AssignAsync(
                complaintId,
                CurrentUserId,
                assignToId);

        if (!assigned)
        {
            // Forbid() would bounce to the login page (AccessDeniedPath);
            // explain on the request page instead.
            TempData["Error"] =
                "The request could not be assigned. Choose an active technician from this hall who isn't already assigned.";

            return RedirectToAction(
                nameof(Details),
                new { id = complaintId });
        }

        TempData["Success"] =
            "Maintenance request assigned successfully.";

        return RedirectToAction(
            nameof(Details),
            new { id = complaintId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Maintenance")]
    public async Task<IActionResult> UpdateStatus(
        int complaintId,
        ComplaintStatus status,
        string? note,
        List<IFormFile>? completionPhotos)
    {
        if (status == ComplaintStatus.Submitted ||
            !Enum.IsDefined(status) ||
            note?.Length > 2000)
        {
            return BadRequest();
        }

        completionPhotos ??= new List<IFormFile>();

        IActionResult BackWithError(string message)
        {
            TempData["Error"] = message;

            return RedirectToAction(
                nameof(Details),
                new { id = complaintId });
        }

        if (status == ComplaintStatus.Resolved &&
            completionPhotos.Count == 0)
        {
            return BackWithError(
                "Add at least one photo of the finished repair before marking the request resolved.");
        }

        var photoErrors =
            await _photos.ValidateAsync(completionPhotos);

        if (photoErrors.Count > 0)
        {
            return BackWithError(string.Join(" ", photoErrors));
        }

        List<SavedPhoto> saved = new();
        bool updated;

        try
        {
            saved = await _photos.SaveAsync(completionPhotos);

            updated =
                await _complaintService.UpdateStatusAsync(
                    complaintId,
                    status,
                    note,
                    CurrentUserId,
                    saved.Select(p => p.WebPath).ToList());
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to update work order {ComplaintId}",
                complaintId);

            _photos.Delete(saved);

            return BackWithError(
                "There was a problem saving the update. Please try again.");
        }

        if (!updated)
        {
            _photos.Delete(saved);

            return BackWithError(
                "This work order can't be updated. It may have been reassigned or already confirmed as fixed.");
        }

        TempData["Success"] =
            "Work order updated.";

        return RedirectToAction(
            nameof(Details),
            new { id = complaintId });
    }
}