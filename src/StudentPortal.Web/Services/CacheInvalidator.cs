namespace StudentPortal.Web.Services;

/// <summary>
/// Gọi sau mỗi thao tác thêm/sửa/xóa để dữ liệu cache không bị cũ.
/// - Đổi Khoa/Khóa/Lớp: xóa cache danh mục + thống kê.
/// - Đổi Sinh viên: chỉ xóa cache thống kê (danh mục không đổi).
/// </summary>
public interface ICacheInvalidator
{
    Task InvalidateCatalogAsync();
    Task InvalidateStudentsAsync();
}

public class CacheInvalidator(ICatalogService catalog, IReportService reports) : ICacheInvalidator
{
    public async Task InvalidateCatalogAsync()
    {
        catalog.Invalidate();
        await reports.InvalidateAsync();
    }

    public Task InvalidateStudentsAsync() => reports.InvalidateAsync();
}
