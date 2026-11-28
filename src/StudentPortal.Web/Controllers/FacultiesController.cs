using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Services;

namespace StudentPortal.Web.Controllers;

/// <summary>Danh mục Khoa: Giáo vụ xem, chỉ Admin được thêm/sửa/xóa.</summary>
[Authorize(Roles = Roles.Management)]
public class FacultiesController(ApplicationDbContext db, ICacheInvalidator cache) : Controller
{
    public async Task<IActionResult> Index()
    {
        var items = await db.Faculties.AsNoTracking()
            .OrderBy(f => f.Name)
            .Select(f => new FacultyRow(f.Id, f.Code, f.Name, f.Description,
                f.Classes.Count, f.Classes.SelectMany(c => c.Students).Count()))
            .ToListAsync();
        return View(items);
    }

    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create() => View("Form", new Faculty());

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create([Bind("Code,Name,Description")] Faculty model)
    {
        model.Code = model.Code.Trim().ToUpperInvariant();
        if (await db.Faculties.AnyAsync(f => f.Code == model.Code))
            ModelState.AddModelError(nameof(Faculty.Code), "Mã khoa đã tồn tại");
        if (!ModelState.IsValid) return View("Form", model);

        db.Faculties.Add(model);
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        TempData["Success"] = $"Đã thêm khoa {model.Name}.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await db.Faculties.FindAsync(id);
        return item is null ? NotFound() : View("Form", item);
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Code,Name,Description")] Faculty model)
    {
        if (id != model.Id) return BadRequest();
        model.Code = model.Code.Trim().ToUpperInvariant();
        if (await db.Faculties.AnyAsync(f => f.Code == model.Code && f.Id != id))
            ModelState.AddModelError(nameof(Faculty.Code), "Mã khoa đã tồn tại");
        if (!ModelState.IsValid) return View("Form", model);

        var item = await db.Faculties.FindAsync(id);
        if (item is null) return NotFound();
        item.Code = model.Code;
        item.Name = model.Name;
        item.Description = model.Description;
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        TempData["Success"] = $"Đã cập nhật khoa {item.Name}.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Xóa bằng AJAX, trả JSON. Không cho xóa khi khoa còn lớp.</summary>
    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.Faculties.Include(f => f.Classes).FirstOrDefaultAsync(f => f.Id == id);
        if (item is null) return NotFound(new { success = false, message = "Không tìm thấy khoa." });
        if (item.Classes.Count > 0)
            return Conflict(new { success = false, message = $"Khoa {item.Name} còn {item.Classes.Count} lớp, không thể xóa." });

        db.Faculties.Remove(item);
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        return Json(new { success = true, message = $"Đã xóa khoa {item.Name}." });
    }
}

public record FacultyRow(int Id, string Code, string Name, string? Description, int ClassCount, int StudentCount);
