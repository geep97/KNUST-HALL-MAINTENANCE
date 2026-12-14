using KnustHallMaintenance.Data;
using KnustHallMaintenance.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KnustHallMaintenance.Services;

public class UserService : IUserService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public UserService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<ApplicationUser?> GetByEmailAsync(
        string email)
    {
        return await _userManager.FindByEmailAsync(
            email.Trim());
    }

    public async Task<ApplicationUser?> GetByIdAsync(
        int id)
    {
        return await _userManager.FindByIdAsync(
            id.ToString());
    }

    public async Task<List<ApplicationUser>> GetAllAsync()
    {
        return await _context.Users
            .OrderBy(u => u.Hall)
            .ThenBy(u => u.FullName)
            .ToListAsync();
    }

    public async Task<Dictionary<int, UserRole>> GetPrimaryRolesAsync()
    {
        var rows = await (
                from userRole in _context.UserRoles
                join role in _context.Roles
                    on userRole.RoleId equals role.Id
                select new { userRole.UserId, role.Name })
            .ToListAsync();

        var result = new Dictionary<int, UserRole>();

        foreach (var row in rows)
        {
            if (!Enum.TryParse<UserRole>(row.Name, out var role))
            {
                continue;
            }

            // Admin outranks Maintenance, which outranks HallStaff.
            if (!result.TryGetValue(row.UserId, out var existing) ||
                Rank(role) > Rank(existing))
            {
                result[row.UserId] = role;
            }
        }

        return result;

        static int Rank(UserRole role) => role switch
        {
            UserRole.Admin => 3,
            UserRole.Maintenance => 2,
            _ => 1
        };
    }

    public async Task<List<ApplicationUser>> GetMaintenanceStaffAsync(
        string hall)
    {
        if (string.IsNullOrWhiteSpace(hall))
        {
            return new List<ApplicationUser>();
        }

        // Match the role by name: role ids depend on insert order in the
        // database and must not be assumed to equal the enum values.
        var maintenanceRoleName =
            _userManager.NormalizeName(
                UserRole.Maintenance.ToString());

        return await _context.Users
            .Where(u =>
                u.IsActive &&
                u.Hall == hall &&
                u.MaintenanceSpecialization != null &&
                _context.UserRoles.Any(ur =>
                    ur.UserId == u.Id &&
                    _context.Roles.Any(r =>
                        r.Id == ur.RoleId &&
                        r.NormalizedName == maintenanceRoleName)))
            .OrderBy(u => u.MaintenanceSpecialization)
            .ThenBy(u => u.FullName)
            .ToListAsync();
    }

    public async Task<ApplicationUser> CreateAsync(
        string fullName,
        string email,
        string password,
        UserRole role,
        string? hall,
        MaintenanceSpecialization? maintenanceSpecialization)
    {
        var user = new ApplicationUser
        {
            UserName = email.Trim(),
            Email = email.Trim(),
            FullName = fullName.Trim(),
            Hall = hall,
            IsActive = true,
            MaintenanceSpecialization =
                role == UserRole.Maintenance
                    ? maintenanceSpecialization
                    : null
        };

        var result =
            await _userManager.CreateAsync(
                user,
                password);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                DescribeErrors(result));
        }

        var roleResult =
            await _userManager.AddToRoleAsync(
                user,
                role.ToString());

        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);

            throw new InvalidOperationException(
                DescribeErrors(roleResult));
        }

        return user;
    }

    public async Task<bool> UpdateAsync(
        int id,
        string fullName,
        string email,
        UserRole role,
        string? hall,
        MaintenanceSpecialization? maintenanceSpecialization,
        bool isActive)
    {
        var user =
            await _userManager.FindByIdAsync(
                id.ToString());

        if (user == null)
        {
            return false;
        }

        // UserManager saves after each call below; one transaction makes the
        // edit all-or-nothing so a failure can't leave the user without a role.
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var currentRoles =
            await _userManager.GetRolesAsync(user);

        var wasMaintenance =
            currentRoles.Contains(UserRole.Maintenance.ToString());

        var roleChanged =
            currentRoles.Count != 1 ||
            currentRoles[0] != role.ToString();

        var hallChanged =
            !string.Equals(
                user.Hall,
                hall,
                StringComparison.OrdinalIgnoreCase);

        var emailChanged =
            !string.Equals(
                user.Email,
                email.Trim(),
                StringComparison.OrdinalIgnoreCase);

        var activeChanged =
            user.IsActive != isActive;

        if (wasMaintenance &&
            (roleChanged || hallChanged || !isActive))
        {
            await ReleaseOpenAssignmentsAsync(user.Id);
        }

        user.FullName = fullName.Trim();
        user.Email = email.Trim();
        user.UserName = email.Trim();
        user.Hall = hall;
        user.IsActive = isActive;
        user.MaintenanceSpecialization =
            role == UserRole.Maintenance
                ? maintenanceSpecialization
                : null;

        // Rotating the security stamp signs the user out of existing sessions,
        // so stale Hall/role claims in their cookie stop being honoured.
        var updateResult =
            roleChanged || hallChanged || emailChanged || activeChanged
                ? await _userManager.UpdateSecurityStampAsync(user)
                : await _userManager.UpdateAsync(user);

        if (!updateResult.Succeeded)
        {
            return false;
        }

        if (roleChanged)
        {
            if (currentRoles.Count > 0)
            {
                var removeResult =
                    await _userManager.RemoveFromRolesAsync(
                        user,
                        currentRoles);

                if (!removeResult.Succeeded)
                {
                    return false;
                }
            }

            var addRoleResult =
                await _userManager.AddToRoleAsync(
                    user,
                    role.ToString());

            if (!addRoleResult.Succeeded)
            {
                return false;
            }
        }

        await transaction.CommitAsync();

        return true;
    }

    public async Task<bool> SetActiveAsync(
        int id,
        bool isActive)
    {
        var user =
            await _userManager.FindByIdAsync(
                id.ToString());

        if (user == null)
        {
            return false;
        }

        if (!isActive &&
            await _userManager.IsInRoleAsync(
                user,
                UserRole.Maintenance.ToString()))
        {
            await ReleaseOpenAssignmentsAsync(user.Id);
        }

        user.IsActive =
            isActive;

        // Saves the user (and any released complaints) in one SaveChanges,
        // and signs a deactivated user out of sessions already open.
        var result =
            await _userManager.UpdateSecurityStampAsync(user);

        return result.Succeeded;
    }

    public async Task<IdentityResult> ResetPasswordAsync(
        int id,
        string newPassword)
    {
        var user =
            await _userManager.FindByIdAsync(
                id.ToString());

        if (user == null)
        {
            return IdentityResult.Failed(
                new IdentityError
                {
                    Description = "The account no longer exists."
                });
        }

        // ResetPasswordAsync runs the password validators and rotates the
        // security stamp, which signs the user out everywhere.
        var token =
            await _userManager.GeneratePasswordResetTokenAsync(user);

        var result =
            await _userManager.ResetPasswordAsync(
                user,
                token,
                newPassword);

        if (!result.Succeeded)
        {
            return result;
        }

        // A forgotten password often comes with a locked-out account.
        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);

        return result;
    }

    public async Task<bool> DeleteAsync(
        int id)
    {
        var user =
            await _userManager.FindByIdAsync(
                id.ToString());

        if (user == null)
        {
            return false;
        }

        var roles =
            await _userManager.GetRolesAsync(user);

        if (
            roles.Contains(
                UserRole.Admin.ToString()))
        {
            return false;
        }

        var hasAssignedComplaints =
            await _context.Complaints
                .AnyAsync(
                    c => c.AssignedToId == id);

        if (hasAssignedComplaints)
        {
            return false;
        }

        var hasComplaintUpdates =
            await _context.ComplaintUpdates
                .AnyAsync(
                    u => u.UpdatedById == id);

        if (hasComplaintUpdates)
        {
            return false;
        }

        var result =
            await _userManager.DeleteAsync(user);

        return result.Succeeded;
    }

    public async Task<bool> IsInRoleAsync(
        ApplicationUser user,
        UserRole role)
    {
        return await _userManager.IsInRoleAsync(
            user,
            role.ToString());
    }

    /// <summary>
    /// Sends a technician's unfinished work orders back to the hall queue so
    /// hall staff can reassign them. Changes are tracked, not saved: the
    /// caller's next save persists them.
    /// </summary>
    private async Task ReleaseOpenAssignmentsAsync(
        int maintenanceUserId)
    {
        var now = DateTime.Now;

        var openComplaints =
            await _context.Complaints
                .Where(c =>
                    c.AssignedToId == maintenanceUserId &&
                    c.Status != ComplaintStatus.Resolved)
                .ToListAsync();

        foreach (var complaint in openComplaints)
        {
            complaint.AssignedToId = null;
            complaint.Status = ComplaintStatus.Submitted;
            complaint.AssignedAt = null;
            complaint.StartedAt = null;
            complaint.DueAt = null;
            complaint.LastActivityAt = now;
        }
    }

    private static string DescribeErrors(
        IdentityResult result) =>
        string.Join(
            " ",
            result.Errors.Select(e => e.Description));
}
