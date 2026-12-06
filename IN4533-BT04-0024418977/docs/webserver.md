# Phần 2 — Web server

## 2.1 Reverse proxy

<!-- TODO(bt04-2.1): dán kết quả curl http://localhost:8080/api/v1/whoami, giải thích remoteIp -->

Chỉ Nginx mở cổng ra ngoài (`8080:80`); `location /api/` chuyển request sang upstream `eduhub_api` và giữ nguyên đường dẫn `/api/v1/...` (vì `proxy_pass http://eduhub_api;` không có URI phía sau). Nginx gửi kèm `Host`, `X-Real-IP`, `X-Forwarded-For`, `X-Forwarded-Proto`; API bật `UseForwardedHeaders()` để đọc lại IP và scheme gốc.

```console
$ curl http://localhost:8080/api/v1/whoami
{"instance":"api2","remoteIp":"172.19.0.1","scheme":"http"}

$ docker compose exec nginx hostname -i
172.19.0.7

$ curl -H "X-Forwarded-For: 203.0.113.7" http://localhost:8080/api/v1/whoami
{"instance":"api1","remoteIp":"172.19.0.1","scheme":"http"}

$ curl -o /dev/null -w "%{http_code}\n" http://localhost:8080/health
404
```

Giải thích `remoteIp`:

- Kết nối TCP tới API là **từ Nginx** (`172.19.0.7`). Nếu không có `UseForwardedHeaders`, `remoteIp` sẽ là `172.19.0.7` cho mọi request — API không biết ai là client thật (rate limit, log, chặn IP đều sai).
- Có `UseForwardedHeaders`, API lấy IP trong `X-Forwarded-For` do Nginx thêm (`$proxy_add_x_forwarded_for`). Ở đây là `172.19.0.1`: đó là **gateway của mạng Docker**, tức máy của em nhìn từ trong mạng Docker (Docker Desktop chuyển cổng 8080 của Windows vào container Nginx qua gateway này). Nếu gọi từ máy khác trong mạng LAN thì sẽ thấy IP của máy đó.
- Vì Nginx có IP động trong mạng Docker, em xoá `KnownIPNetworks` / `KnownProxies` (mặc định chỉ tin `127.0.0.1`). Điều này an toàn vì API không publish cổng, chỉ Nginx gọi được API.
- Client tự gửi `X-Forwarded-For: 203.0.113.7` để giả IP: Nginx **nối thêm** IP thật vào cuối (`203.0.113.7, 172.19.0.1`), còn API đặt `ForwardLimit = 1` nên chỉ lấy giá trị cuối cùng (do Nginx thêm) → vẫn ra `172.19.0.1`, IP giả bị bỏ qua.
- `/health` chỉ dành cho healthcheck trong mạng Docker; Nginx chỉ chuyển `/api/` nên `/health` từ ngoài vào là `404`.

## 2.2 Load balancing

<!-- TODO(bt04-2.2): dán kết quả vòng lặp curl thấy X-Instance đổi giữa api1 và api2 -->

`upstream eduhub_api { zone eduhub_api 64k; server api1:8080; server api2:8080; }` — mặc định Nginx chia **round robin** (lần lượt từng server). `zone` đặt bộ đếm trong vùng nhớ chung để mọi worker process của Nginx dùng chung một vòng. Em thêm `resolver 127.0.0.11` (DNS nội bộ của Docker) và `resolve` sau mỗi `server`: lúc đầu khi em sửa code rồi `docker compose up -d --build`, `api1`/`api2` được tạo lại với IP mới nhưng Nginx vẫn giữ IP cũ (Nginx chỉ tra tên một lần lúc khởi động), nên chỉ còn `api2` trả lời. Có `resolve` thì Nginx tự tra lại IP. Middleware trong API thêm header `X-Instance` = hostname của container (`api1` / `api2`, đặt bằng `hostname:` trong compose).

```text
$ for i in 1 2 3 4 5 6; do curl -s -D - -o /dev/null http://localhost:8080/api/v1/courses/1/registrations | grep -i '^x-instance'; done
X-Instance: api2
X-Instance: api1
X-Instance: api2
X-Instance: api1
X-Instance: api2
X-Instance: api1
```

Vì sao API phải stateless thì mới chia tải được?

Mỗi request có thể rơi vào `api1` hoặc `api2` bất kỳ, request sau của cùng một người dùng thường sang bản kia. Nếu API giữ trạng thái **trong bộ nhớ của tiến trình** (session, giỏ hàng, cache, bộ đếm…) thì bản kia không có trạng thái đó → kết quả sai hoặc mất dữ liệu (ví dụ đăng nhập ở `api1` rồi request sau ở `api2` bị coi là chưa đăng nhập). Vì vậy API của em không lưu gì trong bộ nhớ giữa các request: mọi dữ liệu nằm ở **PostgreSQL** (dùng chung), sự kiện đi qua **Kafka**, nếu cần cache hay session thì để ở **Redis** dùng chung (như BT03) hoặc trong token (JWT). Khi đó bản nào trả lời cũng như nhau, có thể thêm `api3`, `api4` hoặc tắt một bản mà người dùng không bị ảnh hưởng.

## 2.3 File tĩnh và IIS

<!-- TODO(bt04-2.3): trả lời ngắn (5–8 câu): IIS là gì, khi nào chọn IIS thay vì Nginx,
     ASP.NET Core Module (ANCM) và Hosting Bundle làm gì, in-process khác out-of-process ra sao -->

Nginx vừa phục vụ trang tĩnh `public/index.html` ở `/` (`root /usr/share/nginx/html; index index.html;`), vừa chuyển `/api/` sang API. Trang và API cùng một origin (`http://localhost:8080`) nên nút "Xem đăng ký" gọi `fetch('/api/v1/...')` mà không cần CORS. `/health` không nằm dưới `/api/` nên không lộ ra ngoài (Nginx trả 404), chỉ healthcheck trong mạng Docker gọi được.

**IIS** (Internet Information Services) là web server của Microsoft, chạy trên Windows Server, quản lý bằng giao diện IIS Manager, tích hợp sẵn Windows Authentication, chứng chỉ SSL của Windows và Application Pool. **Nên chọn IIS thay Nginx** khi hạ tầng là Windows Server có sẵn (doanh nghiệp, cơ quan dùng Active Directory), cần đăng nhập bằng tài khoản Windows, hoặc host chung với ứng dụng ASP.NET (.NET Framework) cũ; còn khi chạy Linux/Docker như bài này thì Nginx nhẹ, miễn phí và phổ biến hơn. **ASP.NET Core Module (ANCM)** là module gắn vào IIS để IIS biết cách khởi động và chuyển request cho ứng dụng ASP.NET Core; **Hosting Bundle** là gói cài đặt gồm .NET Runtime, ASP.NET Core Runtime và ANCM, phải cài trên máy chủ IIS trước khi deploy. Có hai chế độ: **in-process** (mặc định) — ứng dụng chạy ngay trong tiến trình worker của IIS (`w3wp.exe`), dùng server `IISHttpServer`, không qua Kestrel nên nhanh hơn; **out-of-process** — ứng dụng chạy trong tiến trình `dotnet` riêng với Kestrel, IIS chỉ đóng vai reverse proxy chuyển request sang (giống cách Nginx làm ở bài này), chậm hơn một chút nhưng tách biệt và có thể dùng khi cần Kestrel.
