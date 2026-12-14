using System.ComponentModel.DataAnnotations;

namespace KnustHallMaintenance.Models.ViewModels;

/// <summary>
/// New-password fields shared by every password form. The rules mirror the
/// Identity policy in Program.cs so students (who are not Identity users)
/// get the same minimum standard as staff.
/// </summary>
public abstract class NewPasswordFields
{
    [Required]
    [DataType(DataType.Password)]
    [StringLength(
        100,
        MinimumLength = 6,
        ErrorMessage = "The password must be at least 6 characters long.")]
    [RegularExpression(
        @".*\d.*",
        ErrorMessage = "The password must contain at least one digit.")]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare(
        nameof(NewPassword),
        ErrorMessage = "The passwords do not match.")]
    [Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ChangePasswordViewModel : NewPasswordFields
{
    [Required]
    [DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;
}

public class AdminResetPasswordViewModel : NewPasswordFields
{
    public int Id { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
}

public class AdminResetStudentPasswordViewModel : NewPasswordFields
{
    [Required]
    [RegularExpression(
        @"^\d{8}$",
        ErrorMessage = "Enter the student's 8-digit ID.")]
    [Display(Name = "Student ID")]
    public string StudentId { get; set; } = string.Empty;
}
