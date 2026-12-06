# IN4533 - Bài tập 04: EduHub mini (Docker, Nginx, Kafka)

- **Họ và tên:** Lê Thị Huỳnh Như
- **MSSV:** 0024418977
- **Học phần:** Lập trình Back End (IN4533)

Bài này em lấy API EduHub mini (đăng ký khoá học) đóng gói bằng Docker, chạy 2 bản API sau Nginx để chia tải, và thêm Kafka: mỗi khi có đăng ký mới thì API gửi một sự kiện, worker nhận sự kiện đó và "gửi email xác nhận" (ghi log).

```
trình duyệt / curl
      │  :8080
      ▼
   nginx ──── /           → public/index.html (trang tĩnh)
      │  /api/ (round robin)
      ├──► api1 ─┐
      └──► api2 ─┴──► postgres
                 └──► kafka (topic registration-created) ──► worker ──► postgres (email_log)
```

## Cấu trúc thư mục

```
Dockerfile               image API (multi-stage: sdk -> aspnet)
worker/Dockerfile        image worker (multi-stage: sdk -> runtime)
.dockerignore            bỏ bin/, obj/, .git, .env khỏi build context
compose.yaml             postgres, api1, api2, nginx, kafka, kafka-init, worker
.env.example             mẫu biến môi trường (DB_PASSWORD, WEB_PORT)
nginx/eduhub.conf        reverse proxy /api/, upstream 2 API, trang tĩnh
public/index.html        trang tĩnh (có sẵn)
sql/                     01-schema, 02-seed, 03-email-log (bảng cho worker)
src/                     API: Program.cs, Messaging/RegistrationEventPublisher.cs (Kafka producer)
worker/                  EduHub.EmailWorker (Kafka consumer)
docs/docker.md           Phần 1
docs/webserver.md        Phần 2
docs/architecture.md     Phần 4
scripts/smoke.sh         script tự kiểm tra
```

## 1. Cách em cài đặt

- **Docker Desktop** trên Windows (Docker Engine 29.8.2, Docker Compose v5.6.0). Toàn bộ hệ thống chạy trong Docker, không cần cài PostgreSQL hay Kafka ngoài máy.
- **.NET SDK 10** chỉ cần nếu muốn build thử ngoài Docker (`dotnet build` trong `src/` và `worker/`).

Lưu ý: máy em đã có PostgreSQL 18 cài sẵn ở cổng 5432, nên em **không** publish cổng của container `postgres` ra ngoài (đúng như gợi ý của khung bài). Cổng duy nhất mở ra ngoài là `8080` của Nginx.

## 2. Cách chạy

Mở Docker Desktop trước, đợi chạy xong. Sau đó mở PowerShell:

```powershell
cd D:\BackEnd\IN453301-LapTrinhBackEnd\IN4533-BT04-0024418977
Copy-Item .env.example .env      # rồi mở .env đổi DB_PASSWORD
docker compose up -d --build
docker compose ps
```

Lần đầu phải tải image (.NET SDK hơn 1 GB, Kafka, PostgreSQL, Nginx) nên khá lâu. Lần đầu em còn bị lỗi mạng khi tải image `aspnet:10.0` (`short read: unexpected EOF`), chạy lại `docker compose up -d --build` là được.

Khi `api1`, `api2`, `postgres`, `kafka` đều `(healthy)` và `kafka-init` là `Exited (0)` thì mở trình duyệt vào **http://localhost:8080**, bấm nút "Xem đăng ký của khoá học 1" và bấm vài lần sẽ thấy "Bản API trả lời" đổi giữa `api1` và `api2`.

Gọi thử bằng curl:

```powershell
curl.exe -i http://localhost:8080/api/v1/courses/1/registrations
curl.exe -i -X POST http://localhost:8080/api/v1/courses/3/registrations -H "Content-Type: application/json" -d '{\"memberId\": 5}'
docker compose logs worker
```

Chạy script tự kiểm tra (trong Git Bash):

```bash
MSYS_NO_PATHCONV=1 bash scripts/smoke.sh
```

Trên Windows phải thêm `MSYS_NO_PATHCONV=1`, vì Git Bash tự đổi đường dẫn `/opt/kafka/bin/...` thành `C:/Program Files/Git/opt/...` nên lệnh gửi lại sự kiện trùng trong script bị lỗi (em bị 11/12 lần đầu vì chỗ này). Có biến đó thì kết quả là:

```text
== Phần 2: Nginx
PASS  static page / -> 200
PASS  static page is public/index.html
PASS  GET /api/v1/courses/1/registrations -> 200
PASS  GET missing course -> 404 (from the API)
PASS  /health is not exposed through Nginx
      X-Instance seen: api1 api2
PASS  round robin: at least 2 distinct X-Instance values
      whoami: {"instance":"api1","remoteIp":"172.19.0.1","scheme":"http"}   (nginx container ip: 172.19.0.7)
PASS  API sees the client IP (X-Forwarded-For), not Nginx's IP
PASS  forged X-Forwarded-For from the client is ignored
== Phần 3: Kafka
PASS  POST registration -> 201 (id=10)
PASS  worker log: Gửi email xác nhận registrationId=10
PASS  duplicate event is skipped (idempotent)
PASS  exactly one email for registrationId=10 (got 1)

Result: 12 passed, 0 failed
```

Tắt: `docker compose down` (giữ dữ liệu) hoặc `docker compose down -v` (xoá cả dữ liệu, lần sau nạp lại `sql/` từ đầu).

## 3. Kết quả từng phần

- **Phần 1 — Docker**: xem [docs/docker.md](docs/docker.md) (Dockerfile multi-stage, healthcheck, thứ tự khởi động, dữ liệu còn sau `down`/`up`).
- **Phần 2 — Web server**: xem [docs/webserver.md](docs/webserver.md) (reverse proxy, `X-Forwarded-For`, chia tải `api1`/`api2`, trang tĩnh, IIS).
- **Phần 4 — Kiến trúc**: xem [docs/architecture.md](docs/architecture.md) (sơ đồ lớp, Command/Query, Aggregate).

### Phần 3 — Kafka

- `kafka-init` tạo topic `registration-created` với 3 partition. Em tắt tự tạo topic (`KAFKA_AUTO_CREATE_TOPICS_ENABLE=false`) để topic phải được tạo đúng cấu hình.
- **Producer (API)**: sau khi `INSERT` đăng ký thành công thì gửi sự kiện `RegistrationCreated` dạng JSON, key là `memberId` (cùng thành viên vào cùng partition nên giữ đúng thứ tự). `Acks = All`, `MessageTimeoutMs = 5000`. Producer là singleton, khi tắt thì `Flush` rồi `Dispose`.
- **Consumer (worker)**: group `email-service`, `EnableAutoCommit = false`, chỉ `Commit` **sau khi** xử lý xong. Nếu worker chết giữa chừng thì tin chưa commit sẽ được đọc lại (at-least-once).
- **Idempotent**: vì một tin có thể đến nhiều lần, worker ghi `registration_id` vào bảng `email_log` (khoá chính) bằng `INSERT ... ON CONFLICT DO NOTHING`. Nếu không thêm được dòng nào là đã gửi rồi, nên bỏ qua.

Log worker (sự kiện id 10 bị gửi lại lần 2 bằng tay thì bị bỏ qua):

```text
Email worker started: topic registration-created, group email-service
Gửi email xác nhận: registrationId=8 tới sv5@dthu.edu.vn, khoá "Phát triển phần mềm hướng đối tượng"
Gửi email xác nhận: registrationId=10 tới sv5@dthu.edu.vn, khoá "Lập trình Back End"
Bỏ qua sự kiện trùng: registrationId=10 (đã gửi email trước đó)
```

```text
$ docker compose exec kafka /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server kafka:9092 --describe --group email-service
GROUP           TOPIC                PARTITION  CURRENT-OFFSET  LOG-END-OFFSET  LAG
email-service   registration-created 0          1               1               0
email-service   registration-created 1          2               2               0
email-service   registration-created 2          -               0               -
```

`LAG = 0` nghĩa là worker đã xử lý hết tin.

**Khi Kafka bị tắt** (`docker compose stop kafka`): đăng ký vẫn thành công (`201`), chỉ chậm khoảng 6 giây vì producer chờ hết `MessageTimeoutMs`; API ghi lỗi `Could not publish RegistrationCreated for registration 12 ... Local: Message timed out`. Nhưng sự kiện của phiếu 12 bị mất nên phiếu đó không có email. Muốn không mất thì phải dùng Outbox pattern (ghi sự kiện vào một bảng trong cùng transaction với `INSERT`, rồi có tiến trình khác đọc bảng đó gửi lên Kafka). Bài này em chưa làm phần đó.

## 4. Ghi chú

- `.env` (chứa mật khẩu thật) đã nằm trong `.gitignore` và `.dockerignore`, không đưa lên GitHub và không nằm trong image.
- Sửa file trong `sql/` thì phải `docker compose down -v` rồi `up` lại, vì PostgreSQL chỉ chạy các file này khi volume còn trống.
