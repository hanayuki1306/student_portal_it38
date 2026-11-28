using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace StudentPortal.Web.Infrastructure;

/// <summary>
/// Kiểm tra ngày sinh hợp lệ: không ở tương lai và tuổi nằm trong [MinAge, MaxAge].
/// - Phía server: kiểm tra khi model binding (ModelState).
/// - Phía client: thêm thuộc tính min/max cho ô input type="date" (trình duyệt giới hạn lịch chọn,
///   jQuery Validate tự kiểm tra) kèm thông báo tiếng Việt qua data-msg-min / data-msg-max.
/// Dùng chung cho form Đăng ký và form Thêm/Sửa sinh viên.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class BirthDateAttribute : ValidationAttribute, IClientModelValidator
{
    public int MinAge { get; }
    public int MaxAge { get; }

    public BirthDateAttribute(int minAge = 15, int maxAge = 80)
    {
        MinAge = minAge;
        MaxAge = maxAge;
        ErrorMessage = "Ngày sinh không hợp lệ (tuổi từ {1} đến {2})";
    }

    /// <summary>Ngày sinh sớm nhất được chấp nhận (tuổi = MaxAge).</summary>
    public DateOnly Earliest(DateOnly today) => today.AddYears(-MaxAge);

    /// <summary>Ngày sinh muộn nhất được chấp nhận (tuổi = MinAge).</summary>
    public DateOnly Latest(DateOnly today) => today.AddYears(-MinAge);

    public override string FormatErrorMessage(string name) =>
        string.Format(CultureInfo.CurrentCulture, ErrorMessageString, name, MinAge, MaxAge);

    public override bool IsValid(object? value)
    {
        // Để trống do [Required] xử lý
        if (value is not DateOnly dob) return true;
        var today = DateOnly.FromDateTime(DateTime.Today);
        return dob >= Earliest(today) && dob <= Latest(today);
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var message = FormatErrorMessage(context.ModelMetadata.GetDisplayName());
        // Giá trị của input date luôn ở dạng yyyy-MM-dd nên so sánh chuỗi đúng thứ tự ngày
        Merge(context.Attributes, "min", Earliest(today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Merge(context.Attributes, "max", Latest(today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Merge(context.Attributes, "data-val", "true");
        Merge(context.Attributes, "data-msg-min", message);
        Merge(context.Attributes, "data-msg-max", message);
    }

    private static void Merge(IDictionary<string, string> attributes, string key, string value) =>
        attributes.TryAdd(key, value);
}
