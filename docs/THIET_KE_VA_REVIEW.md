# Thiết kế & Review – Student Portal

Tài liệu này mô tả kiến trúc, CSDL, và kết quả review thiết kế/vận hành. Có thể dùng trực tiếp cho các mục
"Sơ đồ kiến trúc", "Sơ đồ CSDL", "Mô tả bảo mật và xử lý cache" trong báo cáo.

## 1. Kiến trúc tổng thể

```mermaid
flowchart LR
    Browser["Trình duyệt<br/>Razor HTML + Bootstrap<br/>Fetch API (AJAX)"]
    subgraph ASP.NET Core MVC
        MW["Middleware<br/>Security headers · Localization · Routing<br/>Rate limit · Response cache · Auth · Session"]
        C["Controllers<br/>(Account, Students, Classes,<br/>Faculties, Cohorts, Reports,<br/>Profile, Users, Home)"]
        S["Services<br/>CatalogService (IMemoryCache)<br/>ReportService (IDistributedCache)<br/>CacheInvalidator"]
        V["Views + Partial Views"]
        ID["ASP.NET Core Identity"]
    end
    DB[("SQLite<br/>App_Data/studentportal.db")]
    R[("Redis (tuỳ chọn)")]

    Browser -->|HTTP GET/POST + cookie + CSRF token| MW --> C
    C --> S --> DB
    C --> ID --> DB
    S -.-> R
    C --> V -->|HTML / Partial HTML / JSON| Browser
```

**Luồng 1 request lọc sinh viên (AJAX):**
1. Người dùng đổi dropdown Khoa → `students.js` gọi `GET /Students/List?FacultyId=1&...` bằng Fetch.
2. `[Authorize(Roles="Admin,GiaoVu")]` kiểm tra cookie và vai trò.
3. `StudentsController.List` dựng truy vấn LINQ (lọc, sắp xếp, `Skip/Take`), lưu bộ lọc vào Session.
4. Trả về Partial View `_StudentTable` → JS thay vùng `#studentTable`, cập nhật URL bằng `history.replaceState`.

## 2. CSDL

```mermaid
erDiagram
    Faculties ||--o{ AdministrativeClasses : "có"
    Cohorts   ||--o{ AdministrativeClasses : "có"
    AdministrativeClasses ||--o{ Students : "gồm"
    AspNetUsers |o--o| Students : "tài khoản của"
    AspNetUsers ||--o{ AspNetUserRoles : ""
    AspNetRoles ||--o{ AspNetUserRoles : ""

    Faculties { int Id PK; string Code UK; string Name; string Description }
    Cohorts { int Id PK; string Code UK; string Name; int StartYear; int EndYear }
    AdministrativeClasses { int Id PK; string Code UK; string Name; string Advisor; int FacultyId FK; int CohortId FK }
    Students { int Id PK; string StudentCode UK; string FullName; string SearchName; date DateOfBirth; string Gender; string Email; string Phone; string Address; double Gpa; string Status; int ClassId FK; string UserId FK "UK, null" }
```

Quyết định thiết kế:
- **Khóa không thuộc Khoa**: một khóa (K2023) dùng chung cho mọi khoa. **Lớp** là giao điểm Khoa × Khóa.
- **Sinh viên chỉ gắn với Lớp** (không lưu thêm FacultyId/CohortId) → không có dữ liệu mâu thuẫn; Khoa/Khóa suy ra qua join.
- **Xóa có ràng buộc (Restrict)**: không xóa được Khoa/Khóa còn lớp, Lớp còn sinh viên. Controller kiểm tra trước và trả thông báo rõ ràng (HTTP 409).
- **`SearchName`**: họ tên chữ thường, bỏ dấu, tự cập nhật trong `SaveChanges`. Lý do: `LIKE`/`instr` của SQLite chỉ không phân biệt hoa thường với ASCII.
- **Enum lưu dạng chuỗi** (`Studying`, `Male`...) cho dễ đọc khi mở file .db.
- **Tài khoản ↔ Sinh viên 1–1 tuỳ chọn** (`Students.UserId` unique, nullable). Giáo vụ/Admin không có hồ sơ sinh viên.

## 3. Bảo mật

| Mối đe dọa | Biện pháp | Vị trí |
|---|---|---|
| Truy cập trái phép | `[Authorize(Roles=...)]` theo controller/action; sinh viên chỉ đọc hồ sơ theo `UserId` đang đăng nhập (không nhận id từ URL → chống IDOR) | Controllers, `ProfileController` |
| Tự đăng ký để xem dữ liệu | Chỉ đăng ký được khi khớp **Mã SV + Ngày sinh** có sẵn, hồ sơ chưa có tài khoản; tài khoản mới luôn là vai trò Sinh viên; thông báo lỗi chung chung | `AccountController.Register` |
| Dò mật khẩu / dò ngày sinh | Khóa tài khoản sau 5 lần sai; giới hạn 10 POST đăng nhập/đăng ký mỗi phút mỗi IP (HTTP 429) | `Program.cs` (Identity Lockout, RateLimiter) |
| CSRF | `AutoValidateAntiforgeryToken` toàn cục; form tự chèn token; AJAX gửi header `RequestVerificationToken`; cookie `SameSite=Lax`; đăng xuất bằng POST | `Program.cs`, `site.js`, `_Layout` |
| XSS | Razor tự mã hóa HTML; JS dùng `textContent`; **CSP** `script-src 'self'; style-src 'self'` (không có JS/CSS inline nên chặn được script chèn vào) | `SecurityHeadersMiddleware` |
| Đánh cắp phiên | Cookie `HttpOnly`, hết hạn trượt 2 giờ; khóa tài khoản → security stamp đổi → phiên cũ hết hiệu lực sau ≤ 1 phút | `ConfigureApplicationCookie`, `UsersController.ToggleLock` |
| Over-posting | ViewModel riêng (`StudentFormViewModel` không có `UserId`), `[Bind]` cho danh mục | Models/ViewModels |
| Open redirect | `Url.IsLocalUrl(returnUrl)` khi đăng nhập | `AccountController.Login` |
| Rò rỉ dữ liệu qua cache | Trang của người đã đăng nhập luôn gửi `Cache-Control: no-store`; chỉ API công khai mới được `public` cache | `SecurityHeadersMiddleware`, `HomeController.PublicStats` |
| Clickjacking | `X-Frame-Options: DENY`, `frame-ancestors 'none'` | Middleware |
| CSV/Formula injection | Ô bắt đầu bằng `= + - @` được thêm `'` khi xuất CSV | `StudentsController.Csv` |

## 4. Cache

| Loại | Dữ liệu | Thời gian sống | Xóa khi |
|---|---|---|---|
| `IMemoryCache` | Danh mục Khoa, Khóa, Lớp (dropdown, bộ lọc) | tuyệt đối 30 phút, trượt 10 phút | thêm/sửa/xóa Khoa, Khóa, Lớp |
| `IDistributedCache` (in-memory hoặc Redis) | Kết quả thống kê (nhiều truy vấn GROUP BY), dạng JSON | 5 phút | thêm/sửa/xóa bất kỳ dữ liệu nào, hoặc nút "Tính lại" |
| Response Caching (`[ResponseCache]` + middleware) | `GET /Home/PublicStats` (số liệu công khai trang chủ) | 60 giây, `public` | hết hạn |
| Cache trình duyệt | `GET /Students/Classes` (JSON lớp cho dropdown) | 60 giây, `private` | hết hạn |

Demo so sánh trước/sau cache: mở trang Thống kê, xem log `Cache miss report:statistics:v1` chỉ xuất hiện lần đầu;
bấm "Tính lại" để xóa cache, thời điểm "Số liệu tính lúc" đổi. Ở trang chủ, dòng "Số liệu tạo lúc" giữ nguyên trong 60 giây.

Cache chỉ là lớp tăng tốc: nếu Redis lỗi, `ReportService` ghi log cảnh báo và đọc thẳng CSDL.

## 5. Kết quả review thiết kế & vận hành

Các vấn đề đã phát hiện khi review và **đã xử lý** trong code:

| # | Vấn đề | Ảnh hưởng | Cách xử lý |
|---|---|---|---|
| 1 | SQL Server không chạy native trên Mac ARM, Azure SQL Edge đã ngừng (9/2025) | Không chạy được trên Mac M2 | Dùng SQLite (đề cương cho phép), file tự tạo |
| 2 | Đường dẫn file DB khác nhau Mac (`/`) và Windows (`\`) | Lỗi không tìm thấy file / tạo DB sai chỗ | `SqlitePath.Resolve` ghép với ContentRoot bằng `Path.Combine`, chấp nhận cả `/` và `\` (có unit test) |
| 3 | Máy cài locale vi-VN dùng dấu phẩy thập phân | Nhập điểm `3.25` bị báo lỗi, chỉ trên một số máy | Cố định `InvariantCulture`; ngày hiển thị format `dd/MM/yyyy` |
| 4 | `Update-Database` (Package Manager Console) chỉ có trên VS Windows | Mac không chạy được lệnh trong đề cương | Dùng `dotnet ef` qua `dotnet-tools.json`; app tự `Migrate()` khi chạy |
| 5 | Commit file `.db` lên Git khi làm nhóm | Xung đột nhị phân, mất dữ liệu | `.gitignore` bỏ `App_Data/*.db`, mỗi máy seed lại dữ liệu giống nhau (Random seed cố định) |
| 6 | Xuống dòng CRLF/LF khác nhau | Diff rác khi Mac và Windows cùng sửa | `.gitattributes` + `.editorconfig` |
| 7 | SDK khác phiên bản giữa các máy | Build lỗi khó hiểu | `global.json` yêu cầu SDK 10.0.100+, dùng `rollForward: latestFeature` |
| 8 | Tìm "nguyen" không ra "Nguyễn" trên SQLite | Tìm kiếm kém | Cột `SearchName` không dấu + unit test |
| 9 | Ai cũng tự đăng ký được → xem dữ liệu SV | Lộ dữ liệu cá nhân | Đăng ký phải khớp Mã SV + Ngày sinh, rate limit |
| 10 | ResponseCache trên trang có đăng nhập | Người sau thấy trang của người trước | Chỉ cache API công khai; trang đăng nhập gửi `no-store` |
| 11 | Razor mã hóa ký tự tiếng Việt thành `&#x1EC5;` | HTML phình to, khó đọc khi debug | `WebEncoderOptions` cho phép Unicode (vẫn mã hóa `< > " ' &`) |
| 12 | Cache invalidation thiếu | Thống kê/dropdown hiển thị số cũ | `CacheInvalidator` gọi sau mọi thao tác ghi, tách riêng danh mục / sinh viên |
| 13 | Redis tắt làm sập trang thống kê | Lỗi 500 | Bắt lỗi cache, fallback đọc CSDL |
| 14 | Khóa tài khoản nhưng phiên cũ vẫn dùng được 30 phút | Không chặn kịp | `SecurityStampValidator` kiểm tra mỗi 1 phút |
| 15 | Xóa SV còn tài khoản đăng nhập | Tài khoản "mồ côi" | Xóa SV thì xóa luôn tài khoản |
| 16 | CSS/JS inline trong view | Khó bảo trì, buộc CSP phải mở `unsafe-inline` | Toàn bộ style ở `wwwroot/css/site.css`, script ở `wwwroot/js/*.js`; dữ liệu truyền qua `data-*` |
| 17 | `confirm()`/`alert()` của trình duyệt | Xấu, chặn luồng | Modal Bootstrap + toast dùng chung (`site.js`) |

Giới hạn còn lại (ghi vào phần "Đánh giá và hướng phát triển" của báo cáo):
- SQLite phù hợp 1 máy chủ, ít người ghi đồng thời. Khi triển khai thật nên chuyển PostgreSQL/SQL Server (chỉ đổi provider + tạo migration mới).
- Chưa gửi email xác nhận/quên mật khẩu (Admin đặt lại mật khẩu tạm). Có thể thêm `IEmailSender`.
- Rate limit theo IP: nếu cả lớp demo chung một mạng NAT trên một server thì có thể chạm giới hạn 10 lần/phút; chỉnh trong `Program.cs`.
- Tài khoản demo có mật khẩu mặc định: khi triển khai thật đặt `Seed:Enabled=false` hoặc đổi mật khẩu qua cấu hình `Seed:AdminPassword`...
- Dữ liệu điểm chỉ là GPA tổng; quản lý môn học/điểm chi tiết nằm ngoài phạm vi đề tài 1.
