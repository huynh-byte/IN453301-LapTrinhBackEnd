# Phần 1.1 — Redis bằng Docker và redis-cli

Redis chạy bằng **Docker Compose** (Docker Desktop, engine 29.8.2), service `redis`, image `redis:7`, cổng `6379`:

```powershell
Copy-Item .env.example .env          # rồi đặt POSTGRES_PASSWORD thật trong .env (không commit)
docker compose up -d                 # hoặc chỉ Redis: docker compose up -d redis
docker compose ps                    # các service ở trạng thái "healthy"
docker compose exec redis redis-cli  # mở redis-cli bên trong container
```

Máy em đã cài sẵn PostgreSQL 18 ở cổng 5432, nên em chỉ bật service `redis` (`docker compose up -d redis`) và dùng PostgreSQL có sẵn. Nếu muốn dùng PostgreSQL trong Docker thì đổi cổng bên trái thành `"5433:5432"`.

## Lệnh đã chạy và kết quả

Kết quả chép từ `redis-cli` trên máy em (ảnh bên dưới bảng). Lần `SET demo:otp ... EX 5` đầu tiên em gõ `GET` chậm quá 5 giây nên đã ra `(nil)`; em làm lại ở cuối ảnh (`PING`, `SET`, `GET` ngay lập tức, rồi `GET` sau 5 giây).

| Lệnh | Kết quả | Ý nghĩa |
|---|---|---|
| `PING` | `PONG` | Redis đang chạy và nhận lệnh |
| `SET demo:greeting "xin chao"` | `OK` | Lưu chuỗi vào key `demo:greeting` (chưa có hạn) |
| `GET demo:greeting` | `"xin chao"` | Đọc lại giá trị vừa lưu |
| `EXPIRE demo:greeting 30` | `(integer) 1` | Đặt hạn 30 giây cho key (1 = thành công) |
| `TTL demo:greeting` | `(integer) 23` | Còn 23 giây trước khi key tự hết hạn |
| `TTL demo:greeting` (8 giây sau) | `(integer) 15` | TTL giảm dần theo thời gian thực |
| `SET demo:otp 123456 EX 5` | `OK` | Lưu và đặt hạn 5 giây trong một lệnh |
| `GET demo:otp` (ngay sau đó) | `"123456"` | Key vẫn còn |
| `GET demo:otp` (6 giây sau) | `(nil)` | Key đã hết hạn và bị Redis tự xoá |
| `INCR demo:counter` | `(integer) 1` | Key chưa có thì coi như 0 rồi tăng lên 1 (thao tác nguyên tử) |
| `INCR demo:counter` | `(integer) 2` | Tăng tiếp — dùng làm bộ đếm (lượt xem, rate limit) |
| `DEL demo:counter` | `(integer) 1` | Xoá 1 key |
| `GET demo:counter` | `(nil)` | Key không còn |
| `TTL demo:counter` | `(integer) -2` | `-2` = key không tồn tại (`-1` = key tồn tại nhưng không có hạn) |

![Các lệnh redis-cli](images/redis-cli.png)

## Key của API trong Redis

`CourseService` dùng key `courses:list`; vì `InstanceName = "eduhub:"` nên key thật là **`eduhub:courses:list`**, TTL **60 giây** (danh sách chứa số chỗ đã đăng ký nên thay đổi thường xuyên; ngoài ra mỗi POST/PATCH thành công còn xoá key chủ động).

Gọi `GET` hai lần:

```console
$ curl -i http://localhost:5003/api/v1/courses
HTTP/1.1 200 OK
X-Cache: MISS
$ curl -i http://localhost:5003/api/v1/courses
HTTP/1.1 200 OK
X-Cache: HIT
```

| Lệnh (redis-cli) | Kết quả | Ý nghĩa |
|---|---|---|
| `SCAN 0 MATCH eduhub:*` | `1) "0"` `2) 1) "eduhub:courses:list"` | Key của API được tạo sau lần GET đầu (MISS); cursor `0` = đã quét hết |
| `TTL eduhub:courses:list` | `(integer) 59` | Còn 59 giây (TTL 60 giây) |
| `TYPE eduhub:courses:list` | `hash` | `AddStackExchangeRedisCache` lưu mỗi mục thành hash (trường `data` + thông tin hạn) |
| `HGET eduhub:courses:list data` | `[{"Id":1,"Title":"Lập trình Web","Capacity":40,"Registered":3}, …]` | Nội dung là JSON danh sách khoá học (tiếng Việt được escape `\uXXXX`) |

Sau một POST thành công:

```console
$ curl -i -X POST http://localhost:5003/api/v1/courses/4/registrations -H "Content-Type: application/json" -d '{"memberId": 5}'
HTTP/1.1 201 Created
Location: /api/v1/registrations/8
```

| Lệnh (redis-cli) | Kết quả | Ý nghĩa |
|---|---|---|
| `EXISTS eduhub:courses:list` | `(integer) 0` | POST đã gọi `InvalidateAsync` nên key bị xoá |

GET tiếp theo là `X-Cache: MISS` và khoá 4 đã hiện `"registered":1` (số mới từ CSDL, không phải số cũ trong cache).

**Khi Redis sập** (`docker compose stop redis`): `GET /api/v1/courses` vẫn trả `200` với `X-Cache: MISS` (dữ liệu từ PostgreSQL), log API có cảnh báo:

```text
warn: EduHub.MiniApi.Caching.CourseService[0]
      Cache read failed for courses:list; falling back to the database
```

Ảnh chụp khi Docker/Redis bị tắt: hai lần gọi cách nhau 56 giây (chưa hết TTL) nhưng đều `X-Cache: MISS` và vẫn `200 OK`, vì API không ghi/đọc được cache nên đọc thẳng PostgreSQL:

![Redis tắt: API vẫn trả dữ liệu, luôn MISS](images/redis-down.png)

Ảnh chụp `X-Cache`: xoá key, gọi lần 1 là `MISS` (đọc PostgreSQL và lưu cache), gọi ngay lần 2 là `HIT` (đọc từ Redis):

![X-Cache MISS rồi HIT](images/x-cache.png)