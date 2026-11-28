using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Models.ViewModels;
using StudentPortal.Web.Services;

namespace StudentPortal.Web.Controllers;

/// <summary>
/// Quản lý sinh viên: danh sách theo Khoa/Khóa/Lớp, lọc tìm kiếm (AJAX), thêm/sửa/xóa, xuất CSV.
/// </summary>
[Authorize(Roles = Roles.Management)]
public class StudentsController(ApplicationDbContext db, ICatalogService catalog, ICacheInvalidator cache,
    UserManager<ApplicationUser> userManager) : Controller
{
    private const string FilterSessionKey = "students:last-filter";

    /// <summary>Trang danh sách. Nếu không có tham số lọc thì lấy lại bộ lọc gần nhất từ Session.</summary>
    public async Task<IActionResult> Index([FromQuery] StudentFilter filter)
    {
        if (Request.Query.Count == 0 && HttpContext.Session.GetString(FilterSessionKey) is { } saved)
        {
            filter = JsonSerializer.Deserialize<StudentFilter>(saved) ?? new StudentFilter();
            ViewBag.RestoredFromSession = true;
        }
        filter.Sanitize();
        await LoadFilterListsAsync(filter);
        return View(new StudentListViewModel { Filter = filter, Result = await SearchAsync(filter) });
    }

    /// <summary>Trả về Partial View bảng kết quả, được gọi bằng Fetch API khi lọc/phân trang/sắp xếp.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] StudentFilter filter)
    {
        filter.Sanitize();
        HttpContext.Session.SetString(FilterSessionKey, JsonSerializer.Serialize(filter));
        return PartialView("_StudentTable", new StudentListViewModel { Filter = filter, Result = await SearchAsync(filter) });
    }

    /// <summary>JSON danh sách lớp theo khoa/khóa cho dropdown phụ thuộc (cascading).</summary>
    [HttpGet]
    // Location.Client: chỉ trình duyệt của người dùng lưu (Cache-Control: private), proxy không lưu.
    [ResponseCache(Duration = 60, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Classes(int? facultyId, int? cohortId)
    {
        var classes = (await catalog.GetClassesAsync())
            .Where(c => (facultyId == null || c.FacultyId == facultyId) && (cohortId == null || c.CohortId == cohortId))
            .Select(c => new { c.Id, c.Code, c.Name });
        return Json(classes);
    }

    public async Task<IActionResult> Details(int id)
    {
        var s = await db.Students.AsNoTracking()
            .Include(x => x.Class!).ThenInclude(c => c.Faculty)
            .Include(x => x.Class!).ThenInclude(c => c.Cohort)
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == id);
        return s is null ? NotFound() : View(s);
    }

    public async Task<IActionResult> Create(int? classId)
    {
        var model = new StudentFormViewModel { ClassId = classId ?? 0, DateOfBirth = new DateOnly(2005, 1, 1) };
        if (classId is not null && await db.Classes.FindAsync(classId) is { } cls)
        {
            model.FacultyId = cls.FacultyId;
            model.CohortId = cls.CohortId;
        }
        await LoadFormListsAsync(model);
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(StudentFormViewModel model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadFormListsAsync(model);
            return View("Form", model);
        }
        var entity = new Student();
        Map(model, entity);
        db.Students.Add(entity);
        await db.SaveChangesAsync();
        await cache.InvalidateStudentsAsync();
        TempData["Success"] = $"Đã thêm sinh viên {entity.FullName} ({entity.StudentCode}).";
        return RedirectToAction(nameof(Details), new { id = entity.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var s = await db.Students.Include(x => x.Class).FirstOrDefaultAsync(x => x.Id == id);
        if (s is null) return NotFound();
        var model = new StudentFormViewModel
        {
            Id = s.Id, StudentCode = s.StudentCode, FullName = s.FullName, DateOfBirth = s.DateOfBirth,
            Gender = s.Gender, Email = s.Email, Phone = s.Phone, Address = s.Address, Gpa = s.Gpa,
            Status = s.Status, ClassId = s.ClassId, FacultyId = s.Class?.FacultyId, CohortId = s.Class?.CohortId
        };
        await LoadFormListsAsync(model);
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, StudentFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var entity = await db.Students.FindAsync(id);
        if (entity is null) return NotFound();

        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadFormListsAsync(model);
            return View("Form", model);
        }
        Map(model, entity);
        await db.SaveChangesAsync();
        await cache.InvalidateStudentsAsync();
        TempData["Success"] = $"Đã cập nhật sinh viên {entity.FullName}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Xóa bằng AJAX (Fetch + anti-forgery token trong header), trả JSON.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await db.Students.FindAsync(id);
        if (s is null) return NotFound(new { success = false, message = "Không tìm thấy sinh viên." });
        var userId = s.UserId;
        db.Students.Remove(s);
        await db.SaveChangesAsync();

        // Xóa luôn tài khoản đăng nhập của sinh viên (nếu có) để không còn tài khoản "mồ côi"
        var accountNote = "";
        if (userId is not null && await userManager.FindByIdAsync(userId) is { } user)
        {
            await userManager.DeleteAsync(user);
            accountNote = " và tài khoản đăng nhập";
        }
        await cache.InvalidateStudentsAsync();
        return Json(new { success = true, message = $"Đã xóa sinh viên {s.FullName} ({s.StudentCode}){accountNote}." });
    }

    /// <summary>Xuất danh sách theo bộ lọc hiện tại ra CSV (UTF-8 có BOM để Excel đọc đúng tiếng Việt).</summary>
    [HttpGet]
    public async Task<IActionResult> Export([FromQuery] StudentFilter filter)
    {
        filter.Sanitize();
        var rows = await ApplySort(BuildQuery(filter), filter.Sort).Select(ToListItem).ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("STT,Mã SV,Họ tên,Ngày sinh,Giới tính,Lớp,Khoa,Khóa,Điểm TB,Tình trạng");
        var i = 0;
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(',', new[]
            {
                (++i).ToString(), r.StudentCode, r.FullName, r.DateOfBirth.ToString("dd/MM/yyyy"),
                r.Gender.GetDisplayName(), r.ClassCode, r.FacultyName, r.CohortCode,
                r.Gpa?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) ?? "", r.Status.GetDisplayName()
            }.Select(Csv)));
        }
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"danh-sach-sinh-vien-{DateTime.Now:yyyyMMdd-HHmm}.csv");
    }

    // ---------------------------------------------------------------- helpers

    private async Task<PagedResult<StudentListItem>> SearchAsync(StudentFilter filter)
    {
        var query = BuildQuery(filter);
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)filter.PageSize));
        if (filter.Page > totalPages) filter.Page = totalPages;

        var items = await ApplySort(query, filter.Sort)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(ToListItem)
            .ToListAsync();

        return new PagedResult<StudentListItem> { Items = items, Page = filter.Page, PageSize = filter.PageSize, TotalCount = total };
    }

    private IQueryable<Student> BuildQuery(StudentFilter f)
    {
        var q = db.Students.AsNoTracking().AsQueryable();
        if (f.FacultyId is not null) q = q.Where(s => s.Class!.FacultyId == f.FacultyId);
        if (f.CohortId is not null) q = q.Where(s => s.Class!.CohortId == f.CohortId);
        if (f.ClassId is not null) q = q.Where(s => s.ClassId == f.ClassId);
        if (f.Status is not null) q = q.Where(s => s.Status == f.Status);
        if (f.Gender is not null) q = q.Where(s => s.Gender == f.Gender);
        if (f.MinGpa is not null) q = q.Where(s => s.Gpa >= f.MinGpa);
        if (!string.IsNullOrWhiteSpace(f.Keyword))
        {
            // Tìm không dấu, không phân biệt hoa thường: "nguyen van" khớp "Nguyễn Văn ..."
            var key = TextNormalizer.Normalize(f.Keyword);
            var code = f.Keyword.Trim().ToUpperInvariant();
            q = q.Where(s => s.SearchName.Contains(key) || s.StudentCode.Contains(code) || (s.Email != null && s.Email.Contains(key)));
        }
        return q;
    }

    private static IQueryable<Student> ApplySort(IQueryable<Student> q, string sort) => sort switch
    {
        "name" => q.OrderBy(s => s.SearchName),
        "gpa_desc" => q.OrderByDescending(s => s.Gpa).ThenBy(s => s.StudentCode),
        "gpa_asc" => q.OrderBy(s => s.Gpa).ThenBy(s => s.StudentCode),
        "class" => q.OrderBy(s => s.Class!.Code).ThenBy(s => s.StudentCode),
        "newest" => q.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id),
        _ => q.OrderBy(s => s.StudentCode)
    };

    private static readonly System.Linq.Expressions.Expression<Func<Student, StudentListItem>> ToListItem = s => new StudentListItem
    {
        Id = s.Id,
        StudentCode = s.StudentCode,
        FullName = s.FullName,
        DateOfBirth = s.DateOfBirth,
        Gender = s.Gender,
        ClassCode = s.Class!.Code,
        FacultyName = s.Class.Faculty!.Name,
        CohortCode = s.Class.Cohort!.Code,
        Gpa = s.Gpa,
        Status = s.Status,
        HasAccount = s.UserId != null
    };

    private async Task ValidateAsync(StudentFormViewModel model)
    {
        var code = model.StudentCode.Trim().ToUpperInvariant();
        if (await db.Students.AnyAsync(s => s.StudentCode == code && s.Id != model.Id))
            ModelState.AddModelError(nameof(model.StudentCode), "Mã sinh viên đã tồn tại");
        if (model.ClassId > 0 && !await db.Classes.AnyAsync(c => c.Id == model.ClassId))
            ModelState.AddModelError(nameof(model.ClassId), "Lớp không tồn tại");
        // Ngày sinh: kiểm tra bằng [BirthDate] trên StudentFormViewModel
    }

    private static void Map(StudentFormViewModel m, Student e)
    {
        e.StudentCode = m.StudentCode;
        e.FullName = m.FullName;
        e.DateOfBirth = m.DateOfBirth!.Value;
        e.Gender = m.Gender;
        e.Email = string.IsNullOrWhiteSpace(m.Email) ? null : m.Email.Trim();
        e.Phone = string.IsNullOrWhiteSpace(m.Phone) ? null : m.Phone.Trim();
        e.Address = string.IsNullOrWhiteSpace(m.Address) ? null : m.Address.Trim();
        e.Gpa = m.Gpa is null ? null : Math.Round(m.Gpa.Value, 2);
        e.Status = m.Status;
        e.ClassId = m.ClassId;
    }

    private async Task LoadFilterListsAsync(StudentFilter f)
    {
        var classes = (await catalog.GetClassesAsync())
            .Where(c => (f.FacultyId == null || c.FacultyId == f.FacultyId) && (f.CohortId == null || c.CohortId == f.CohortId));
        ViewBag.Faculties = new SelectList(await catalog.GetFacultiesAsync(), "Id", "Name", f.FacultyId);
        ViewBag.Cohorts = new SelectList(await catalog.GetCohortsAsync(), "Id", "Name", f.CohortId);
        ViewBag.Classes = new SelectList(classes, "Id", "Code", f.ClassId);
    }

    private async Task LoadFormListsAsync(StudentFormViewModel m)
    {
        var classes = (await catalog.GetClassesAsync())
            .Where(c => (m.FacultyId == null || c.FacultyId == m.FacultyId) && (m.CohortId == null || c.CohortId == m.CohortId))
            .Select(c => new { c.Id, Text = $"{c.Code} - {c.Name}" });
        ViewBag.Faculties = new SelectList(await catalog.GetFacultiesAsync(), "Id", "Name", m.FacultyId);
        ViewBag.Cohorts = new SelectList(await catalog.GetCohortsAsync(), "Id", "Name", m.CohortId);
        ViewBag.Classes = new SelectList(classes, "Id", "Text", m.ClassId);
    }

    /// <summary>Escape CSV + chặn CSV/Formula injection (ô bắt đầu bằng = + - @).</summary>
    private static string Csv(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
