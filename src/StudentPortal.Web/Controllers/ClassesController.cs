using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Services;

namespace StudentPortal.Web.Controllers;

/// <summary>Lớp hành chính: Admin và Giáo vụ quản lý.</summary>
[Authorize(Roles = Roles.Management)]
public class ClassesController(ApplicationDbContext db, ICatalogService catalog, ICacheInvalidator cache) : Controller
{
    public async Task<IActionResult> Index(int? facultyId, int? cohortId)
    {
        var query = db.Classes.AsNoTracking().AsQueryable();
        if (facultyId is not null) query = query.Where(c => c.FacultyId == facultyId);
        if (cohortId is not null) query = query.Where(c => c.CohortId == cohortId);

        var items = await query
            .OrderBy(c => c.Cohort!.StartYear).ThenBy(c => c.Code)
            .Select(c => new ClassRow(c.Id, c.Code, c.Name, c.Advisor, c.Faculty!.Name, c.Cohort!.Code,
                c.Students.Count, c.Students.Count(s => s.Status == StudentStatus.Studying)))
            .ToListAsync();

        ViewBag.FacultyId = facultyId;
        ViewBag.CohortId = cohortId;
        await LoadSelectListsAsync(facultyId, cohortId);
        return View(items);
    }

    /// <summary>Danh sách sinh viên của một lớp (có thể in).</summary>
    public async Task<IActionResult> Details(int id)
    {
        var item = await db.Classes.AsNoTracking()
            .Include(c => c.Faculty).Include(c => c.Cohort)
            .Include(c => c.Students.OrderBy(s => s.StudentCode))
            .FirstOrDefaultAsync(c => c.Id == id);
        return item is null ? NotFound() : View(item);
    }

    public async Task<IActionResult> Create(int? facultyId, int? cohortId)
    {
        await LoadSelectListsAsync(facultyId, cohortId);
        return View("Form", new AdministrativeClass { FacultyId = facultyId ?? 0, CohortId = cohortId ?? 0 });
    }

    [HttpPost]
    public async Task<IActionResult> Create([Bind("Code,Name,Advisor,FacultyId,CohortId")] AdministrativeClass model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadSelectListsAsync(model.FacultyId, model.CohortId);
            return View("Form", model);
        }
        db.Classes.Add(model);
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        TempData["Success"] = $"Đã thêm lớp {model.Code}.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var item = await db.Classes.FindAsync(id);
        if (item is null) return NotFound();
        await LoadSelectListsAsync(item.FacultyId, item.CohortId);
        return View("Form", item);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Code,Name,Advisor,FacultyId,CohortId")] AdministrativeClass model)
    {
        if (id != model.Id) return BadRequest();
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadSelectListsAsync(model.FacultyId, model.CohortId);
            return View("Form", model);
        }
        var item = await db.Classes.FindAsync(id);
        if (item is null) return NotFound();
        item.Code = model.Code;
        item.Name = model.Name;
        item.Advisor = model.Advisor;
        item.FacultyId = model.FacultyId;
        item.CohortId = model.CohortId;
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        TempData["Success"] = $"Đã cập nhật lớp {item.Code}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.Classes.FirstOrDefaultAsync(c => c.Id == id);
        if (item is null) return NotFound(new { success = false, message = "Không tìm thấy lớp." });
        var count = await db.Students.CountAsync(s => s.ClassId == id);
        if (count > 0)
            return Conflict(new { success = false, message = $"Lớp {item.Code} còn {count} sinh viên, không thể xóa." });

        db.Classes.Remove(item);
        await db.SaveChangesAsync();
        await cache.InvalidateCatalogAsync();
        return Json(new { success = true, message = $"Đã xóa lớp {item.Code}." });
    }

    private async Task ValidateAsync(AdministrativeClass model)
    {
        model.Code = model.Code.Trim().ToUpperInvariant();
        if (await db.Classes.AnyAsync(c => c.Code == model.Code && c.Id != model.Id))
            ModelState.AddModelError(nameof(AdministrativeClass.Code), "Mã lớp đã tồn tại");
        if (model.FacultyId > 0 && !await db.Faculties.AnyAsync(f => f.Id == model.FacultyId))
            ModelState.AddModelError(nameof(AdministrativeClass.FacultyId), "Khoa không tồn tại");
        if (model.CohortId > 0 && !await db.Cohorts.AnyAsync(c => c.Id == model.CohortId))
            ModelState.AddModelError(nameof(AdministrativeClass.CohortId), "Khóa không tồn tại");
    }

    private async Task LoadSelectListsAsync(int? facultyId, int? cohortId)
    {
        ViewBag.Faculties = new SelectList(await catalog.GetFacultiesAsync(), nameof(LookupItem.Id), nameof(LookupItem.Name), facultyId);
        ViewBag.Cohorts = new SelectList(await catalog.GetCohortsAsync(), nameof(LookupItem.Id), nameof(LookupItem.Name), cohortId);
    }
}

public record ClassRow(int Id, string Code, string Name, string? Advisor, string FacultyName, string CohortCode, int StudentCount, int StudyingCount);
