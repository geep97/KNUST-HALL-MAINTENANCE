using KnustHallMaintenance.Models;

namespace KnustHallMaintenance.Services;

public interface IStudentService
{
    Task<Student?> GetByStudentIdAsync(string studentId);

    bool VerifyPassword(Student student, string password);

    /// <summary>
    /// Changes a student's password after checking the current one.
    /// Returns false if the student is missing or the current password is wrong.
    /// </summary>
    Task<bool> ChangePasswordAsync(
        int id,
        string currentPassword,
        string newPassword);

    /// <summary>Admin reset: sets a new password without the old one.</summary>
    Task<bool> SetPasswordAsync(
        string studentId,
        string newPassword);
}