# IN4533 - Bài tập 02: EduHub mini (PostgreSQL & REST API)

- **Họ và tên:** Lê Thị Huỳnh Như
- **MSSV:** 0024418977
- **Học phần:** Lập trình Back End (IN4533)

## Cấu trúc thư mục

- `sql/01-schema.sql`: Tạo 3 bảng `members`, `courses`, `registrations` cùng khoá chính, khoá ngoại, `UNIQUE (member_id, course_id)` và ràng buộc `CHECK` cho `status`.
- `sql/02-seed.sql`: Thêm dữ liệu mẫu (5 thành viên, 4 khoá học, 6 phiếu đăng ký với đủ 3 trạng thái `pending`, `confirmed`, `cancelled`).
- `sql/03-queries.sql`: 3 câu truy vấn (a), (b), (c) theo yêu cầu phần 1.4.
- `docs/api.md`: Bảng thiết kế 4 endpoint của `registrations` và JSON request/response mẫu (có lỗi `409 Conflict` theo RFC 9457).
- `docs/requests.md`: Các lệnh `curl` kiểm thử cho 4 chức năng.
- `docs/images/`: Ảnh chụp màn hình kết nối PostgreSQL và kết quả test API.
- `src/`: Mã nguồn ASP.NET Core Minimal API kết nối PostgreSQL bằng `Npgsql`.

## 1. Cách cài đặt và kết nối PostgreSQL

Em cài đặt trực tiếp **PostgreSQL 18** trên Windows (dịch vụ `postgresql-x64-18` chạy ở `localhost:5432`).

Kết nối bằng `psql`:

```powershell
& "D:\PostgreSQL\18\bin\psql.exe" -h localhost -p 5432 -U postgres
```

Tạo database mới cho bài tập (em đặt là `eduhub_bt02` để không đụng database khác trên máy):

```powershell
& "D:\PostgreSQL\18\bin\psql.exe" -h localhost -p 5432 -U postgres -c "CREATE DATABASE eduhub_bt02;"
```

Ảnh kết nối thành công bằng `psql`:

![Kết nối PostgreSQL thành công](docs/images/01-postgres-connect.png)

## 2. Cách chạy các tệp SQL

Do có dữ liệu tiếng Việt nên em chuyển terminal sang UTF-8 trước rồi chạy lần lượt 3 file SQL:

```powershell
chcp 65001
$env:PGCLIENTENCODING = "UTF8"
& "D:\PostgreSQL\18\bin\psql.exe" -h localhost -p 5432 -U postgres -d eduhub_bt02 -v ON_ERROR_STOP=1 -f sql/01-schema.sql
& "D:\PostgreSQL\18\bin\psql.exe" -h localhost -p 5432 -U postgres -d eduhub_bt02 -v ON_ERROR_STOP=1 -f sql/02-seed.sql
& "D:\PostgreSQL\18\bin\psql.exe" -h localhost -p 5432 -U postgres -d eduhub_bt02 -v ON_ERROR_STOP=1 -f sql/03-queries.sql
```

## 3. Cách chạy Minimal API và kiểm thử

File `src/appsettings.json` chỉ để chuỗi kết nối mẫu (`Password=YOUR_PASSWORD_HERE`), không đưa mật khẩu thật lên GitHub. Khi chạy trên máy, truyền chuỗi kết nối qua biến môi trường:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=eduhub_bt02;Username=postgres;Password=<MAT_KHAU_POSTGRES>"
dotnet run --project src/EduHubApi.csproj
```

API chạy tại địa chỉ `http://localhost:5000`.

Mở một cửa sổ PowerShell khác để gọi thử các endpoint bằng `curl.exe` (chi tiết xem thêm ở `docs/requests.md`):

```powershell
curl.exe -i http://localhost:5000/api/v1/courses/2/registrations
curl.exe -i -X POST http://localhost:5000/api/v1/courses/2/registrations -H "Content-Type: application/json" -d '{\"memberId\": 3}'
curl.exe -i -X PATCH http://localhost:5000/api/v1/registrations/7 -H "Content-Type: application/json" -d '{\"status\": \"confirmed\"}'
curl.exe -i -X DELETE http://localhost:5000/api/v1/registrations/7
```

Ảnh kết quả gọi thử API:

![Kiểm thử GET và POST API](docs/images/02-api-test-get-post.png)

![Kiểm thử PATCH và DELETE API](docs/images/03-api-test-patch-delete.png)
