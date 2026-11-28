using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Services;

namespace StudentPortal.Web.Controllers;

/// <summary>Danh mục Khóa: Giáo vụ xem, chỉ Admin được thêm/sửa/xóa.</summary>
[Authorize(Roles = Roles.Management)]
public class CohortsController(ApplicationDbContext db, ICacheInvalidator cache) : Controller
{
    public async Task<IActionResult> Index()
    {
        var items = await db.Cohorts.AsNoTracking()
            .OrderByDescending(c => c.StartYear)
            .Select(c => new CohortRow(c.Id, c.Code, c.Name, c.StartYear, c.EndYear,
                c.Classes.Count, c.Classes.SelectMany(x => x.Students).Count()))
            .ToListAsync();
        return View(items);
    }

    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create()
    {
        var y = DateTime.Today.Year;
        return View("Form", new Cohort { Code = $"K{y}", Name = $"Khóa {y} - {y + 4}", StartYear = y, EndYear = y + 4 });
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create([Bind("Code,Name,StartYear,EndYear")] Cohort model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid) return View("Form", model);

        db.Cohorts.Add(model);
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        TempData["Success"] = $"Đã thêm {model.Name}.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await db.Cohorts.FindAsync(id);
        return item is null ? NotFound() : View("Form", item);
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Code,Name,StartYear,EndYear")] Cohort model)
    {
        if (id != model.Id) return BadRequest();
        await ValidateAsync(model);
        if (!ModelState.IsValid) return View("Form", model);

        var item = await db.Cohorts.FindAsync(id);
        if (item is null) return NotFound();
        item.Code = model.Code;
        item.Name = model.Name;
        item.StartYear = model.StartYear;
        item.EndYear = model.EndYear;
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        TempData["Success"] = $"Đã cập nhật {item.Name}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.Cohorts.Include(c => c.Classes).FirstOrDefaultAsync(c => c.Id == id);
        if (item is null) return NotFound(new { success = false, message = "Không tìm thấy khóa." });
        if (item.Classes.Count > 0)
            return Conflict(new { success = false, message = $"{item.Name} còn {item.Classes.Count} lớp, không thể xóa." });

        db.Cohorts.Remove(item);
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        return Json(new { success = true, message = $"Đã xóa {item.Name}." });
    }

    private async Task ValidateAsync(Cohort model)
    {
        model.Code = model.Code.Trim().ToUpperInvariant();
        if (model.EndYear <= model.StartYear)
            ModelState.AddModelError(nameof(Cohort.EndYear), "Năm kết thúc phải lớn hơn năm bắt đầu");
        if (await db.Cohorts.AnyAsync(c => c.Code == model.Code && c.Id != model.Id))
            ModelState.AddModelError(nameof(Cohort.Code), "Mã khóa đã tồn tại");
    }
}

public record CohortRow(int Id, string Code, string Name, int StartYear, int EndYear, int ClassCount, int StudentCount);
