using Microsoft.Data.Sqlite;
using StudentPortal.Web.Infrastructure;

namespace StudentPortal.Tests;

public class TextNormalizerTests
{
    [Theory]
    [InlineData("Nguyễn Văn Đức", "nguyen van duc")]
    [InlineData("  TRẦN   thị  Ánh ", "tran thi anh")]
    [InlineData("Đặng Hữu Phước", "dang huu phuoc")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalize_RemovesDiacriticsAndLowercases(string? input, string expected) =>
        Assert.Equal(expected, TextNormalizer.Normalize(input));
}

public class SqlitePathTests
{
    [Fact]
    public void RelativePath_IsCombinedWithContentRoot_UsingOsSeparator()
    {
        var root = Path.Combine(Path.GetTempPath(), "sp-root-" + Guid.NewGuid().ToString("N"));
        var cs = SqlitePath.Resolve("Data Source=App_Data/test.db", root);
        var dataSource = new SqliteConnectionStringBuilder(cs).DataSource;

        Assert.Equal(Path.Combine(root, "App_Data", "test.db"), dataSource);
        Assert.True(Directory.Exists(Path.Combine(root, "App_Data")));
    }

    [Fact]
    public void WindowsStyleRelativePath_AlsoWorks()
    {
        var root = Path.Combine(Path.GetTempPath(), "sp-root-" + Guid.NewGuid().ToString("N"));
        var cs = SqlitePath.Resolve(@"Data Source=App_Data\test.db", root);
        Assert.Equal(Path.Combine(root, "App_Data", "test.db"), new SqliteConnectionStringBuilder(cs).DataSource);
    }

    [Fact]
    public void AbsolutePath_IsKept()
    {
        var abs = Path.Combine(Path.GetTempPath(), "sp-abs-" + Guid.NewGuid().ToString("N"), "x.db");
        var cs = SqlitePath.Resolve($"Data Source={abs}", "/ignored");
        Assert.Equal(abs, new SqliteConnectionStringBuilder(cs).DataSource);
    }
}

public class BirthDateAttributeTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    public static TheoryData<DateOnly?, bool> Cases => new()
    {
        { null, true },                         // để trống: do [Required] xử lý
        { Today.AddYears(-20), true },
        { Today.AddYears(-15), true },          // biên dưới: đúng 15 tuổi
        { Today.AddYears(-80), true },          // biên trên: đúng 80 tuổi
        { Today.AddYears(-15).AddDays(1), false },
        { Today.AddYears(-80).AddDays(-1), false },
        { new DateOnly(100, 6, 13), false },    // năm 0100
        { Today.AddDays(1), false },            // ngày ở tương lai
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void IsValid_ChecksAgeRange(DateOnly? dob, bool expected) =>
        Assert.Equal(expected, new BirthDateAttribute(15, 80).IsValid(dob));
}
