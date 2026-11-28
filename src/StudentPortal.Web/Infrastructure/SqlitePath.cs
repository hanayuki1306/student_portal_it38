using Microsoft.Data.Sqlite;

namespace StudentPortal.Web.Infrastructure;

public static class SqlitePath
{
    /// <summary>
    /// Nếu "Data Source" là đường dẫn tương đối thì ghép với thư mục gốc của project
    /// (Path.Combine tự dùng "/" trên macOS và "\" trên Windows) và tạo thư mục nếu chưa có.
    /// </summary>
    public static string Resolve(string connectionString, string contentRoot)
    {
        var csb = new SqliteConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(csb.DataSource) && csb.DataSource != ":memory:" && !Path.IsPathRooted(csb.DataSource))
        {
            var relative = csb.DataSource.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            csb.DataSource = Path.Combine([contentRoot, .. relative]);
        }
        var dir = Path.GetDirectoryName(csb.DataSource);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        return csb.ToString();
    }
}
