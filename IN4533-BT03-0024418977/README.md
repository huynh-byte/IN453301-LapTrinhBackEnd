# IN4533 - Bài tập 03: EduHub mini (Cache Redis, bảo mật, kiểm thử)

- **Họ và tên:** Lê Thị Huỳnh Như
- **MSSV:** 0024418977
- **Học phần:** Lập trình Back End (IN4533)

Bài này em làm tiếp từ API của BT02 (cùng 3 bảng `members`, `courses`, `registrations`). Em thêm cache bằng Redis cho danh sách khoá học, cấu hình CORS, rate limiting, bỏ mật khẩu ra khỏi code và viết test bằng xUnit + Moq.

## Cấu trúc thư mục

```
sql/01-schema.sql, sql/02-seed.sql     tạo bảng và dữ liệu mẫu (CSDL eduhub_bt03)
src/EduHub.MiniApi/
  Program.cs                           cấu hình Redis, CORS, rate limit, HTTPS và các endpoint
  Caching/CourseService.cs             cache-aside cho GET /api/v1/courses
  Data/                                repository PostgreSQL (có sẵn trong khung)
  Rules/RegistrationRules.cs           quy tắc nghiệp vụ (có sẵn trong khung)
tests/EduHub.MiniApi.Tests/
  Unit/RegistrationRulesTests.cs       unit test cho quy tắc nghiệp vụ
  Unit/CourseServiceTests.cs           unit test cho cache (dùng Moq)
  Integration/ApiTests.cs              integration test qua HTTP (WebApplicationFactory)
docs/redis.md                          Phần 1: lệnh redis-cli, key của API trong Redis
docs/security.md                       Phần 2: CORS, rate limiting, secret, HTTPS, SQL injection
docs/images/                           ảnh chụp màn hình
docker-compose.yml, .env.example       PostgreSQL + Redis bằng Docker
```

## 1. Cách em cài đặt

- **.NET SDK 10** (em dùng bản 10.0.401).
- **PostgreSQL 18**: em đã cài trực tiếp trên Windows từ BT02 (thư mục `D:\PostgreSQL\18`, chạy dưới dạng dịch vụ `postgresql-x64-18` ở cổng 5432). Vì cổng 5432 đã bị chiếm nên em **không** chạy service `postgres` trong Docker.
- **Redis 7**: em chạy bằng **Docker Desktop** qua `docker compose`, chỉ bật service `redis` (cổng 6379).

## 2. Cách chạy

Em dùng 2 cửa sổ PowerShell: cửa sổ 1 để chạy API, cửa sổ 2 để gõ các lệnh khác.

### Bước 1 – Tạo CSDL (làm một lần)

```powershell
cd D:\BackEnd\IN453301-LapTrinhBackEnd\IN4533-BT03-0024418977
chcp 65001
$env:PGCLIENTENCODING = "UTF8"
& "D:\PostgreSQL\18\bin\psql.exe" -h localhost -U postgres -c "CREATE DATABASE eduhub_bt03;"
& "D:\PostgreSQL\18\bin\psql.exe" -h localhost -U postgres -d eduhub_bt03 -f sql/01-schema.sql
& "D:\PostgreSQL\18\bin\psql.exe" -h localhost -U postgres -d eduhub_bt03 -f sql/02-seed.sql
```

(Phải `chcp 65001` trước, không thì tên khoá học tiếng Việt bị lỗi font.)

### Bước 2 – Lưu mật khẩu PostgreSQL bằng user-secrets

Trong `appsettings.json` em đã xoá mật khẩu, chỉ còn `Host`, `Database`, `Username`. Mật khẩu thật em để trong user-secrets nên không bị đẩy lên GitHub:

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=eduhub_bt03;Username=postgres;Password=<MAT_KHAU>" --project src/EduHub.MiniApi
dotnet user-secrets list --project src/EduHub.MiniApi
```

### Bước 3 – Bật Redis

Mở Docker Desktop trước, đợi chạy xong rồi:

```powershell
Copy-Item .env.example .env     # file .env đã có trong .gitignore
docker compose up -d redis
docker compose ps
```

### Bước 4 – Chạy API (cửa sổ 1)

```powershell
cd D:\BackEnd\IN453301-LapTrinhBackEnd\IN4533-BT03-0024418977
dotnet run --project src/EduHub.MiniApi
```

API chạy ở `http://localhost:5003`, phải thấy dòng `Hosting environment: Development` (user-secrets chỉ được đọc ở Development). Em có thêm file `Properties/launchSettings.json` để `dotnet run` tự chọn Development, vì khung ban đầu thiếu file này nên lúc đầu API chạy ở Production và không đọc được mật khẩu.

### Bước 5 – Gọi thử (cửa sổ 2)

```powershell
# xoá cache rồi gọi 2 lần: lần 1 MISS, lần 2 HIT
docker compose exec redis redis-cli DEL eduhub:courses:list; curl.exe -i http://localhost:5003/api/v1/courses; curl.exe -i http://localhost:5003/api/v1/courses

# tạo đăng ký (cache bị xoá, lần GET sau lại MISS)
curl.exe -i -X POST http://localhost:5003/api/v1/courses/4/registrations -H "Content-Type: application/json" -d '{\"memberId\": 5}'
```

### Bước 6 – Chạy test

Test không cần PostgreSQL hay Redis (dùng CSDL giả trong bộ nhớ và cache trong bộ nhớ):

```powershell
dotnet test
```

Kết quả: **40/40 test đạt** (unit test cho `RegistrationRules` và `CourseService`, integration test cho cache, CORS và rate limiting).

### Tắt

`Ctrl + C` ở cửa sổ 1 để dừng API, rồi `docker compose stop redis`.

## 3. Kết quả

**Phần 1 – Cache Redis** (chi tiết trong [docs/redis.md](docs/redis.md))

- Key trong Redis là `eduhub:courses:list`, TTL **60 giây**. Em chọn TTL ngắn vì danh sách có số chỗ đã đăng ký, thay đổi liên tục.
- Sau mỗi POST/PATCH thành công thì xoá key, nên lần GET sau luôn lấy số mới từ CSDL.
- Khi Redis bị tắt, API vẫn trả `200` (đọc thẳng PostgreSQL) và chỉ ghi cảnh báo vào log.

Lần 1 `MISS`, lần 2 `HIT`:

![X-Cache MISS rồi HIT](docs/images/x-cache.png)

Các lệnh redis-cli:

![redis-cli](docs/images/redis-cli.png)

Lúc làm bài em có lần quên mở Docker Desktop nên Redis không chạy, gọi mấy lần cũng ra `MISS`. Em giữ lại ảnh này vì nó cho thấy API vẫn chạy được khi Redis sập:

![Redis tắt, API vẫn trả dữ liệu](docs/images/redis-down.png)

**Phần 2 – Bảo mật** (chi tiết trong [docs/security.md](docs/security.md))

- CORS chỉ cho phép `http://localhost:5173`, origin khác không nhận được `Access-Control-Allow-Origin`.
- POST và PATCH bị giới hạn 5 lần / 60 giây cho mỗi IP, vượt quá thì trả `429` dạng Problem Details.
- Mật khẩu để ở user-secrets / biến môi trường / file `.env`, không có trong Git.
- HTTPS redirection và HSTS chỉ bật khi không phải Development.

**Phần 3 – Kiểm thử**: như Bước 6 ở trên.

## 4. Ghi chú

- Mỗi lần mở cửa sổ PowerShell mới phải `cd D:\BackEnd\IN453301-LapTrinhBackEnd\IN4533-BT03-0024418977` trước, không thì `dotnet run --project src/EduHub.MiniApi` báo không tìm thấy đường dẫn.
- Nếu gọi API mà lần nào cũng `MISS` thì kiểm tra lại Docker Desktop và Redis (`docker compose ps`).
