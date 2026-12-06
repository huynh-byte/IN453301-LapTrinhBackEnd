# Phần 4 — Kiến trúc

## Sơ đồ lớp

<!-- TODO(bt04-4): vẽ (ASCII, Mermaid hoặc ảnh) sơ đồ 3 lớp hoặc Clean Architecture cho EduHub mini,
     và chỉ ra mỗi đoạn code hiện có trong src/Program.cs thuộc lớp nào -->

Sơ đồ 3 lớp (Presentation → Business → Data) cho EduHub mini, cùng các thành phần hạ tầng của BT04:

```mermaid
flowchart TB
    client["Trình duyệt / curl"] --> nginx["Nginx :8080<br/>(reverse proxy, load balancer, file tĩnh)"]
    nginx -->|"/api/ (round robin)"| api1 & api2

    subgraph api["EduHub.MiniApi (api1, api2)"]
        direction TB
        P["Presentation<br/>endpoint Minimal API, kiểm tra input,<br/>Problem Details, middleware"]
        B["Business<br/>luật đăng ký: còn chỗ, không trùng,<br/>chuyển trạng thái hợp lệ"]
        D["Data<br/>NpgsqlDataSource, câu SQL có tham số"]
        M["Messaging<br/>KafkaRegistrationEventPublisher"]
        P --> B --> D
        B --> M
    end

    D --> pg[("PostgreSQL")]
    M --> kafka[["Kafka<br/>topic registration-created"]]
    kafka --> worker["EduHub.EmailWorker<br/>(consumer group email-service)"]
    worker --> pg
```

Hiện tại `src/Program.cs` gộp cả ba lớp trong một tệp (đúng kiểu Minimal API nhỏ). Mỗi đoạn code thuộc lớp:

| Đoạn code trong `src/Program.cs` | Lớp |
|---|---|
| `builder.Services.AddNpgsqlDataSource(...)`, `AddSingleton<IRegistrationEventPublisher, ...>`, `Configure<ForwardedHeadersOptions>` | Cấu hình / hạ tầng (composition root) |
| `UseForwardedHeaders`, `UseExceptionHandler`, middleware `X-Instance`, `MapGet("/health")`, `MapGet("/whoami")` | Presentation (pipeline HTTP) |
| Các `MapGet` / `MapPost` / `MapPatch`: đọc route + body, `Results.ValidationProblem` khi `memberId <= 0` hay `status` sai, trả `Results.Ok/Created`, hàm `NotFound`, `Conflict` (Problem Details) | Presentation |
| Kiểm tra khoá học / thành viên tồn tại, "khoá đã đầy" (`COUNT >= capacity`), bắt `UniqueViolation` → trùng đăng ký, "phiếu đã huỷ thì không đổi được" | Business (luật nghiệp vụ, hiện đang viết lẫn trong endpoint) |
| Các `NpgsqlCommand` (`SELECT`, `INSERT ... RETURNING`, `UPDATE`), `CourseExists`, `MemberExists`, `ExistsAsync` | Data |
| Gọi `events.PublishAsync(new RegistrationCreated(...))` sau khi lưu | Business ra lệnh, `Messaging/RegistrationEventPublisher.cs` là hạ tầng |
| Các `record` `CreateRegistrationRequest`, `UpdateStatusRequest`, `RegistrationDto`, `CreatedRegistrationDto` | DTO của Presentation |

Nếu tách theo Clean Architecture thì: `Domain` (entity `Registration`, luật trạng thái, `Course.HasSeat`), `Application` (use case `RegisterMember`, `ChangeRegistrationStatus`, interface `IRegistrationRepository`, `IRegistrationEventPublisher`), `Infrastructure` (Npgsql, Kafka) và `Api` (endpoint). Phụ thuộc chỉ đi vào trong: `Api → Application → Domain`, `Infrastructure` cài đặt interface của `Application`.

## Command và Query

| Endpoint | Command hay Query | Tên |
|---|---|---|
| `GET /api/v1/courses/{courseId}/registrations` | Query (chỉ đọc, không đổi dữ liệu) | `GetCourseRegistrationsQuery` |
| `POST /api/v1/courses/{courseId}/registrations` | Command (tạo đăng ký, phát sự kiện) | `RegisterMemberCommand` |
| `PATCH /api/v1/registrations/{id}` | Command (đổi trạng thái) | `ChangeRegistrationStatusCommand` |

Query có thể đọc trực tiếp bằng SQL/JOIN và trả DTO (có thể cache như BT03); Command phải đi qua luật nghiệp vụ và chỉ trả kết quả tối thiểu (id, trạng thái).

## Aggregate

<!-- TODO(bt04-4): nêu một Aggregate (Aggregate Root, entity con, aggregate khác chỉ tham chiếu bằng Id)
     và ít nhất hai luật nhất quán mà nó giữ -->

**Aggregate `Course`** (khoá học):

- **Aggregate Root:** `Course` (`id`, `title`, `capacity`). Mọi thay đổi về đăng ký của một khoá học đều đi qua `Course`.
- **Entity con:** `Registration` (`id`, `memberId`, `status`) — một phiếu đăng ký chỉ có ý nghĩa bên trong khoá học của nó.
- **Aggregate khác chỉ tham chiếu bằng Id:** `Member` là aggregate riêng (có vòng đời riêng: đổi email, họ tên…), nên `Registration` chỉ giữ `memberId`, không giữ cả đối tượng `Member`.

Các luật nhất quán mà `Course` giữ (luôn đúng sau mỗi thao tác):

1. **Không vượt sĩ số:** số phiếu chưa huỷ (`pending` + `confirmed`) ≤ `capacity`. Phiếu `cancelled` trả lại chỗ.
2. **Không đăng ký trùng:** trong một khoá học, mỗi `memberId` có tối đa một phiếu (ở CSDL là `UNIQUE (member_id, course_id)`).
3. **Chuyển trạng thái hợp lệ:** `pending → confirmed`, `pending → cancelled`, `confirmed → cancelled`; phiếu `cancelled` là trạng thái cuối, không đổi được nữa.

Gửi email **không** nằm trong aggregate: đó là phản ứng với sự kiện `RegistrationCreated`, chạy bất đồng bộ ở worker (nhất quán sau, eventual consistency), nên Kafka hoặc dịch vụ email sập không làm hỏng việc đăng ký.
