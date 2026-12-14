using KnustHallMaintenance.Data;
using KnustHallMaintenance.Models;
using Microsoft.EntityFrameworkCore;

namespace KnustHallMaintenance.Services;

public class ComplaintService : IComplaintService
{
    private readonly ApplicationDbContext _context;
    private readonly IUserService _userService;
    private readonly ComplaintSlaService _slaService;

    public ComplaintService(
        ApplicationDbContext context,
        IUserService userService,
        ComplaintSlaService slaService)
    {
        _context = context;
        _userService = userService;
        _slaService = slaService;
    }

    public async Task<Complaint> CreateAsync(Complaint complaint)
    {
        var now = DateTime.Now;

        complaint.Status = ComplaintStatus.Submitted;
        complaint.DateCreated = now;
        complaint.LastActivityAt = now;
        complaint.AssignedAt = null;
        complaint.StartedAt = null;
        complaint.DueAt = null;
        complaint.DateResolved = null;
        complaint.ResolutionConfirmed = null;
        complaint.ResolutionConfirmedAt = null;

        _context.Complaints.Add(complaint);

        await _context.SaveChangesAsync();

        return complaint;
    }

    public async Task<List<Complaint>> GetForStudentAsync(
        int studentId)
    {
        return await _context.Complaints
            .AsSplitQuery()
            .Include(c => c.AssignedTo)
            .Include(c => c.Photos)
            .Include(c => c.Updates)
                .ThenInclude(u => u.UpdatedBy)
            .Include(c => c.Updates)
                .ThenInclude(u => u.StudentAuthor)
            .Where(c => c.StudentId == studentId)
            .OrderByDescending(c => c.DateCreated)
            .ToListAsync();
    }

    public async Task<List<Complaint>> GetAllAsync(
        ComplaintStatus? statusFilter = null,
        ComplaintCategory? categoryFilter = null)
    {
        var query = _context.Complaints
            .Include(c => c.Student)
            .Include(c => c.AssignedTo)
            .AsQueryable();

        if (statusFilter.HasValue)
        {
            query = query.Where(
                c => c.Status == statusFilter.Value);
        }

        if (categoryFilter.HasValue)
        {
            query = query.Where(
                c => c.Category == categoryFilter.Value);
        }

        return await query
            .OrderByDescending(c => c.DateCreated)
            .ToListAsync();
    }

    public async Task<List<Complaint>> GetForHallAsync(
        string hall,
        ComplaintStatus? statusFilter = null,
        ComplaintCategory? categoryFilter = null)
    {
        var query = _context.Complaints
            .Include(c => c.Student)
            .Include(c => c.AssignedTo)
            .Where(c => c.Hall == hall)
            .AsQueryable();

        if (statusFilter.HasValue)
        {
            query = query.Where(
                c => c.Status == statusFilter.Value);
        }

        if (categoryFilter.HasValue)
        {
            query = query.Where(
                c => c.Category == categoryFilter.Value);
        }

        return await query
            .OrderByDescending(c => c.DateCreated)
            .ToListAsync();
    }

    public async Task<List<Complaint>> GetAssignedToAsync(
        int maintenanceId,
        ComplaintStatus? statusFilter = null,
        ComplaintCategory? categoryFilter = null)
    {
        var query = _context.Complaints
            .Include(c => c.Student)
            .Include(c => c.AssignedTo)
            .Where(c => c.AssignedToId == maintenanceId)
            .AsQueryable();

        if (statusFilter.HasValue)
        {
            query = query.Where(
                c => c.Status == statusFilter.Value);
        }

        if (categoryFilter.HasValue)
        {
            query = query.Where(
                c => c.Category == categoryFilter.Value);
        }

        return await query
            .OrderByDescending(c => c.DateCreated)
            .ToListAsync();
    }

    public async Task<Complaint?> GetByIdAsync(int id)
    {
        return await _context.Complaints
            .AsSplitQuery()
            .Include(c => c.Student)
            .Include(c => c.AssignedTo)
            .Include(c => c.Photos)
            .Include(c => c.Updates)
                .ThenInclude(u => u.UpdatedBy)
            .Include(c => c.Updates)
                .ThenInclude(u => u.StudentAuthor)
            .FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<bool> AssignAsync(
        int complaintId,
        int staffId,
        int assignToId)
    {
        var complaint = await _context.Complaints
            .Include(c => c.AssignedTo)
            .FirstOrDefaultAsync(c => c.Id == complaintId);

        if (complaint == null)
        {
            return false;
        }

        if (complaint.AssignedToId == assignToId)
        {
            return false;
        }

        // A resolved request is closed (or awaiting the student's
        // confirmation); re-assigning it would wipe its resolution.
        if (complaint.Status == ComplaintStatus.Resolved)
        {
            return false;
        }

        var staff = await _userService.GetByIdAsync(staffId);

        if (staff == null || !staff.IsActive)
        {
            return false;
        }

        var isHallStaff = await _userService.IsInRoleAsync(
            staff,
            UserRole.HallStaff);

        if (!isHallStaff)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(staff.Hall))
        {
            return false;
        }

        if (!string.Equals(
                staff.Hall,
                complaint.Hall,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var assignee = await _userService.GetByIdAsync(assignToId);

        if (assignee == null || !assignee.IsActive)
        {
            return false;
        }

        var isMaintenance = await _userService.IsInRoleAsync(
            assignee,
            UserRole.Maintenance);

        if (!isMaintenance)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(assignee.Hall))
        {
            return false;
        }

        if (!string.Equals(
                assignee.Hall,
                complaint.Hall,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var now = DateTime.Now;

        var previousAssignee = complaint.AssignedTo;
        var isReassignment = complaint.AssignedToId.HasValue;

        complaint.AssignedToId = assignToId;
        complaint.Status = ComplaintStatus.Assigned;
        complaint.StartedAt = null;
        complaint.LastActivityAt = now;
        complaint.DateResolved = null;
        complaint.ResolutionConfirmed = null;
        complaint.ResolutionConfirmedAt = null;

        // The SLA clock belongs to the request, not the technician:
        // reassigning keeps the original deadline, so it can't be used to
        // clear an overdue flag.
        if (!isReassignment)
        {
            complaint.AssignedAt = now;
            complaint.DueAt = _slaService.CalculateDueAt(
                complaint.Category,
                now);
        }

        _context.ComplaintUpdates.Add(new ComplaintUpdate
        {
            ComplaintId = complaintId,
            UpdatedById = staffId,
            Note = isReassignment
                ? $"Reassigned from {previousAssignee?.FullName ?? "previous technician"} to {assignee.FullName}."
                : $"Assigned to {assignee.FullName}.",
            Timestamp = now
        });

        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> UpdateStatusAsync(
        int complaintId,
        ComplaintStatus status,
        string? note,
        int updatedById,
        IReadOnlyCollection<string>? completionPhotoPaths = null)
    {
        completionPhotoPaths ??= Array.Empty<string>();

        var complaint = await _context.Complaints
            .FirstOrDefaultAsync(c => c.Id == complaintId);

        if (complaint == null)
        {
            return false;
        }

        if (complaint.AssignedToId != updatedById)
        {
            return false;
        }

        if (!Enum.IsDefined(status) ||
            status == ComplaintStatus.Submitted)
        {
            return false;
        }

        // Once the student has confirmed the fix the request is closed.
        if (complaint.Status == ComplaintStatus.Resolved &&
            complaint.ResolutionConfirmed == true)
        {
            return false;
        }

        // Proof of repair: a request can only be marked resolved with a
        // fresh photo of the finished work.
        if (status == ComplaintStatus.Resolved &&
            completionPhotoPaths.Count == 0)
        {
            return false;
        }

        var now = DateTime.Now;

        foreach (var path in completionPhotoPaths)
        {
            _context.ComplaintPhotos.Add(new ComplaintPhoto
            {
                ComplaintId = complaintId,
                PhotoPath = path,
                Kind = PhotoKind.Completion,
                UploadedAt = now
            });
        }

        if (status == ComplaintStatus.InProgress &&
            complaint.StartedAt == null)
        {
            complaint.StartedAt = now;
        }

        complaint.Status = status;
        complaint.LastActivityAt = now;

        if (status == ComplaintStatus.Resolved)
        {
            complaint.DateResolved = now;
            complaint.ResolutionConfirmed = null;
            complaint.ResolutionConfirmedAt = null;
        }
        else
        {
            complaint.DateResolved = null;
            complaint.ResolutionConfirmed = null;
            complaint.ResolutionConfirmedAt = null;
        }

        _context.ComplaintUpdates.Add(new ComplaintUpdate
        {
            ComplaintId = complaintId,
            UpdatedById = updatedById,
            Note = (string.IsNullOrWhiteSpace(note)
                    ? $"Status changed to {status}."
                    : note.Trim())
                + (completionPhotoPaths.Count switch
                {
                    0 => string.Empty,
                    1 => " (1 photo of the repair attached)",
                    var n => $" ({n} photos of the repair attached)"
                }),
            Timestamp = now
        });

        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> ConfirmResolutionAsync(
        int complaintId,
        int studentId,
        bool confirmed,
        string? note)
    {
        var complaint = await _context.Complaints
            .FirstOrDefaultAsync(c =>
                c.Id == complaintId &&
                c.StudentId == studentId);

        if (complaint == null)
        {
            return false;
        }

        if (complaint.Status != ComplaintStatus.Resolved)
        {
            return false;
        }

        if (complaint.ResolutionConfirmed == true)
        {
            return false;
        }

        var now = DateTime.Now;

        complaint.ResolutionConfirmed = confirmed;
        complaint.ResolutionConfirmedAt = now;
        complaint.LastActivityAt = now;

        if (confirmed)
        {
            complaint.Status = ComplaintStatus.Resolved;
            complaint.DateResolved ??= now;
        }
        else
        {
            complaint.Status = ComplaintStatus.InProgress;
            complaint.DateResolved = null;
            complaint.ResolutionConfirmed = false;
        }

        var trimmedNote = note?.Trim();

        var summary = confirmed
            ? "Student confirmed the issue is fixed."
            : "Student reported the issue is not fixed.";

        _context.ComplaintUpdates.Add(new ComplaintUpdate
        {
            ComplaintId = complaintId,
            StudentAuthorId = studentId,
            Note = string.IsNullOrEmpty(trimmedNote)
                ? summary
                : $"{summary} {trimmedNote}",
            Timestamp = now
        });

        await _context.SaveChangesAsync();

        return true;
    }
}