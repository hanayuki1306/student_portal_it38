using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;

namespace StudentPortal.Web.Data;

/// <summary>
/// Tạo CSDL (chạy migrations), vai trò, tài khoản demo và dữ liệu mẫu.
/// Dữ liệu sinh ngẫu nhiên với seed cố định nên mọi máy (Mac/Windows) đều giống nhau.
/// </summary>
public static class DbSeeder
{
    public const string DemoAdminEmail = "admin@studentportal.local";
    public const string DemoStaffEmail = "giaovu@studentportal.local";
    public const string DemoStudentEmail = "sinhvien@studentportal.local";

    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        if (!config.GetValue("Seed:Enabled", true)) return;

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        if (!await db.Faculties.AnyAsync())
        {
            await SeedCatalogAndStudentsAsync(db);
            logger.LogInformation("Đã tạo dữ liệu mẫu: {Count} sinh viên", await db.Students.CountAsync());
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await EnsureUserAsync(userManager, DemoAdminEmail, "Quản trị viên", config["Seed:AdminPassword"] ?? "Admin@123", Roles.Admin);
        await EnsureUserAsync(userManager, DemoStaffEmail, "Cán bộ Giáo vụ", config["Seed:StaffPassword"] ?? "GiaoVu@123", Roles.Staff);
        var studentUser = await EnsureUserAsync(userManager, DemoStudentEmail, "Sinh viên Demo", config["Seed:StudentPassword"] ?? "SinhVien@123", Roles.Student);

        // Gắn tài khoản sinh viên demo với hồ sơ sinh viên đầu tiên.
        if (studentUser is not null && !await db.Students.AnyAsync(s => s.UserId == studentUser.Id))
        {
            var first = await db.Students.OrderBy(s => s.Id).FirstOrDefaultAsync(s => s.UserId == null);
            if (first is not null)
            {
                first.UserId = studentUser.Id;
                studentUser.FullName = first.FullName;
                await userManager.UpdateAsync(studentUser);
                await db.SaveChangesAsync();
            }
        }
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(UserManager<ApplicationUser> userManager,
        string email, string fullName, string password, string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = fullName };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded) return null;
        }
        if (!await userManager.IsInRoleAsync(user, role))
            await userManager.AddToRoleAsync(user, role);
        return user;
    }

    private static async Task SeedCatalogAndStudentsAsync(ApplicationDbContext db)
    {
        var faculties = new List<Faculty>
        {
            new() { Code = "CNTT", Name = "Công nghệ thông tin", Description = "Đào tạo kỹ sư phần mềm, hệ thống thông tin, mạng máy tính" },
            new() { Code = "KT", Name = "Kinh tế", Description = "Quản trị kinh doanh, kế toán, tài chính ngân hàng" },
            new() { Code = "NN", Name = "Ngoại ngữ", Description = "Ngôn ngữ Anh, ngôn ngữ Trung Quốc" },
            new() { Code = "DTVT", Name = "Điện tử - Viễn thông", Description = "Kỹ thuật điện tử, viễn thông, IoT" },
        };
        var cohorts = Enumerable.Range(2022, 4).Select(y => new Cohort
        {
            Code = $"K{y}",
            Name = $"Khóa {y} - {y + 4}",
            StartYear = y,
            EndYear = y + 4
        }).ToList();
        db.Faculties.AddRange(faculties);
        db.Cohorts.AddRange(cohorts);
        await db.SaveChangesAsync();

        var rng = new Random(20251128);
        var advisors = new[] { "ThS. Nguyễn Văn Hùng", "TS. Trần Thị Mai", "ThS. Lê Quang Minh", "TS. Phạm Thu Hà", "ThS. Đỗ Đức Thắng", "TS. Vũ Thị Lan" };
        var classes = new List<AdministrativeClass>();
        foreach (var f in faculties)
        foreach (var c in cohorts)
        {
            var yy = c.StartYear % 100;
            for (var i = 1; i <= 2; i++)
            {
                classes.Add(new AdministrativeClass
                {
                    Code = $"{f.Code}{yy}{(char)('A' + i - 1)}",
                    Name = $"{f.Name} {yy}{(char)('A' + i - 1)}",
                    Advisor = advisors[rng.Next(advisors.Length)],
                    FacultyId = f.Id,
                    CohortId = c.Id
                });
            }
        }
        db.Classes.AddRange(classes);
        await db.SaveChangesAsync();

        string[] lastNames = ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Phan", "Vũ", "Võ", "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Lý"];
        string[] maleMiddle = ["Văn", "Đức", "Minh", "Quang", "Hữu", "Thành", "Gia", "Công"];
        string[] femaleMiddle = ["Thị", "Ngọc", "Thu", "Thanh", "Phương", "Khánh", "Bảo", "Mai"];
        string[] maleFirst = ["Anh", "Bình", "Cường", "Dũng", "Đạt", "Hải", "Hiếu", "Hoàng", "Huy", "Khang", "Khoa", "Long", "Nam", "Phúc", "Quân", "Sơn", "Thắng", "Tuấn", "Việt", "Vinh"];
        string[] femaleFirst = ["An", "Chi", "Diệp", "Giang", "Hà", "Hạnh", "Hương", "Lan", "Linh", "Ly", "My", "Nga", "Ngân", "Nhung", "Oanh", "Quỳnh", "Thảo", "Trang", "Uyên", "Yến"];
        string[] provinces = ["Hà Nội", "Hải Phòng", "Nam Định", "Thái Bình", "Nghệ An", "Thanh Hóa", "Bắc Ninh", "Hưng Yên", "Đà Nẵng", "TP. Hồ Chí Minh", "Quảng Ninh", "Hải Dương"];

        var students = new List<Student>();
        foreach (var cls in classes)
        {
            var cohort = cohorts.First(c => c.Id == cls.CohortId);
            var faculty = faculties.First(f => f.Id == cls.FacultyId);
            var count = rng.Next(8, 15);
            for (var i = 0; i < count; i++)
            {
                var gender = rng.Next(100) < 52 ? Gender.Female : Gender.Male;
                var name = gender == Gender.Male
                    ? $"{Pick(lastNames)} {Pick(maleMiddle)} {Pick(maleFirst)}"
                    : $"{Pick(lastNames)} {Pick(femaleMiddle)} {Pick(femaleFirst)}";
                var seq = students.Count(s => s.ClassId == cls.Id) + 1;
                // Ví dụ: 23CNTTA007 = khóa 2023, khoa CNTT, lớp A, số thứ tự 7
                var code = $"{cohort.StartYear % 100}{faculty.Code}{cls.Code[^1]}{seq:D3}";
                var status = PickStatus(cohort.StartYear);
                students.Add(new Student
                {
                    StudentCode = code,
                    FullName = name,
                    Gender = gender,
                    DateOfBirth = new DateOnly(cohort.StartYear - 18, rng.Next(1, 13), rng.Next(1, 29)),
                    Email = $"{code.ToLowerInvariant()}@student.studentportal.local",
                    Phone = $"09{rng.Next(10000000, 99999999)}",
                    Address = Pick(provinces),
                    Gpa = Math.Round(1.6 + rng.NextDouble() * 2.4, 2),
                    Status = status,
                    ClassId = cls.Id
                });
            }
        }
        db.Students.AddRange(students);
        await db.SaveChangesAsync();

        string Pick(string[] arr) => arr[rng.Next(arr.Length)];

        StudentStatus PickStatus(int startYear)
        {
            var r = rng.Next(100);
            if (startYear <= 2022 && r < 25) return StudentStatus.Graduated;
            if (r < 6) return StudentStatus.Suspended;
            if (r < 9) return StudentStatus.Dropped;
            return StudentStatus.Studying;
        }
    }
}
