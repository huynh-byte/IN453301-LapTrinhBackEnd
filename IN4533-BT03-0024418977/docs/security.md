# Phần 2 — Bảo mật

## 2.1 CORS

Cấu hình trong `Program.cs`: policy `frontend` chỉ cho origin `http://localhost:5173`, method `GET, POST, PATCH`, header `Content-Type`, và expose header `X-Cache` để JavaScript ở front-end đọc được. `app.UseCors(...)` đặt **trước** `app.UseRateLimiter()` để preflight không bị tính vào hạn mức ghi.

Preflight từ front-end hợp lệ:

```console
$ curl -i -X OPTIONS http://localhost:5003/api/v1/courses/1/registrations \
       -H "Origin: http://localhost:5173" \
       -H "Access-Control-Request-Method: POST" \
       -H "Access-Control-Request-Headers: content-type"
HTTP/1.1 204 No Content
Access-Control-Allow-Headers: Content-Type
Access-Control-Allow-Methods: GET,POST,PATCH
Access-Control-Allow-Origin: http://localhost:5173
```

Preflight từ một origin lạ:

```console
$ curl -i -X OPTIONS http://localhost:5003/api/v1/courses/1/registrations \
       -H "Origin: http://evil.example" \
       -H "Access-Control-Request-Method: POST" \
       -H "Access-Control-Request-Headers: content-type"
HTTP/1.1 204 No Content
```

Vì sao origin lạ không nhận được `Access-Control-Allow-Origin`: middleware CORS so `Origin` của request với danh sách `WithOrigins(...)`; `http://evil.example` không có trong danh sách nên server không thêm header nào. Trình duyệt thấy response thiếu `Access-Control-Allow-Origin` khớp với trang đang chạy nên **chặn** request thật (và không cho JavaScript đọc response). CORS do trình duyệt thực thi: `curl` hay Postman vẫn gọi được, vì vậy CORS không thay cho xác thực/phân quyền.

## 2.2 Rate limiting

- Policy `writes`: **cửa sổ cố định (fixed window) 5 request / 60 giây cho mỗi địa chỉ IP**, `QueueLimit = 0` (vượt là từ chối ngay).
- Áp cho hai endpoint ghi: `POST /api/v1/courses/{courseId}/registrations` và `PATCH /api/v1/registrations/{id}` (`.RequireRateLimiting("writes")`). `GET /api/v1/courses` không bị giới hạn vì đã có cache.
- Bị chặn → `429 Too Many Requests`, body Problem Details, header `Retry-After` cho biết số giây phải chờ.
- Con số đọc từ `appsettings.json` (`RateLimiting:Writes:PermitLimit`, `WindowSeconds`) nên đổi được mà không sửa code.

Gửi 6 POST liên tiếp, mã trạng thái lần lượt là `201 409 409 409 409 429` (lần 2–5 trùng đăng ký nên 409, nhưng vẫn bị tính vào hạn mức). Response lần thứ 6 (và các lần sau trong cùng 60 giây):

```console
$ curl -i -X POST http://localhost:5003/api/v1/courses/4/registrations \
       -H "Content-Type: application/json" -d '{"memberId": 5}'
HTTP/1.1 429 Too Many Requests
Content-Type: application/problem+json
Retry-After: 60

{"type":"https://tools.ietf.org/html/rfc6585#section-4","title":"Too Many Requests","status":429,
 "detail":"At most 5 write requests per 60 seconds. Try again later.","traceId":"00-271a46b5…-00"}
```

## 2.3 Secret và HTTPS

**Connection string.** `appsettings.json` (được commit) chỉ còn `Host=localhost;Port=5432;Database=eduhub_bt03;Username=postgres`, **không có mật khẩu**. Chuỗi đầy đủ đặt ở ngoài Git:

- Môi trường Development: **user-secrets** (lưu trong hồ sơ người dùng, `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`, không nằm trong thư mục dự án):

  ```powershell
  cd src/EduHub.MiniApi
  dotnet user-secrets init        # đã chạy: thêm <UserSecretsId> vào .csproj
  dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=eduhub_bt03;Username=postgres;Password=<mật khẩu>"
  dotnet user-secrets list
  ```

- Máy chủ / CI: biến môi trường `ConnectionStrings__Default` (hai dấu gạch dưới thay cho `:`):

  ```powershell
  $env:ConnectionStrings__Default = "Host=...;Database=eduhub_bt03;Username=postgres;Password=<mật khẩu>"
  ```

- Docker Compose: `POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}` đọc từ tệp `.env` (đã có trong `.gitignore`); kho chỉ commit `.env.example` với giá trị giả `change-me`.

Thứ tự ưu tiên cấu hình của ASP.NET Core: `appsettings.json` < `appsettings.{Environment}.json` < user-secrets (chỉ Development) < biến môi trường < tham số dòng lệnh, nên giá trị bí mật luôn ghi đè giá trị mẫu trong tệp.

**HTTPS.** `UseHsts()` và `UseHttpsRedirection()` chỉ bật khi **không phải** Development (và không phải môi trường `Testing` của integration test), tức là ở Staging/Production. Ở Development API chạy `http://localhost:5003` cho tiện thử bằng `curl`; HSTS không bật ở máy dev vì trình duyệt sẽ nhớ "luôn dùng HTTPS" cho `localhost` và gây phiền cho các dự án khác.

## Vì sao truy vấn tham số chống được SQL injection?

Với truy vấn tham số, câu SQL (`... WHERE id = @id`) và giá trị được gửi tới PostgreSQL **tách riêng**: server phân tích cú pháp câu lệnh trước, sau đó giá trị chỉ được dùng như **dữ liệu**, không bao giờ được hiểu là mã SQL. Ví dụ kẻ tấn công gửi `memberId` là chuỗi `1; DROP TABLE registrations; --`. Nếu nối chuỗi (`"... WHERE id = " + input`), câu lệnh trở thành `WHERE id = 1; DROP TABLE registrations; --` và bảng bị xoá. Với `cmd.Parameters.AddWithValue("id", input)`, PostgreSQL chỉ so sánh `id` với giá trị đó (và báo lỗi kiểu dữ liệu vì đó không phải số nguyên), nên không lệnh nào khác được chạy. Trong dự án, mọi câu SQL ở `NpgsqlEduHubRepository` đều dùng tham số, kể cả `UpdateStatusAsync` nhận `status` từ người dùng.
