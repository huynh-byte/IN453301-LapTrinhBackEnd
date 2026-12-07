# IN4533 - Chương 3C: EduHub.Api (log, test, deploy)

- **Họ và tên:** Lê Thị Huỳnh Như
- **MSSV:** 0024418977
- **Học phần:** Lập trình Back End (IN4533)

Bài này em lấy EduHub.Api của Ch03A (khoá học, học viên, đăng ký) rồi làm thêm 3 phần: **ghi log** bằng Serilog, **viết test** (unit test và integration test, thêm Postman/Newman), và **đóng gói deploy** bằng Docker, docker compose, GitHub Actions. Em làm theo các ghi chú `// TODO(ch3c-Tk)` trong khung bài. Em vẫn để nguyên các dòng TODO đó, phần code của em nằm ngay bên dưới để thầy/cô dễ đối chiếu.

## Cấu trúc thư mục

```
src/EduHub.Api/
  Program.cs                         Serilog (T1), correlation id + request log (T2), /health (T5)
  Middleware/CorrelationIdMiddleware.cs   X-Correlation-Id (T2)
  Services/                          log trong CourseService, MemberService, RegistrationService (T2)
  Migrations/                        migration EF Core (có sẵn)
tests/EduHub.Api.Tests/
  Unit/                              CourseServiceTests (Moq), RegistrationServiceTests (InMemory) (T3)
  Integration/                       CoursesApiTests, MembersApiTests, RegistrationsApiTests (T4)
  Logging/, Support/                 test và lớp hỗ trợ có sẵn của khung bài (em không sửa)
postman/                             collection 20 request + environment (T4)
Dockerfile, .dockerignore            image multi-stage sdk -> aspnet (T5)
docker-compose.yml                   api + postgres (T6)
.github/workflows/ci.yml             test -> docker build, thêm job api-test chạy Newman (T6, T7)
scripts/smoke.sh                     script tự kiểm tra của khung bài (không sửa)
```

## Em đã làm gì

### T1 - Serilog
- Thay logger mặc định bằng `builder.Host.UseSerilog((ctx, services, lc) => ..., preserveStaticLogger: true)`.
- Mức `Information`, còn `Microsoft.AspNetCore` và `Microsoft.EntityFrameworkCore` em hạ xuống `Warning` cho đỡ rối. Riêng Development thì bật lại `Database.Command` để xem câu SQL.
- Enricher: `FromLogContext`, `WithMachineName`, `Application = EduHub.Api`.
- Console có in `[{CorrelationId}]`. File thì ghi JSON gọn (`CompactJsonFormatter`), mỗi ngày một file, giữ 14 file. Nếu `LogFile:Path` rỗng thì em không bật file sink, vì trong container chỉ cần log ra console.
- `UseSerilogRequestLogging`: mỗi request có đúng 1 dòng tóm tắt (đường dẫn, mã trạng thái, thời gian).

### T2 - Correlation id và log trong service
- Middleware đọc header `X-Correlation-Id`. Em chỉ nhận giá trị **an toàn**: không rỗng, tối đa 64 ký tự, chỉ gồm chữ/số ASCII, `-`, `_`. Nếu không đạt thì tạo id mới bằng `Guid.NewGuid().ToString("N")`. Lý do là giá trị này đi thẳng vào file log, nếu nhận bừa thì người ta có thể chèn xuống dòng để giả mạo log (log injection).
- Id được trả lại ở header response và đẩy vào `LogContext`. Nhờ vậy dòng log của service và dòng log request của cùng một request có chung CorrelationId. Middleware này phải đặt **trước** `UseSerilogRequestLogging`.
- Trong service em dùng **message template** (`{CourseId}`, `{Title}`...) chứ không dùng `$"..."`, để Serilog lưu thành thuộc tính riêng, sau này lọc được.
- Không ghi dữ liệu cá nhân: khi tạo học viên em chỉ log `{MemberId}`, không log họ tên hay email. Khi trùng email thì log báo trùng nhưng không ghi email ra.

### T3 - Unit test
- `CourseServiceTests`: mock `ICourseRepository` bằng Moq. Em kiểm tra cả kết quả trả về lẫn việc repository có được gọi hay không (`Times.Never` / `Times.Once`). Test cắt khoảng trắng của tiêu đề em đổi thành `[Theory]` với nhiều dữ liệu.
- `RegistrationServiceTests`: dùng DbContext InMemory và `FakeClock`. Có `[Theory]` cho chuyện "đăng ký đã huỷ thì không giữ chỗ" và `[Theory]` cho đủ 9 cặp chuyển trạng thái (3 cặp hợp lệ, 6 cặp phải bị từ chối).

### T4 - Integration test và Postman
- Integration test chạy cả API trong bộ nhớ bằng `WebApplicationFactory`: kiểm tra 201 + header Location, 400 dạng `application/problem+json` có `errors`, 404, 409, xoá rồi GET lại ra 404, PATCH đổi trạng thái, lọc `?status=confirmed`.
- Postman collection gồm 20 request chạy theo thứ tự: tạo khoá học (sức chứa 1), tìm kiếm, trùng tiêu đề, dữ liệu sai, tạo 2 học viên, A đăng ký, B bị 409 vì đầy, xác nhận, lọc, huỷ, B đăng ký được sau khi A huỷ, xoá khoá còn đăng ký bị 409, kiểm tra correlation id. Mỗi lần chạy, request 02 tạo một `runId` mới nên chạy lại nhiều lần không bị trùng dữ liệu.

### T5 - /health và Dockerfile
- `AddHealthChecks().AddDbContextCheck<AppDbContext>("database")` và `MapHealthChecks("/health")`: nối được CSDL thì trả `Healthy`.
- Dockerfile 2 stage. Em copy file `.csproj` rồi `restore` trước, sau đó mới copy code, để lần sau sửa code không phải tải lại gói NuGet. Image cuối chỉ có runtime `aspnet`, chạy bằng `USER $APP_UID` (không chạy root), nghe ở cổng 8080, và không chứa mật khẩu.
- `.dockerignore` bỏ `bin/`, `obj/`, `logs/`, `tests/`, `.git/`, `.env`...

### T6 - docker compose và CI
- Service `api` build từ Dockerfile, đợi `postgres` healthy rồi mới chạy. Mật khẩu lấy từ `.env` (`${DB_PASSWORD:?...}`, thiếu là compose báo lỗi ngay).
- Healthcheck của api: image aspnet không có `curl`, nên em mở kết nối TCP bằng bash (`/dev/tcp`) rồi gửi `GET /health`.
- GitHub Actions có 3 job: `test` (restore, build, test, có thu coverage), `docker` (`needs: test`, test đỏ thì không build image) và `api-test` (bài T7 tùy chọn: dựng cả stack bằng compose rồi chạy Newman). Mật khẩu DB trong CI được tạo ngẫu nhiên bằng `openssl rand`.

## Cách chạy

Cần .NET SDK 10, Docker Desktop, Node.js (để chạy Newman).

```powershell
cd D:\BackEnd\ch03\starter
copy .env.example .env      # rồi sửa DB_PASSWORD trong .env thành mật khẩu của mình
```

**Cách 1 - chạy bằng dotnet run** (PostgreSQL trong Docker ở cổng 5433):

```powershell
docker compose up -d postgres
$env:ConnectionStrings__Default = "Host=localhost;Port=5433;Database=eduhub_ch03c;Username=eduhub;Password=<DB_PASSWORD trong .env>"
dotnet run --project src/EduHub.Api
```

API chạy ở http://localhost:5082, trang Scalar ở http://localhost:5082/scalar/v1. Ở Development API tự chạy migration và nạp dữ liệu mẫu.

**Cách 2 - chạy cả hệ thống bằng Docker:**

```powershell
docker compose up -d --build --wait
curl http://localhost:5082/health
docker compose down -v      # chạy xong thì tắt, -v xoá luôn dữ liệu
```

## Kiểm tra

```powershell
dotnet test
npx -y newman run postman/eduhub.postman_collection.json -e postman/eduhub.postman_environment.json
```

Smoke test thì em chạy trong Git Bash:

```bash
MSYS_NO_PATHCONV=1 scripts/smoke.sh                  # khi chạy bằng dotnet run
SKIP_LOGFILE=1 MSYS_NO_PATHCONV=1 scripts/smoke.sh   # khi chạy bằng docker compose (không có file log)
```

Kết quả trên máy em:

| Kiểm tra | Kết quả |
|---|---|
| `dotnet test` | 60/60 test đạt |
| `scripts/smoke.sh` (dotnet run) | 32/32 đạt |
| Newman (dotnet run) | 20 request, 40/40 assertion đạt |
| `docker compose up --build --wait` + smoke `SKIP_LOGFILE=1` | api và postgres đều Healthy; 23/23 đạt (phần file log được bỏ qua) |

## Những điểm em phải chú ý và chỗ bị vướng

- **`.ReadFrom.Services(services)` không được bỏ.** Project test cắm `CapturingSink` vào DI, Serilog chỉ lấy được sink đó qua dòng này. Còn `preserveStaticLogger: true` thì cần vì test khởi động nhiều host cùng lúc.
- **Thứ tự middleware.** `CorrelationIdMiddleware` phải đứng trước `UseSerilogRequestLogging`, thì dòng tóm tắt request mới có CorrelationId.
- **Mỗi nhánh từ chối chỉ log 1 lần.** Test `Register_FullCourse_LogsWarning_WithCounts` yêu cầu đúng 1 dòng Warning khi khoá học đầy, nên em log ngay trước `return`, không log thêm ở controller.
- **`{From}` khi đổi trạng thái.** Nếu log sau khi gán `Status = newStatus` thì From và To giống nhau, nên em lưu trạng thái cũ vào biến `from` trước khi gán.
- **Healthcheck trong compose.** Image `aspnet` không có curl. Trong YAML, `\r\n` phải viết thành `\\r\\n`. Em đã viết sai một lần, `docker compose config` vẫn chạy nhưng chuỗi gửi đi bị sai, em phải sửa lại.
- **Git Bash đổi đường dẫn.** Chạy `smoke.sh` trong Git Bash trên Windows phải thêm `MSYS_NO_PATHCONV=1`, không thì Git Bash tự đổi các đường dẫn dạng `/...`.
- **Smoke test với Docker vẫn đọc file log cũ.** Em chạy `dotnet run` trước, nên còn thư mục `src/EduHub.Api/logs`. Lúc chạy smoke với Docker, script thấy thư mục đó, đọc log cũ, và báo 2 lỗi CorrelationId dù có `SKIP_LOGFILE=1`. Em xoá thư mục `logs/` đi rồi chạy lại thì đạt hết.
- **Mạng chậm.** `docker build` đứng rất lâu ở bước `dotnet restore` và `npx newman` tải chậm. Nhờ copy `.csproj` restore trước nên các lần build sau dùng cache, nhanh hơn nhiều.

## Không đưa lên GitHub

`bin/`, `obj/`, `logs/`, `TestResults/` và `.env` (chứa mật khẩu thật) đều nằm trong `.gitignore`. Trong repo chỉ có `.env.example` với mật khẩu mẫu.
