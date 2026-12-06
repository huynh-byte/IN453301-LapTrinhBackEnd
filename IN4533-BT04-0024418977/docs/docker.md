# Phần 1 — Docker

<!-- TODO(bt04-1.3) -->

Hệ thống gồm 7 service trong `compose.yaml`:

| Service | Image | Vai trò |
|---|---|---|
| `postgres` | `postgres:18` | CSDL, dữ liệu ở named volume `pgdata`, tự chạy `sql/*.sql` lần đầu |
| `api1`, `api2` | build từ `Dockerfile` | hai bản API giống nhau (YAML anchor `x-api`), không publish cổng |
| `nginx` | `nginx:1.29-alpine` | cổng duy nhất ra ngoài (`8080:80`), reverse proxy + chia tải + trang tĩnh |
| `kafka` | `apache/kafka:4.1.0` | message broker KRaft 1 node |
| `kafka-init` | `apache/kafka:4.1.0` | chạy 1 lần: tạo topic `registration-created` (3 partition) rồi thoát |
| `worker` | build từ `worker/Dockerfile` | consumer group `email-service`, "gửi" email xác nhận |

**Dockerfile multi-stage**: stage `build` dùng image `sdk:10.0` (1,31 GB) để restore và publish; stage cuối chỉ dùng `aspnet:10.0` (API) hoặc `runtime:10.0` (worker) và chỉ copy thư mục publish, nên image chạy nhỏ hơn nhiều và không chứa mã nguồn hay SDK. Copy `.csproj` và `dotnet restore` trước khi copy code để Docker dùng lại layer cache: chỉ sửa code thì không phải tải lại package. Container chạy bằng user không phải root (`USER $APP_UID`). Mật khẩu không nằm trong image: `compose.yaml` đọc `DB_PASSWORD` từ `.env` (đã có trong `.gitignore`) và truyền vào qua biến môi trường `ConnectionStrings__Default`. `.dockerignore` loại `bin/`, `obj/`, `.git`, `.env`, `appsettings.Development.json`.

**Thứ tự khởi động** dùng `depends_on` + `condition`: `postgres` healthy (`pg_isready`) và `kafka-init` đã chạy xong (`service_completed_successfully`) thì API, worker mới chạy; API healthy thì Nginx mới chạy. Image `aspnet` không có `curl` nên healthcheck của API dùng `bash` mở kết nối TCP `/dev/tcp/127.0.0.1/8080` và gửi `GET /health`.

## Lệnh đã dùng

| Việc | Lệnh |
|---|---|
| Build image API | `docker compose build api1` (hoặc `docker build -t eduhub-api .`) |
| Dựng và chạy cả hệ thống | `docker compose up -d --build` |
| Xem trạng thái | `docker compose ps` |
| Xem log một service | `docker compose logs -f worker` (hoặc `api1`, `nginx`, …) |
| Vào psql trong container | `docker compose exec postgres psql -U eduhub eduhub` |
| Dừng, giữ dữ liệu | `docker compose down` |
| Dừng, xoá cả volume | `docker compose down -v` |

Kết quả `docker compose ps` sau khi `up`:

```text
SERVICE      STATE     STATUS
api1         running   Up 6 seconds (healthy)
api2         running   Up 6 seconds (healthy)
kafka        running   Up 15 seconds (healthy)
kafka-init   exited    Exited (0) 7 seconds ago
nginx        running   Up Less than a second
postgres     running   Up 14 seconds (healthy)
worker       running   Up 6 seconds
```

## Chứng minh dữ liệu còn sau `down` / `up`

Dán lệnh và kết quả: tạo một đăng ký → `docker compose down` → `docker compose up -d` → đọc lại vẫn thấy.

```text
$ curl -i -X POST http://localhost:8080/api/v1/courses/4/registrations -H "Content-Type: application/json" -d '{"memberId": 4}'
HTTP/1.1 201 Created
Location: /api/v1/registrations/11
{"id":11,"memberId":4,"courseId":4,"status":"pending"}

$ docker compose down
Container eduhub-bt04-worker-1 Removed
Container eduhub-bt04-nginx-1 Removed
Container eduhub-bt04-api2-1 Removed
Container eduhub-bt04-api1-1 Removed
Container eduhub-bt04-kafka-init-1 Removed
Container eduhub-bt04-postgres-1 Removed
Container eduhub-bt04-kafka-1 Removed
Network eduhub-bt04_default Removed

$ docker volume ls --filter name=eduhub-bt04
DRIVER    VOLUME NAME
local     eduhub-bt04_kafkadata
local     eduhub-bt04_pgdata

$ docker compose up -d
Container eduhub-bt04-api1-1 Healthy
Container eduhub-bt04-api2-1 Healthy
...

$ curl http://localhost:8080/api/v1/courses/4/registrations
[{"id":8,"memberId":5,"memberName":"Huỳnh Quốc Bảo","courseId":4,"status":"pending"},
 {"id":11,"memberId":4,"memberName":"Phạm Thị Thu Hà","courseId":4,"status":"pending"}]
```

Giải thích ngắn vì sao dữ liệu còn, và khi nào thì mất:

`docker compose down` chỉ xoá **container** và **network**; dữ liệu PostgreSQL nằm trong **named volume** `eduhub-bt04_pgdata` (gắn vào `/var/lib/postgresql`), volume này nằm ngoài vòng đời container nên vẫn còn (thấy trong `docker volume ls`). Khi `up` lại, container `postgres` mới gắn vào đúng volume cũ nên phiếu id 11 vẫn còn; vì volume không trống nên các tệp `sql/` **không** chạy lại (không bị nạp seed lần hai). Dữ liệu chỉ mất khi xoá volume: `docker compose down -v`, `docker volume rm eduhub-bt04_pgdata`, hoặc nếu không khai báo volume (dữ liệu nằm trong lớp ghi của container, mất khi container bị xoá).
