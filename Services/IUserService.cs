using KnustHallMaintenance.Models;
using Microsoft.AspNetCore.Identity;

namespace KnustHallMaintenance.Services;

public interface IUserService
{
    Task<ApplicationUser?> GetByEmailAsync(
        string email);

    Task<ApplicationUser?> GetByIdAsync(
        int id);

    Task<List<ApplicationUser>> GetAllAsync();

    /// <summary>Each user's highest role, keyed by user id.</summary>
    Task<Dictionary<int, UserRole>> GetPrimaryRolesAsync();

    Task<List<ApplicationUser>> GetMaintenanceStaffAsync(
        string hall);

    Task<ApplicationUser> CreateAsync(
        string fullName,
        string email,
        string password,
        UserRole role,
        string? hall,
        MaintenanceSpecialization? maintenanceSpecialization);

    Task<bool> UpdateAsync(
        int id,
        string fullName,
        string email,
        UserRole role,
        string? hall,
        MaintenanceSpecialization? maintenanceSpecialization,
        bool isActive);

    Task<bool> SetActiveAsync(
        int id,
        bool isActive);

    /// <summary>
    /// Admin reset: sets a new password, clears any lockout, and signs the
    /// user out of existing sessions.
    /// </summary>
    Task<IdentityResult> ResetPasswordAsync(
        int id,
        string newPassword);

    Task<bool> DeleteAsync(
        int id);

    Task<bool> IsInRoleAsync(
        ApplicationUser user,
        UserRole role);
}