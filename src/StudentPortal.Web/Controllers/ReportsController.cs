using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Services;

namespace StudentPortal.Web.Controllers;

/// <summary>Thống kê, báo cáo. Dữ liệu tính sẵn và lưu trong Distributed Cache 5 phút.</summary>
[Authorize(Roles = Roles.Management)]
public class ReportsController(IReportService reports) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await reports.GetStatisticsAsync(ct));

    /// <summary>JSON cho biểu đồ Chart.js (gọi bằng Fetch API).</summary>
    [HttpGet]
    public async Task<IActionResult> Data(CancellationToken ct) => Json(await reports.GetStatisticsAsync(ct));

    /// <summary>Xóa cache thống kê để tính lại ngay (dùng khi demo so sánh trước/sau cache).</summary>
    [HttpPost]
    public async Task<IActionResult> Refresh()
    {
        await reports.InvalidateAsync();
        return Json(new { success = true, message = "Đã xóa cache thống kê, số liệu sẽ được tính lại." });
    }
}
