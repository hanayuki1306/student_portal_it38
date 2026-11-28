using System.Globalization;
using System.Text;

namespace StudentPortal.Web.Infrastructure;

/// <summary>
/// Chuẩn hóa chuỗi tiếng Việt để tìm kiếm: chữ thường, bỏ dấu, đ → d, gộp khoảng trắng.
/// SQLite chỉ so sánh không phân biệt hoa/thường với ký tự ASCII, nên ta lưu sẵn
/// một cột đã chuẩn hóa (Student.SearchName) và so khớp trên cột đó.
/// </summary>
public static class TextNormalizer
{
    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var decomposed = input.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            var ch = c == 'đ' ? 'd' : c;
            if (char.IsWhiteSpace(ch))
            {
                if (lastWasSpace) continue;
                sb.Append(' ');
                lastWasSpace = true;
            }
            else
            {
                sb.Append(ch);
                lastWasSpace = false;
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
