using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Models.ViewModels;

namespace StudentPortal.Web.Controllers;

/// <summary>Quản lý tài khoản: chỉ Admin. Tạo tài khoản Giáo vụ, khóa/mở khóa, đặt lại mật khẩu.</summary>
[Authorize(Roles = Roles.Admin)]
public class UsersController(UserManager<ApplicationUser> userManager, ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? role)
    {
        var users = await db.Users.AsNoTracking().Include(u => u.Student).OrderBy(u => u.Email).ToListAsync();
        var userRoles = await db.UserRoles.AsNoTracking()
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .ToListAsync();

        var rows = users.Select(u => new UserRowViewModel
        {
            Id = u.Id,
            Email = u.Email ?? "",
            FullName = u.FullName,
            Roles = userRoles.Where(x => x.UserId == u.Id).Select(x => x.Name!).ToList(),
            StudentCode = u.Student?.StudentCode,
            IsLocked = u.LockoutEnd is not null && u.LockoutEnd > DateTimeOffset.UtcNow,
            CreatedAt = u.CreatedAt
        }).Where(r => string.IsNullOrEmpty(role) || r.Roles.Contains(role)).ToList();

        ViewBag.Role = role;
        return View(rows);
    }

    public IActionResult Create() => View(new CreateStaffViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(CreateStaffViewModel model)
    {
        if (model.Role is not (Roles.Admin or Roles.Staff))
            ModelState.AddModelError(nameof(model.Role), "Chỉ tạo được tài khoản Admin hoặc Giáo vụ. Sinh viên tự đăng ký bằng mã SV.");
        if (!ModelState.IsValid) return View(model);

        var user = new ApplicationUser { UserName = model.Email, Email = model.Email, FullName = model.FullName, EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }
        await userManager.AddToRoleAsync(user, model.Role);
        TempData["Success"] = $"Đã tạo tài khoản {Roles.DisplayName(model.Role)}: {model.Email}.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Khóa / mở khóa tài khoản (AJAX).</summary>
    [HttpPost]
    public async Task<IActionResult> ToggleLock(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound(new { success = false, message = "Không tìm thấy tài khoản." });
        if (user.Id == userManager.GetUserId(User))
            return BadRequest(new { success = false, message = "Không thể tự khóa tài khoản của mình." });

        var locked = user.LockoutEnd is not null && user.LockoutEnd > DateTimeOffset.UtcNow;
        await userManager.SetLockoutEnabledAsync(user, true);
        await userManager.SetLockoutEndDateAsync(user, locked ? null : DateTimeOffset.MaxValue);
        // Đăng xuất tài khoản bị khóa khỏi mọi phiên đang mở
        await userManager.UpdateSecurityStampAsync(user);
        return Json(new { success = true, locked = !locked, message = locked ? $"Đã mở khóa {user.Email}." : $"Đã khóa {user.Email}." });
    }

    /// <summary>Đặt lại mật khẩu về mật khẩu tạm và trả về cho Admin (AJAX).</summary>
    [HttpPost]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound(new { success = false, message = "Không tìm thấy tài khoản." });

        var temp = "Sp" + Random.Shared.Next(100000, 999999);
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var result = await userManager.ResetPasswordAsync(user, token, temp);
        if (!result.Succeeded)
            return BadRequest(new { success = false, message = string.Join(" ", result.Errors.Select(e => e.Description)) });
        await userManager.SetLockoutEndDateAsync(user, null);
        return Json(new { success = true, message = $"Mật khẩu tạm của {user.Email}: {temp}" });
    }
}

public class CreateStaffViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [StringLength(100)]
    [Display(Name = "Họ tên")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu từ {2} đến {1} ký tự")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Vai trò")]
    public string Role { get; set; } = Roles.Staff;
}
