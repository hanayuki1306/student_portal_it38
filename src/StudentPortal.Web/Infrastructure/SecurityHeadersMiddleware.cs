namespace StudentPortal.Web.Infrastructure;

/// <summary>
/// Thêm các HTTP header bảo mật:
/// - Content-Security-Policy: chỉ cho chạy script từ chính site (chặn script chèn vào trang - XSS)
/// - X-Frame-Options / frame-ancestors: chống clickjacking
/// - X-Content-Type-Options: chặn trình duyệt đoán sai kiểu file
/// - Cache-Control: no-store cho trang của người đã đăng nhập (không lưu dữ liệu cá nhân ở cache)
/// </summary>
public class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string Csp =
        "default-src 'self'; script-src 'self'; style-src 'self'; " +
        "img-src 'self' data:; font-src 'self'; connect-src 'self' ws: wss:; " +
        "frame-ancestors 'none'; form-action 'self'; base-uri 'self'; object-src 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var h = context.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            h["Content-Security-Policy"] = Csp;
            if (context.User.Identity?.IsAuthenticated == true && !h.ContainsKey("Cache-Control"))
            {
                h["Cache-Control"] = "no-store, no-cache";
            }
            return Task.CompletedTask;
        });
        return next(context);
    }
}

public static class SecurityHeadersExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.UseMiddleware<SecurityHeadersMiddleware>();
}
