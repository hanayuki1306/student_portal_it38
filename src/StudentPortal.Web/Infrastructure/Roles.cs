namespace StudentPortal.Web.Infrastructure;

/// <summary>Tên các vai trò trong hệ thống.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Staff = "GiaoVu";
    public const string Student = "SinhVien";

    /// <summary>Dùng cho [Authorize(Roles = ...)]: Admin hoặc Giáo vụ.</summary>
    public const string Management = Admin + "," + Staff;

    public static readonly string[] All = [Admin, Staff, Student];

    public static string DisplayName(string role) => role switch
    {
        Admin => "Quản trị viên",
        Staff => "Giáo vụ",
        Student => "Sinh viên",
        _ => role
    };
}
