using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Models.ViewModels;

namespace StudentPortal.Web.Controllers;

/// <summary>Sinh viên xem hồ sơ của chính mình. Chỉ đọc theo UserId đang đăng nhập (không nhận id từ URL).</summary>
[Authorize(Roles = Roles.Student)]
public class ProfileController(ApplicationDbContext db, UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index()
    {
        var student = await LoadCurrentAsync(asNoTracking: true);
        if (student is null) return View("NoProfile");

        ViewBag.ClassSize = await db.Students.CountAsync(s => s.ClassId == student.ClassId);
        return View(student);
    }

    public async Task<IActionResult> Edit()
    {
        var s = await LoadCurrentAsync(asNoTracking: true);
        if (s is null) return View("NoProfile");
        return View(new ProfileEditViewModel { Email = s.Email, Phone = s.Phone, Address = s.Address });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(ProfileEditViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var s = await LoadCurrentAsync(asNoTracking: false);
        if (s is null) return View("NoProfile");

        // Chỉ cập nhật các trường liên hệ; mã SV, lớp, điểm... do Giáo vụ quản lý
        s.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
        s.Phone = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim();
        s.Address = string.IsNullOrWhiteSpace(model.Address) ? null : model.Address.Trim();
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật thông tin liên hệ.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<Student?> LoadCurrentAsync(bool asNoTracking)
    {
        var userId = userManager.GetUserId(User);
        IQueryable<Student> q = db.Students
            .Include(s => s.Class!).ThenInclude(c => c.Faculty)
            .Include(s => s.Class!).ThenInclude(c => c.Cohort);
        if (asNoTracking) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(s => s.UserId == userId);
    }
}
