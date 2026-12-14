using KnustHallMaintenance.Data;
using KnustHallMaintenance.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KnustHallMaintenance.Services;

public class StudentService : IStudentService
{
    private readonly ApplicationDbContext _context;
    private readonly IPasswordHasher<Student> _passwordHasher;

    public StudentService(
        ApplicationDbContext context,
        IPasswordHasher<Student> passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    public async Task<Student?> GetByStudentIdAsync(
        string studentId)
    {
        return await _context.Students
            .FirstOrDefaultAsync(
                s => s.StudentId == studentId
            );
    }

    public bool VerifyPassword(
        Student student,
        string password)
    {
        var result =
            _passwordHasher.VerifyHashedPassword(
                student,
                student.PasswordHash,
                password
            );

        return result == PasswordVerificationResult.Success ||
               result == PasswordVerificationResult.SuccessRehashNeeded;
    }

    public async Task<bool> ChangePasswordAsync(
        int id,
        string currentPassword,
        string newPassword)
    {
        var student =
            await _context.Students.FindAsync(id);

        if (student == null ||
            !VerifyPassword(student, currentPassword))
        {
            return false;
        }

        student.PasswordHash =
            _passwordHasher.HashPassword(student, newPassword);

        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> SetPasswordAsync(
        string studentId,
        string newPassword)
    {
        var student =
            await GetByStudentIdAsync(studentId.Trim());

        if (student == null)
        {
            return false;
        }

        student.PasswordHash =
            _passwordHasher.HashPassword(student, newPassword);

        await _context.SaveChangesAsync();

        return true;
    }
}