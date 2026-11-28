# Student Portal – Hệ thống quản lý sinh viên

Bài tập lớn môn **Lập trình Web nâng cao** – Đề tài 1: *Xây dựng ứng dụng quản lý sinh viên (Student Portal)*.

Quản lý thông tin sinh viên theo **Khoa – Khóa – Lớp hành chính**, đăng ký/đăng nhập và phân quyền theo vai trò, lọc tìm kiếm bằng AJAX, thống kê báo cáo có biểu đồ, áp dụng cache và các kỹ thuật bảo mật web.

| Thành phần | Công nghệ |
|---|---|
| Nền tảng | .NET 10 (LTS), ASP.NET Core MVC |
| CSDL | SQLite + Entity Framework Core 10 (Code First, Migrations) |
| Xác thực | ASP.NET Core Identity (cookie), 3 vai trò |
| Giao diện | Razor View, Bootstrap 5, Bootstrap Icons, Chart.js |
| AJAX | Fetch API + Partial View, JSON |
| Cache | IMemoryCache, IDistributedCache (in-memory hoặc Redis), Response Caching |
| Kiểm thử | xUnit + WebApplicationFactory |

Chạy được trên **macOS (Apple Silicon M1/M2/M3)**, **Windows** và Linux mà không cần cài SQL Server.

---

## 1. Cài đặt môi trường

| | macOS (M2) | Windows |
|---|---|---|
| .NET SDK | [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) bản **Arm64** | [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) bản **x64** |
| IDE | VS Code + extension **C# Dev Kit** | VS Code + **C# Dev Kit**, hoặc Visual Studio 2026 |
| Git | có sẵn (Xcode CLT) | [Git for Windows](https://git-scm.com/download/win) |

Kiểm tra: `dotnet --list-sdks` phải có dòng `10.0.xxx`. File `global.json` yêu cầu SDK 10.0.100 trở lên.

> Không cần cài SQL Server hay Docker. File CSDL SQLite được tạo tự động.

## 2. Chạy ứng dụng

Các lệnh giống nhau trên macOS (Terminal) và Windows (PowerShell):

```bash
cd lap_trinh_web_nang_cao_IT38        # thư mục chứa StudentPortal.sln
dotnet tool restore                    # cài dotnet-ef (khai báo trong dotnet-tools.json)
dotnet run --project src/StudentPortal.Web
```

Mở trình duyệt: **http://localhost:5070**

Lần chạy đầu tiên, ứng dụng tự:
1. tạo file `src/StudentPortal.Web/App_Data/studentportal.db`,
2. chạy migrations,
3. tạo 3 vai trò, 3 tài khoản demo và dữ liệu mẫu (4 khoa, 4 khóa, 32 lớp, ~336 sinh viên).

**Trong VS Code:** mở thư mục, nhấn `F5` (cấu hình "Student Portal (http)" trong `.vscode/launch.json`).
Chạy tự động tải lại khi sửa code: `dotnet watch --project src/StudentPortal.Web`.

### Tài khoản demo

| Vai trò | Email | Mật khẩu |
|---|---|---|
| Quản trị viên | admin@studentportal.local | Admin@123 |
| Giáo vụ | giaovu@studentportal.local | GiaoVu@123 |
| Sinh viên | sinhvien@studentportal.local | SinhVien@123 |

Thử đăng ký sinh viên: lấy một **mã SV + ngày sinh** bất kỳ trong danh sách (đăng nhập Giáo vụ để xem), vào *Đăng ký* và nhập đúng 2 thông tin này.

### Tạo lại CSDL từ đầu

Dừng ứng dụng, xóa file `src/StudentPortal.Web/App_Data/studentportal.db` rồi chạy lại.

### Chạy kiểm thử

```bash
dotnet test
```

## 3. Làm việc với EF Core Migrations

Đề cương dạy lệnh `Add-Migration` / `Update-Database` (Package Manager Console – chỉ có trong Visual Studio trên Windows). Dự án dùng **dotnet-ef CLI**, chạy được trên cả hai hệ điều hành:

| Package Manager Console (VS Windows) | dotnet CLI (Mac + Windows) |
|---|---|
| `Add-Migration TenMigration` | `dotnet ef migrations add TenMigration -p src/StudentPortal.Web -o Data/Migrations` |
| `Update-Database` | `dotnet ef database update -p src/StudentPortal.Web` |
| `Remove-Migration` | `dotnet ef migrations remove -p src/StudentPortal.Web` |

Ứng dụng cũng tự `Migrate()` khi khởi động nên thường không cần chạy `database update` bằng tay.

## 4. Cấu hình (`appsettings.json`)

| Khóa | Mặc định | Ý nghĩa |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `Data Source=App_Data/studentportal.db` | Đường dẫn tương đối, được ghép với thư mục project bằng `Path.Combine` |
| `Cache:RedisConnection` | rỗng | Đặt `localhost:6379` để dùng Redis làm Distributed Cache |
| `Seed:Enabled` | `true` | Tạo dữ liệu mẫu + tài khoản demo khi CSDL trống |
| `UseHttpsRedirection` | `false` | Bật khi chạy HTTPS thật |

**Bật Redis (tuỳ chọn, cần Docker Desktop – chạy được trên M2):**

```bash
docker run -d --name sp-redis -p 6379:6379 redis:7-alpine
dotnet run --project src/StudentPortal.Web --Cache:RedisConnection=localhost:6379
```

Nếu Redis không chạy, trang thống kê vẫn hoạt động (đọc thẳng CSDL và ghi log cảnh báo).

**Chạy HTTPS khi phát triển:** `dotnet dev-certs https --trust` (một lần trên mỗi máy), sau đó
`dotnet run --project src/StudentPortal.Web --launch-profile https` → https://localhost:7274

## 5. Cấu trúc thư mục

```
StudentPortal.sln
global.json                 # chốt .NET SDK 10
dotnet-tools.json           # dotnet-ef
src/StudentPortal.Web/
├── Controllers/            # Home, Account, Students, Classes, Faculties, Cohorts, Reports, Profile, Users
├── Models/
│   ├── Entities.cs         # ApplicationUser, Faculty, Cohort, AdministrativeClass, Student
│   └── ViewModels/         # Model cho form, bộ lọc, phân trang
├── Data/
│   ├── ApplicationDbContext.cs
│   ├── DbSeeder.cs         # tạo vai trò, tài khoản demo, dữ liệu mẫu
│   └── Migrations/
├── Services/               # CatalogService (MemoryCache), ReportService (DistributedCache), CacheInvalidator
├── Infrastructure/         # Roles, TextNormalizer, SecurityHeaders, SqlitePath, ...
├── Views/                  # Razor views + partial (_StudentTable, _Pager, ...)
├── wwwroot/                # css/site.css, js/*.js, lib/ (bootstrap, jquery, chart.js, icons)
└── App_Data/               # file SQLite (không commit)
tests/StudentPortal.Tests/  # unit test + integration test
```

## 6. Phân quyền

| Chức năng | Admin | Giáo vụ | Sinh viên | Khách |
|---|:-:|:-:|:-:|:-:|
| Xem trang chủ, số liệu tổng quan | ✔ | ✔ | ✔ | ✔ |
| Đăng ký tài khoản (bằng mã SV + ngày sinh) | | | | ✔ |
| Xem / thêm / sửa / xóa Khoa, Khóa | ✔ | chỉ xem | | |
| Quản lý Lớp, Sinh viên, xuất CSV | ✔ | ✔ | | |
| Thống kê, báo cáo | ✔ | ✔ | | |
| Quản lý tài khoản (tạo Giáo vụ, khóa, đặt lại mật khẩu) | ✔ | | | |
| Xem hồ sơ của mình, sửa thông tin liên hệ | | | ✔ | |

## 7. Kỹ thuật áp dụng (đối chiếu yêu cầu đề)

| Yêu cầu | Cách làm trong dự án |
|---|---|
| MVC rõ ràng | Controller mỏng, truy vấn/caching tách ra `Services`, ViewModel riêng cho form (chống over-posting) |
| EF Core | Code First, Fluent API (unique index, `DeleteBehavior.Restrict`), Migrations, LINQ GroupBy cho thống kê |
| CRUD + tìm kiếm | Khoa, Khóa, Lớp, Sinh viên; lọc theo Khoa/Khóa/Lớp/tình trạng/giới tính/điểm; tìm **không dấu** (`nguyen van` khớp `Nguyễn Văn`) qua cột `SearchName` |
| Identity + phân quyền | 3 vai trò, `[Authorize(Roles=...)]`, khóa tài khoản khi sai mật khẩu 5 lần |
| Đăng nhập / đăng xuất | Cookie HttpOnly, SameSite=Lax, hết hạn trượt 2 giờ, đăng xuất bằng POST |
| CSRF | `AutoValidateAntiforgeryToken` toàn cục, AJAX gửi token qua header `RequestVerificationToken` |
| XSS | Razor tự mã hóa, JS dùng `textContent`, Content-Security-Policy chỉ cho script/style từ chính site (không có CSS/JS inline) |
| Session / Cookie | Session lưu bộ lọc gần nhất của danh sách sinh viên |
| Cache | `IMemoryCache` cho danh mục (absolute + sliding), `IDistributedCache` cho thống kê (5 phút), `[ResponseCache]` cho API công khai, xóa cache sau mỗi thao tác ghi |
| AJAX | Lọc/phân trang/sắp xếp không tải lại trang, dropdown Lớp phụ thuộc Khoa/Khóa, xóa bằng AJAX, biểu đồ lấy JSON |
| Khác | Giới hạn tần suất đăng nhập/đăng ký (rate limiting), header bảo mật, xuất CSV chống formula injection, trang lỗi tiếng Việt |

## 8. Ghi chú vận hành Mac ↔ Windows

- **Không commit file `.db`**: mỗi máy tự tạo CSDL từ migrations + seed, tránh xung đột khi làm nhóm.
- **Culture cố định** (InvariantCulture): máy cài locale Việt Nam dùng dấu phẩy thập phân, nếu không cố định thì điểm `3.25` sẽ không nhận được. Ngày tháng hiển thị dạng `dd/MM/yyyy`.
- **Xuống dòng**: `.gitattributes` thống nhất LF, Git tự xử lý khi checkout trên Windows.
- **Phân biệt hoa thường tên file**: macOS/Windows không phân biệt, Linux có. Giữ tên View/Controller đúng chữ hoa như hiện tại.
- **Port**: 5070 (http) và 7274 (https), khai báo trong `Properties/launchSettings.json`.
