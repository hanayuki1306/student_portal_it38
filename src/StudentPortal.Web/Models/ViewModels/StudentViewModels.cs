using System.ComponentModel.DataAnnotations;
using StudentPortal.Web.Infrastructure;

namespace StudentPortal.Web.Models.ViewModels;

/// <summary>Tham số lọc/tìm kiếm/phân trang danh sách sinh viên (bind từ query string).</summary>
public class StudentFilter
{
    [Display(Name = "Từ khóa")]
    [StringLength(100)]
    public string? Keyword { get; set; }
    public int? FacultyId { get; set; }
    public int? CohortId { get; set; }
    public int? ClassId { get; set; }
    public StudentStatus? Status { get; set; }
    public Gender? Gender { get; set; }
    public double? MinGpa { get; set; }
    public string Sort { get; set; } = "code";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 15;

    public static readonly int[] PageSizes = [10, 15, 25, 50];

    public void Sanitize()
    {
        if (Page < 1) Page = 1;
        if (!PageSizes.Contains(PageSize)) PageSize = 15;
        if (MinGpa is < 0 or > 4) MinGpa = null;
    }
}

public class StudentListItem
{
    public int Id { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public Gender Gender { get; set; }
    public string ClassCode { get; set; } = string.Empty;
    public string FacultyName { get; set; } = string.Empty;
    public string CohortCode { get; set; } = string.Empty;
    public double? Gpa { get; set; }
    public StudentStatus Status { get; set; }
    public bool HasAccount { get; set; }
}

public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}

public class StudentListViewModel
{
    public StudentFilter Filter { get; init; } = new();
    public PagedResult<StudentListItem> Result { get; init; } = new();
    public bool CanManage { get; init; }
}

/// <summary>Form thêm/sửa sinh viên. Không có UserId để tránh over-posting.</summary>
public class StudentFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên")]
    [StringLength(20, ErrorMessage = "Mã SV tối đa {1} ký tự")]
    [RegularExpression(@"^[A-Za-z0-9]+$", ErrorMessage = "Mã sinh viên chỉ gồm chữ không dấu và số")]
    [Display(Name = "Mã sinh viên")]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [StringLength(100, ErrorMessage = "Họ tên tối đa {1} ký tự")]
    [Display(Name = "Họ và tên")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập ngày sinh")]
    [BirthDate(15, 80)]
    [DataType(DataType.Date)]
    [Display(Name = "Ngày sinh")]
    public DateOnly? DateOfBirth { get; set; }

    [Display(Name = "Giới tính")]
    public Gender Gender { get; set; }

    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [StringLength(100)]
    [Display(Name = "Email")]
    public string? Email { get; set; }

    [RegularExpression(@"^0\d{9,10}$", ErrorMessage = "Số điện thoại gồm 10–11 số, bắt đầu bằng 0")]
    [Display(Name = "Số điện thoại")]
    public string? Phone { get; set; }

    [StringLength(200)]
    [Display(Name = "Địa chỉ")]
    public string? Address { get; set; }

    [Range(0, 4, ErrorMessage = "Điểm TB (hệ 4) từ {1} đến {2}")]
    [Display(Name = "Điểm TB (hệ 4)")]
    public double? Gpa { get; set; }

    [Display(Name = "Tình trạng")]
    public StudentStatus Status { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn lớp")]
    [Display(Name = "Lớp hành chính")]
    public int ClassId { get; set; }

    // Chỉ dùng để lọc dropdown lớp ở giao diện
    [Display(Name = "Khoa")]
    public int? FacultyId { get; set; }
    [Display(Name = "Khóa")]
    public int? CohortId { get; set; }
}

/// <summary>Sinh viên chỉ được tự sửa thông tin liên hệ.</summary>
public class ProfileEditViewModel
{
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [StringLength(100)]
    [Display(Name = "Email liên hệ")]
    public string? Email { get; set; }

    [RegularExpression(@"^0\d{9,10}$", ErrorMessage = "Số điện thoại gồm 10–11 số, bắt đầu bằng 0")]
    [Display(Name = "Số điện thoại")]
    public string? Phone { get; set; }

    [StringLength(200)]
    [Display(Name = "Địa chỉ")]
    public string? Address { get; set; }
}

public class UserRowViewModel
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public IList<string> Roles { get; set; } = [];
    public string? StudentCode { get; set; }
    public bool IsLocked { get; set; }
    public DateTime CreatedAt { get; set; }
}
