using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using StudentPortal.Web.Data;

namespace StudentPortal.Web.Services;

public record LookupItem(int Id, string Code, string Name);
public record ClassLookupItem(int Id, string Code, string Name, int FacultyId, int CohortId);

/// <summary>
/// Danh mục Khoa / Khóa / Lớp dùng cho dropdown và bộ lọc.
/// Dữ liệu ít thay đổi nhưng được đọc ở hầu hết các trang ⇒ lưu IMemoryCache.
/// </summary>
public interface ICatalogService
{
    Task<IReadOnlyList<LookupItem>> GetFacultiesAsync();
    Task<IReadOnlyList<LookupItem>> GetCohortsAsync();
    Task<IReadOnlyList<ClassLookupItem>> GetClassesAsync();
    void Invalidate();
}

public class CatalogService(ApplicationDbContext db, IMemoryCache cache, ILogger<CatalogService> logger) : ICatalogService
{
    private const string FacultiesKey = "catalog:faculties";
    private const string CohortsKey = "catalog:cohorts";
    private const string ClassesKey = "catalog:classes";

    private static readonly MemoryCacheEntryOptions Options = new MemoryCacheEntryOptions()
        .SetAbsoluteExpiration(TimeSpan.FromMinutes(30))   // tối đa 30 phút
        .SetSlidingExpiration(TimeSpan.FromMinutes(10));   // không ai đọc trong 10 phút thì bỏ

    public async Task<IReadOnlyList<LookupItem>> GetFacultiesAsync() =>
        await GetOrCreateAsync(FacultiesKey, () => db.Faculties.AsNoTracking()
            .OrderBy(f => f.Name).Select(f => new LookupItem(f.Id, f.Code, f.Name)).ToListAsync());

    public async Task<IReadOnlyList<LookupItem>> GetCohortsAsync() =>
        await GetOrCreateAsync(CohortsKey, () => db.Cohorts.AsNoTracking()
            .OrderByDescending(c => c.StartYear).Select(c => new LookupItem(c.Id, c.Code, c.Name)).ToListAsync());

    public async Task<IReadOnlyList<ClassLookupItem>> GetClassesAsync() =>
        await GetOrCreateAsync(ClassesKey, () => db.Classes.AsNoTracking()
            .OrderBy(c => c.Code).Select(c => new ClassLookupItem(c.Id, c.Code, c.Name, c.FacultyId, c.CohortId)).ToListAsync());

    public void Invalidate()
    {
        cache.Remove(FacultiesKey);
        cache.Remove(CohortsKey);
        cache.Remove(ClassesKey);
        logger.LogInformation("Đã xóa cache danh mục");
    }

    private async Task<IReadOnlyList<T>> GetOrCreateAsync<T>(string key, Func<Task<List<T>>> factory)
    {
        if (cache.TryGetValue(key, out IReadOnlyList<T>? cached) && cached is not null)
            return cached;

        logger.LogDebug("Cache miss {Key}: đọc từ CSDL", key);
        var data = await factory();
        cache.Set(key, (IReadOnlyList<T>)data, Options);
        return data;
    }
}
