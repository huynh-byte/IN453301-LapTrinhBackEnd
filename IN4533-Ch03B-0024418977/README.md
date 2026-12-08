# IN4533 - Chương 3B: EduHub.Api (cache, API client, xác thực và phân quyền)

- **Họ và tên:** Lê Thị Huỳnh Như
- **MSSV:** 0024418977
- **Học phần:** Lập trình Back End (IN4533)

Bài này em lấy EduHub.Api của Ch03A (khoá học, học viên, đăng ký) rồi làm thêm 3 phần:
- **Cache:** bộ nhớ trong (IMemoryCache), Redis và Output Cache.
- **Gọi API thời tiết** qua HttpClient có retry, timeout và circuit breaker.
- **Đăng nhập bằng JWT**, phân quyền theo role, claim và policy, cộng thêm CORS.

Em làm theo các ghi chú `// TODO(ch3b-Tk)` trong khung bài. Em giữ nguyên các dòng TODO, code của em nằm ngay bên dưới.

## Em đã làm gì

### T1 - IMemoryCache cho chi tiết khoá học (`Services/CourseCache.cs`)
- Dùng kiểu cache-aside: có trong cache thì trả luôn, **không chạy câu SQL nào**. Chưa có thì đọc CSDL rồi lưu lại.
- Mỗi mục hết hạn sau 5 phút (tuyệt đối), hoặc sau 1 phút nếu không ai đọc (trượt).
- **Không cache kết quả "không tìm thấy"**, vì khoá học có thể được tạo ngay sau đó.
- `RemoveDetail` xoá mục của khoá học. Service đã gọi hàm này sau PUT, DELETE và mỗi lần đăng ký thay đổi (vì `registeredCount` đổi).

### T2 - Redis cho danh sách khoá học
- `Program.cs` đổi `AddDistributedMemoryCache` thành `AddStackExchangeRedisCache` (tiền tố `eduhub:`).
- Khoá cache có dạng `courses:list:v<phiên bản>:<từ khoá>:<page>:<size>`, lưu 2 phút. Từ khoá dài quá 100 ký tự thì không cache.
- Mỗi lần ghi, em chỉ đổi **số phiên bản** (một Guid mới) thay vì đi tìm và xoá từng khoá. Các danh sách cũ không ai đọc nữa và tự hết hạn.
- **Redis hỏng thì API vẫn chạy:** mọi lệnh Redis đều bọc `try/catch`, chỉ ghi warning rồi đọc thẳng CSDL. Xoá cache thất bại cũng không làm một lần ghi thành công bị trả 500.

### T3 - Output Cache cho `GET /api/courses/catalog`
- Policy `Catalog`: lưu 60 giây, gắn tag `courses`, khác header `Origin` thì cache riêng.
- `[ResponseCache(Duration = 30)]` thêm header `Cache-Control: public,max-age=30` để trình duyệt cũng giữ 30 giây.
- Sau khi POST, PUT, DELETE khoá học **thành công**, controller gọi `EvictByTagAsync("courses")` để catalog hiện ngay dữ liệu mới.

### T4 - HttpClient gọi API thời tiết có resilience
- `WeatherClient` là typed client. URL tạo bằng `FormattableString.Invariant`, vì máy cài tiếng Việt sẽ viết `10.46` thành `10,46`.
- `AddStandardResilienceHandler` đọc cấu hình từ mục `Weather`:
  - timeout mỗi lần gọi và timeout tổng;
  - retry có backoff tăng dần và jitter, không retry các method không an toàn;
  - circuit breaker ngắt khi 50% số lần gọi bị lỗi.
- Controller đổi lỗi thành Problem Details:

  | Lỗi | Mã trả về |
  |---|---|
  | quá chậm | 504 |
  | mạch đang ngắt | 503 |
  | server thời tiết lỗi, hoặc JSON hỏng | 502 |

### T5 - Identity + JWT
- Đăng ký: email chuẩn hoá về chữ thường; trùng email trả 409; mật khẩu yếu trả 400 kèm lỗi ở trường `Password`. Tài khoản mới có role `Member`.
- Đăng nhập: **sai email và sai mật khẩu đều trả cùng một câu 401**, để người khác không dò được email nào đã có tài khoản.
- Token chứa id, email, các role và claim của người dùng (ví dụ `Permission = courses.delete`). Token ký bằng HMAC-SHA256 và hết hạn sau 30 phút.
- Khoá ký đọc từ cấu hình. Thiếu khoá thì **API dừng ngay lúc khởi động**, không chạy với khoá rỗng.
- `GET /api/auth/me` có `[Authorize]`, trả thông tin đọc từ token.

### T6 - Phân quyền và CORS
- Policy `AdminOnly` (role Admin) và `CanDeleteCourses` (claim `Permission = courses.delete`).
- Áp dụng vào các API:

  | API | Quyền cần có |
  |---|---|
  | Tạo, sửa khoá học | Admin |
  | Xoá khoá học | claim `courses.delete` |
  | `/api/members` | Admin, vì có email học viên |
  | Đăng ký khoá học | chỉ cần đăng nhập |
  | Xem danh sách đăng ký của một khoá | Admin |

- CORS chỉ cho đúng origin `http://localhost:5173` (front-end IN4529), không dùng `AllowAnyOrigin`. `UseCors` đứng đầu, nên cả response 401 cũng có header CORS.

## Cách chạy

Cần .NET SDK 10 và Docker Desktop. Có thể mở `EduHub.Api.csproj` bằng Visual Studio rồi bấm **▶ http**, hoặc chạy bằng lệnh như dưới.

**Lưu ý trên máy em:** máy đã cài PostgreSQL 18 ở cổng 5432, nên container `postgres` trong `docker-compose.yml` không mở được cổng 5432. Em chạy Redis bằng compose, còn PostgreSQL thì chạy một container ở cổng 5434:

```powershell
docker compose up -d --wait redis
docker run -d --name eduhub-ch03b-pg -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=eduhub_ch03b -p 5434:5432 postgres:18
$env:ConnectionStrings__Default = "Host=localhost;Port=5434;Database=eduhub_ch03b;Username=postgres;Password=postgres"
dotnet run
```

Máy chưa có PostgreSQL thì chỉ cần `docker compose up -d` rồi `dotnet run`.

- API: http://localhost:5081, trang thử API: http://localhost:5081/scalar/v1
- Tài khoản admin mẫu: `admin@eduhub.local` / `Admin@12345`. Tài khoản này chỉ dùng trên máy học, được tạo từ `appsettings.Development.json`.
- Em thêm `Properties/launchSettings.json` để `dotnet run` và Visual Studio chạy ở môi trường **Development**. Nếu không có file này, app chạy ở Production, không đọc khoá JWT trong `appsettings.Development.json`, và sẽ dừng ngay với lỗi `Jwt:SecretKey is missing`.

## Kiểm tra

API đang chạy thì mở cửa sổ Git Bash khác:

```bash
MSYS_NO_PATHCONV=1 scripts/smoke.sh
```

Kết quả trên máy em: **68 passed, 0 failed**.

Thử bằng tay trên Scalar:
1. `POST /api/auth/login` với tài khoản admin, copy `token`.
2. Bấm **Auth**, dán token vào ô Bearer.
3. Gọi `POST /api/courses`: có token admin thì được 201, không có token thì 401.
4. Đăng ký một tài khoản mới (role Member), đăng nhập bằng tài khoản đó rồi gọi lại `POST /api/courses`: phải ra 403.

## Những chỗ em bị vướng

- **API dừng ngay khi `dotnet run`.** Lỗi là `Jwt:SecretKey is missing`. Khung bài không có `launchSettings.json` nên app chạy ở Production và không đọc `appsettings.Development.json`. Em thêm launch profile Development là chạy được. Lỗi này cũng cho thấy phần "thiếu khoá thì dừng lúc khởi động" đã hoạt động đúng.
- **Trùng cổng 5432** với PostgreSQL cài sẵn, nên em chạy PostgreSQL trong Docker ở cổng khác (xem phần chạy).
- **Chỉ xoá cache khi ghi thành công.** Nếu POST bị 409 (trùng tiêu đề) thì không cần evict. Em kiểm tra `result.Error == ErrorKind.None` trước khi gọi `EvictByTagAsync`.
- **Thứ tự middleware:** `UseCors` rồi `UseAuthentication`, `UseAuthorization`, cuối cùng `UseOutputCache`. Nếu đặt Output Cache trước Authorization thì có thể trả nhầm bản cache cho người chưa được phép.

## Không đưa lên GitHub

`bin/`, `obj/`, `.env` nằm trong `.gitignore`. Khoá JWT trong `appsettings.Development.json` là khoá mẫu của khung bài, chỉ dùng trên máy học tập, không phải khoá thật.
