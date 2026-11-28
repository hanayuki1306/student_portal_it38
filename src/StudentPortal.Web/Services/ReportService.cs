using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;

namespace StudentPortal.Web.Services;

public record CountItem(string Label, int Count);

public record FacultySummary(string Code, string Name, int Classes, int Total, int Studying, int Suspended, int Dropped, int Graduated, double? AvgGpa);

public class StatisticsReport
{
    public int TotalStudents { get; set; }
    public int StudyingStudents { get; set; }
    public int TotalFaculties { get; set; }
    public int TotalCohorts { get; set; }
    public int TotalClasses { get; set; }
    public double? AverageGpa { get; set; }
    public List<CountItem> ByFaculty { get; set; } = [];
    public List<CountItem> ByCohort { get; set; } = [];
    public List<CountItem> ByStatus { get; set; } = [];
    public List<CountItem> ByGender { get; set; } = [];
    public List<CountItem> ByGpaBand { get; set; } = [];
    public List<FacultySummary> FacultySummaries { get; set; } = [];
    public DateTime GeneratedAt { get; set; }
}

/// <summary>
/// Thống kê tổng hợp. Truy vấn GROUP BY tốn kém hơn đọc thường nên kết quả được lưu
/// qua IDistributedCache (mặc định in-memory, có thể chuyển sang Redis bằng cấu hình).
/// </summary>
public interface IReportService
{
    Task<StatisticsReport> GetStatisticsAsync(CancellationToken ct = default);
    Task InvalidateAsync();
}

public class ReportService(ApplicationDbContext db, IDistributedCache cache, ILogger<ReportService> logger) : IReportService
{
    private const string CacheKey = "report:statistics:v1";

    public async Task<StatisticsReport> GetStatisticsAsync(CancellationToken ct = default)
    {
        // Cache chỉ là lớp tăng tốc: nếu Redis lỗi/không chạy thì vẫn đọc thẳng CSDL, không làm sập trang.
        try
        {
            var json = await cache.GetStringAsync(CacheKey, ct);
            if (json is not null && JsonSerializer.Deserialize<StatisticsReport>(json) is { } cached)
                return cached;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Không đọc được Distributed Cache, dùng CSDL trực tiếp");
        }

        logger.LogInformation("Cache miss {Key}: tính lại thống kê từ CSDL", CacheKey);
        var report = await BuildAsync(ct);
        try
        {
            await cache.SetStringAsync(CacheKey, JsonSerializer.Serialize(report), new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Không ghi được Distributed Cache");
        }
        return report;
    }

    public async Task InvalidateAsync()
    {
        try { await cache.RemoveAsync(CacheKey); }
        catch (Exception ex) { logger.LogWarning(ex, "Không xóa được Distributed Cache"); }
    }

    private async Task<StatisticsReport> BuildAsync(CancellationToken ct)
    {
        var students = db.Students.AsNoTracking();

        var byFaculty = await students
            .GroupBy(s => s.Class!.Faculty!.Name)
            .Select(g => new CountItem(g.Key, g.Count()))
            .ToListAsync(ct);

        var byCohort = await students
            .GroupBy(s => s.Class!.Cohort!.Code)
            .Select(g => new CountItem(g.Key, g.Count()))
            .ToListAsync(ct);

        var byStatusRaw = await students.GroupBy(s => s.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var byGenderRaw = await students.GroupBy(s => s.Gender)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        var byGpaBand = await students
            .Where(s => s.Gpa != null)
            .GroupBy(s => s.Gpa >= 3.6 ? 1 : s.Gpa >= 3.2 ? 2 : s.Gpa >= 2.5 ? 3 : s.Gpa >= 2.0 ? 4 : 5)
            .Select(g => new { Band = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        string[] bandNames = ["", "Xuất sắc (≥ 3.6)", "Giỏi (3.2 – 3.59)", "Khá (2.5 – 3.19)", "Trung bình (2.0 – 2.49)", "Yếu (< 2.0)"];

        var facultyRows = await db.Faculties.AsNoTracking()
            .OrderBy(f => f.Name)
            .Select(f => new FacultySummary(
                f.Code,
                f.Name,
                f.Classes.Count,
                f.Classes.SelectMany(c => c.Students).Count(),
                f.Classes.SelectMany(c => c.Students).Count(s => s.Status == StudentStatus.Studying),
                f.Classes.SelectMany(c => c.Students).Count(s => s.Status == StudentStatus.Suspended),
                f.Classes.SelectMany(c => c.Students).Count(s => s.Status == StudentStatus.Dropped),
                f.Classes.SelectMany(c => c.Students).Count(s => s.Status == StudentStatus.Graduated),
                f.Classes.SelectMany(c => c.Students).Average(s => s.Gpa)))
            .ToListAsync(ct);

        return new StatisticsReport
        {
            TotalStudents = await students.CountAsync(ct),
            StudyingStudents = await students.CountAsync(s => s.Status == StudentStatus.Studying, ct),
            TotalFaculties = await db.Faculties.CountAsync(ct),
            TotalCohorts = await db.Cohorts.CountAsync(ct),
            TotalClasses = await db.Classes.CountAsync(ct),
            AverageGpa = await students.AverageAsync(s => s.Gpa, ct),
            ByFaculty = byFaculty.OrderByDescending(x => x.Count).ToList(),
            ByCohort = byCohort.OrderBy(x => x.Label).ToList(),
            ByStatus = byStatusRaw.OrderBy(x => x.Key).Select(x => new CountItem(x.Key.GetDisplayName(), x.Count)).ToList(),
            ByGender = byGenderRaw.OrderBy(x => x.Key).Select(x => new CountItem(x.Key.GetDisplayName(), x.Count)).ToList(),
            ByGpaBand = byGpaBand.OrderBy(x => x.Band).Select(x => new CountItem(bandNames[x.Band], x.Count)).ToList(),
            FacultySummaries = facultyRows,
            GeneratedAt = DateTime.UtcNow
        };
    }
}
