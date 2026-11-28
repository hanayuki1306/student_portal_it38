using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Services;

namespace StudentPortal.Web.Controllers;

[AllowAnonymous]
public class HomeController(IReportService reports) : Controller
{
    public IActionResult Index()
    {
        if (User.IsInRole(Roles.Student)) return RedirectToAction("Index", "Profile");
        return View();
    }

    /// <summary>
    /// Số liệu tổng quan công khai (không chứa dữ liệu cá nhân) cho trang chủ, gọi bằng Fetch API.
    /// [ResponseCache] + middleware ResponseCaching: trong 60 giây mọi request nhận cùng một bản
    /// trả lời đã lưu, không chạy lại action. Chỉ áp dụng cho dữ liệu công khai.
    /// </summary>
    [HttpGet]
    [ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> PublicStats(CancellationToken ct)
    {
        var r = await reports.GetStatisticsAsync(ct);
        return Json(new
        {
            r.TotalStudents,
            r.StudyingStudents,
            r.TotalFaculties,
            r.TotalCohorts,
            r.TotalClasses,
            ServedAt = DateTime.Now.ToString("HH:mm:ss")
        });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    [Route("Home/StatusCode")]
    public new IActionResult StatusCode(int code)
    {
        ViewBag.Code = code;
        ViewBag.Message = code switch
        {
            404 => "Không tìm thấy trang hoặc dữ liệu bạn yêu cầu.",
            403 => "Bạn không có quyền truy cập chức năng này.",
            429 => "Bạn thao tác quá nhanh. Vui lòng đợi 1 phút rồi thử lại.",
            400 => "Yêu cầu không hợp lệ (có thể phiên làm việc đã hết hạn, hãy tải lại trang).",
            _ => "Đã xảy ra lỗi."
        };
        Response.StatusCode = code;
        return View();
    }
}
