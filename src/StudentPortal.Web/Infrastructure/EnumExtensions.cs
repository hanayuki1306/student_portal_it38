using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace StudentPortal.Web.Infrastructure;

public static class EnumExtensions
{
    /// <summary>Lấy tên hiển thị tiếng Việt từ [Display(Name=...)].</summary>
    public static string GetDisplayName(this Enum value) =>
        value.GetType().GetMember(value.ToString()).FirstOrDefault()
            ?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();
}
