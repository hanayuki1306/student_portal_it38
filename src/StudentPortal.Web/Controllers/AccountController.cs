using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Models.ViewModels;

namespace StudentPortal.Web.Controllers;

public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext db,
    ILogger<AccountController> logger) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản tạm bị khóa do đăng nhập sai nhiều lần. Vui lòng thử lại sau 5 phút.");
            return View(model);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng.");
            return View(model);
        }

        logger.LogInformation("Đăng nhập: {Email}", model.Email);
        // Chỉ chuyển hướng tới URL nội bộ để chống Open Redirect
        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return LocalRedirect(model.ReturnUrl);

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null && await userManager.IsInRoleAsync(user, Roles.Student))
            return RedirectToAction("Index", "Profile");
        return RedirectToAction("Index", "Students");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new RegisterViewModel());
    }

    /// <summary>
    /// Sinh viên tự tạo tài khoản: phải khớp Mã SV + Ngày sinh với hồ sơ do Giáo vụ đã nhập,
    /// và hồ sơ đó chưa gắn tài khoản nào. Tài khoản mới luôn có vai trò Sinh viên.
    /// </summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var code = model.StudentCode.Trim().ToUpperInvariant();
        var student = await db.Students.FirstOrDefaultAsync(s => s.StudentCode == code);
        if (student is null || student.DateOfBirth != model.DateOfBirth)
        {
            // Thông báo chung, không tiết lộ mã SV có tồn tại hay không
            ModelState.AddModelError(string.Empty, "Mã sinh viên hoặc ngày sinh không đúng với hồ sơ của nhà trường.");
            return View(model);
        }
        if (student.UserId is not null)
        {
            ModelState.AddModelError(string.Empty, "Hồ sơ sinh viên này đã có tài khoản. Nếu quên mật khẩu, hãy liên hệ Giáo vụ.");
            return View(model);
        }

        var user = new ApplicationUser { UserName = model.Email, Email = model.Email, FullName = student.FullName };
        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }

        await userManager.AddToRoleAsync(user, Roles.Student);
        student.UserId = user.Id;
        await db.SaveChangesAsync();

        await signInManager.SignInAsync(user, isPersistent: false);
        TempData["Success"] = $"Chào mừng {student.FullName}! Tài khoản đã được tạo.";
        return RedirectToAction("Index", "Profile");
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, Authorize]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost, Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        var result = await userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }
        await signInManager.RefreshSignInAsync(user);
        TempData["Success"] = "Đổi mật khẩu thành công.";
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
