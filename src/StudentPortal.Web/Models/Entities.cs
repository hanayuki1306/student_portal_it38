using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace StudentPortal.Web.Models;

/// <summary>Tài khoản đăng nhập (mở rộng IdentityUser).</summary>
public class ApplicationUser : IdentityUser
{
    [StringLength(100)]
    [Display(Name = "Họ tên")]
    public string FullName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Hồ sơ sinh viên gắn với tài khoản (chỉ có khi vai trò là Sinh viên).</summary>
    public Student? Student { get; set; }
}

/// <summary>Khoa (vd. Công nghệ thông tin).</summary>
public class Faculty
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã khoa")]
    [StringLength(10, ErrorMessage = "Mã khoa tối đa {1} ký tự")]
    [RegularExpression(@"^[A-Za-z0-9]+$", ErrorMessage = "Mã khoa chỉ gồm chữ không dấu và số")]
    [Display(Name = "Mã khoa")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên khoa")]
    [StringLength(100)]
    [Display(Name = "Tên khoa")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    public ICollection<AdministrativeClass> Classes { get; set; } = new List<AdministrativeClass>();
}

/// <summary>Khóa tuyển sinh (vd. K2023). Không thuộc khoa nào.</summary>
public class Cohort
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã khóa")]
    [StringLength(10)]
    [Display(Name = "Mã khóa")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên khóa")]
    [StringLength(100)]
    [Display(Name = "Tên khóa")]
    public string Name { get; set; } = string.Empty;

    [Range(2000, 2100, ErrorMessage = "Năm bắt đầu từ {1} đến {2}")]
    [Display(Name = "Năm bắt đầu")]
    public int StartYear { get; set; }

    [Range(2000, 2100, ErrorMessage = "Năm kết thúc từ {1} đến {2}")]
    [Display(Name = "Năm kết thúc")]
    public int EndYear { get; set; }

    public ICollection<AdministrativeClass> Classes { get; set; } = new List<AdministrativeClass>();
}

/// <summary>Lớp hành chính: thuộc 1 Khoa và 1 Khóa.</summary>
public class AdministrativeClass
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã lớp")]
    [StringLength(20)]
    [Display(Name = "Mã lớp")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên lớp")]
    [StringLength(100)]
    [Display(Name = "Tên lớp")]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Cố vấn học tập")]
    public string? Advisor { get; set; }

    [Display(Name = "Khoa")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn khoa")]
    public int FacultyId { get; set; }
    public Faculty? Faculty { get; set; }

    [Display(Name = "Khóa")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn khóa")]
    public int CohortId { get; set; }
    public Cohort? Cohort { get; set; }

    public ICollection<Student> Students { get; set; } = new List<Student>();
}

public enum Gender
{
    [Display(Name = "Nam")] Male = 0,
    [Display(Name = "Nữ")] Female = 1,
    [Display(Name = "Khác")] Other = 2
}

public enum StudentStatus
{
    [Display(Name = "Đang học")] Studying = 0,
    [Display(Name = "Bảo lưu")] Suspended = 1,
    [Display(Name = "Thôi học")] Dropped = 2,
    [Display(Name = "Đã tốt nghiệp")] Graduated = 3
}

/// <summary>Sinh viên. Khoa và Khóa suy ra từ Lớp hành chính.</summary>
public class Student
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên")]
    [StringLength(20)]
    [RegularExpression(@"^[A-Za-z0-9]+$", ErrorMessage = "Mã sinh viên chỉ gồm chữ không dấu và số")]
    [Display(Name = "Mã sinh viên")]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [StringLength(100)]
    [Display(Name = "Họ và tên")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>Họ tên chữ thường, bỏ dấu: phục vụ tìm kiếm tiếng Việt trên SQLite.</summary>
    [StringLength(100)]
    public string SearchName { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    [Display(Name = "Ngày sinh")]
    public DateOnly DateOfBirth { get; set; }

    [Display(Name = "Giới tính")]
    public Gender Gender { get; set; }

    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [StringLength(100)]
    [Display(Name = "Email")]
    public string? Email { get; set; }

    [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
    [StringLength(15)]
    [Display(Name = "Số điện thoại")]
    public string? Phone { get; set; }

    [StringLength(200)]
    [Display(Name = "Địa chỉ")]
    public string? Address { get; set; }

    [Range(0, 4, ErrorMessage = "Điểm TB tích lũy (hệ 4) từ {1} đến {2}")]
    [Display(Name = "Điểm TB (hệ 4)")]
    public double? Gpa { get; set; }

    [Display(Name = "Tình trạng")]
    public StudentStatus Status { get; set; } = StudentStatus.Studying;

    [Display(Name = "Lớp")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn lớp")]
    public int ClassId { get; set; }
    public AdministrativeClass? Class { get; set; }

    /// <summary>Tài khoản đăng nhập của sinh viên (nếu đã đăng ký).</summary>
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
