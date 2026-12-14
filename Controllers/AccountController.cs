using KnustHallMaintenance.Models;
using KnustHallMaintenance.Models.ViewModels;
using KnustHallMaintenance.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace KnustHallMaintenance.Controllers;

public class AccountController : Controller
{
    private readonly IStudentService _studentService;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountController(
        IStudentService studentService,
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager)
    {
        _studentService = studentService;
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        return View(new LoginViewModel
        {
            ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (LooksLikeStudentId(model.EmailOrStudentId))
        {
            var student =
                await _studentService
                    .GetByStudentIdAsync(
                        model.EmailOrStudentId.Trim()
                    );

            if (
                student == null ||
                !_studentService.VerifyPassword(
                    student,
                    model.Password
                )
            )
            {
                model.ErrorMessage =
                    "Invalid student ID or password.";

                return View(model);
            }

            var studentClaims =
                new List<Claim>
                {
                    new(
                        ClaimTypes.NameIdentifier,
                        student.Id.ToString()
                    ),

                    new(
                        ClaimTypes.Name,
                        student.FullName
                    ),

                    new(
                        ClaimTypes.Email,
                        student.Email
                    ),

                    new(
                        ClaimTypes.Role,
                        "Student"
                    ),

                    new(
                        "StudentId",
                        student.StudentId
                    ),

                    new(
                        "Hall",
                        student.Hall
                    ),

                    new(
                        "RoomNumber",
                        student.RoomNumber
                    ),

                    new(
                        "Programme",
                        student.Programme
                    )
                };

            var studentIdentity =
                new ClaimsIdentity(
                    studentClaims,
                    IdentityConstants.ApplicationScheme
                );

            var studentPrincipal =
                new ClaimsPrincipal(
                    studentIdentity
                );

            await HttpContext.SignInAsync(
                IdentityConstants.ApplicationScheme,
                studentPrincipal
            );

            // e.g. a scanned QR code: go straight back to the report form.
            if (Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction(
                "MyComplaints",
                "Complaints"
            );
        }

        var user =
            await _userManager
                .FindByEmailAsync(
                    model.EmailOrStudentId.Trim()
                );

        if (user == null)
        {
            model.ErrorMessage =
                "Invalid email or password.";

            return View(model);
        }

        // Check the password first (counting failures towards lockout) so the
        // "deactivated" message is never shown to someone without the password.
        var result =
            await _signInManager
                .CheckPasswordSignInAsync(
                    user,
                    model.Password,
                    lockoutOnFailure: true
                );

        if (result.Succeeded)
        {
            if (!user.IsActive)
            {
                model.ErrorMessage =
                    "This account has been deactivated. Please contact the administrator.";

                return View(model);
            }

            await _signInManager.SignInAsync(
                user,
                isPersistent: false
            );

            var roles =
                await _userManager
                    .GetRolesAsync(user);

            var role =
                roles.FirstOrDefault();

            return RedirectAfterLogin(role);
        }

        if (result.IsLockedOut)
        {
            model.ErrorMessage =
                "This account is temporarily locked.";

            return View(model);
        }

        model.ErrorMessage =
            "Invalid email or password.";

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();

        return RedirectToAction(
            "Login",
            "Account"
        );
    }

    [HttpGet]
    [Authorize]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var id))
        {
            return Challenge();
        }

        // Students and staff share id numbers but live in different tables,
        // so branch on the role before looking anyone up.
        if (User.IsInRole("Student"))
        {
            var changed =
                await _studentService.ChangePasswordAsync(
                    id,
                    model.CurrentPassword,
                    model.NewPassword);

            if (!changed)
            {
                ModelState.AddModelError(
                    nameof(model.CurrentPassword),
                    "Your current password is incorrect.");

                return View(model);
            }
        }
        else
        {
            var user =
                await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            var result =
                await _userManager.ChangePasswordAsync(
                    user,
                    model.CurrentPassword,
                    model.NewPassword);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(
                        error.Code == "PasswordMismatch"
                            ? nameof(model.CurrentPassword)
                            : string.Empty,
                        error.Code == "PasswordMismatch"
                            ? "Your current password is incorrect."
                            : error.Description);
                }

                return View(model);
            }

            // Changing the password rotates the security stamp; re-issue this
            // session's cookie so only *other* sessions are signed out.
            await _signInManager.RefreshSignInAsync(user);
        }

        TempData["Success"] =
            "Your password has been changed.";

        return RedirectToAction(nameof(ChangePassword));
    }

    private IActionResult RedirectAfterLogin(
        string? role)
    {
        if (
            role ==
            UserRole.HallStaff.ToString()
        )
        {
            return RedirectToAction(
                "Index",
                "Staff"
            );
        }

        if (
            role ==
            UserRole.Maintenance.ToString()
        )
        {
            return RedirectToAction(
                "Index",
                "Staff"
            );
        }

        if (
            role ==
            UserRole.Admin.ToString()
        )
        {
            return RedirectToAction(
                "Index",
                "Admin"
            );
        }

        return RedirectToAction(
            "Login",
            "Account"
        );
    }

    private static bool LooksLikeStudentId(
        string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return value.Length == 8 &&
               value.All(char.IsDigit);
    }
}