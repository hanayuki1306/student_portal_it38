using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace StudentPortal.Tests;

/// <summary>Chạy ứng dụng thật trong bộ nhớ với một file SQLite tạm (migrations + seed).</summary>
public class PortalFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"studentportal-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
            if (File.Exists(f)) File.Delete(f);
    }
}

public partial class IntegrationTests(PortalFactory factory) : IClassFixture<PortalFactory>
{
    private HttpClient NewClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    private static async Task<string> GetTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        return TokenRegex().Match(html).Groups[1].Value;
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        var token = await GetTokenAsync(client, "/Account/Login");
        var res = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email, ["Password"] = password, ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
    }

    [Fact]
    public async Task Anonymous_IsRedirectedToLogin()
    {
        var res = await NewClient().GetAsync("/Students");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/Login", res.Headers.Location!.ToString());
    }

    [Fact]
    public async Task PublicStats_HasPublicResponseCacheHeader()
    {
        var res = await NewClient().GetAsync("/Home/PublicStats");
        res.EnsureSuccessStatusCode();
        Assert.Contains("public", res.Headers.CacheControl!.ToString());
        Assert.Contains("totalStudents", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Staff_CanSearchStudents_WithoutDiacritics()
    {
        var client = NewClient();
        await LoginAsync(client, "giaovu@studentportal.local", "GiaoVu@123");
        var html = await client.GetStringAsync("/Students/List?Keyword=nguyen");
        Assert.Contains("Nguyễn", html);
    }

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_IsRejected()
    {
        var client = NewClient();
        await LoginAsync(client, "giaovu@studentportal.local", "GiaoVu@123");
        var res = await client.PostAsync("/Students/Delete/1", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Student_CannotOpenManagementPages()
    {
        var client = NewClient();
        await LoginAsync(client, "sinhvien@studentportal.local", "SinhVien@123");
        var res = await client.GetAsync("/Students");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/AccessDenied", res.Headers.Location!.ToString());

        var profile = await client.GetAsync("/Profile");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
    }

    [Fact]
    public async Task Staff_CannotManageFaculties_ButAdminCan()
    {
        var staff = NewClient();
        await LoginAsync(staff, "giaovu@studentportal.local", "GiaoVu@123");
        Assert.Equal(HttpStatusCode.Redirect, (await staff.GetAsync("/Faculties/Create")).StatusCode);

        var admin = NewClient();
        await LoginAsync(admin, "admin@studentportal.local", "Admin@123");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Faculties/Create")).StatusCode);
    }

    [Fact]
    public async Task Register_RejectsUnrealisticBirthDate_AndRendersMinMax()
    {
        var client = NewClient();
        var html = await client.GetStringAsync("/Account/Register");
        var today = DateOnly.FromDateTime(DateTime.Today);
        Assert.Contains($"min=\"{today.AddYears(-80):yyyy-MM-dd}\"", html);
        Assert.Contains($"max=\"{today.AddYears(-15):yyyy-MM-dd}\"", html);

        var token = TokenRegex().Match(html).Groups[1].Value;
        var res = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["StudentCode"] = "22CNTTA002", ["DateOfBirth"] = "0100-06-13", ["Email"] = "x@test.local",
            ["Password"] = "abc123", ["ConfirmPassword"] = "abc123", ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);   // không redirect: form hiển thị lại kèm lỗi
        Assert.Contains("Ngày sinh không hợp lệ (tuổi từ 15 đến 80)", await res.Content.ReadAsStringAsync());
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
