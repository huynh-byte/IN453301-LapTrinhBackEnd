# Kiểm thử API bằng `curl` (Mục 3.1)

Base URL mặc định khi chạy ứng dụng Minimal API: `http://localhost:5000`

> **Lưu ý khi chạy trên Windows PowerShell:** Trong PowerShell, `curl` là alias của `Invoke-WebRequest`. Để dùng `curl` chuẩn (cURL của Windows/Git Bash), hãy chạy `curl.exe` trên PowerShell hoặc chạy trực tiếp các lệnh bên dưới trong **Git Bash** / **Command Prompt (CMD)**.

---

## 1. Xem danh sách đăng ký của một khoá học (`GET`)

Lấy toàn bộ phiếu đăng ký của khoá học có `courseId = 2`:

```bash
curl -i http://localhost:5000/api/v1/courses/2/registrations
```

- **Mã trạng thái dự kiến:** `200 OK`

---

## 2. Tạo đăng ký mới (`POST`)

Thành viên có `memberId = 3` đăng ký vào khoá học `courseId = 2` (với dữ liệu seed ban đầu, thành viên 3 chưa đăng ký khoá 2):

```bash
curl -i -X POST http://localhost:5000/api/v1/courses/2/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": 3}'
```

- **Mã trạng thái dự kiến:** `201 Created` (trả về đối tượng có `"id": 7`, `"status": "pending"`).

### Kiểm thử trường hợp trùng đăng ký (gọi lại lần 2)

```bash
curl -i -X POST http://localhost:5000/api/v1/courses/2/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": 3}'
```

- **Mã trạng thái dự kiến:** `409 Conflict` (`Content-Type: application/problem+json`, theo định dạng RFC 9457).

---

## 3. Xác nhận đăng ký (`PATCH`)

Xác nhận phiếu đăng ký vừa tạo (`id = 7` hoặc một phiếu đang ở trạng thái `pending` như `id = 2`):

```bash
curl -i -X PATCH http://localhost:5000/api/v1/registrations/7 \
  -H "Content-Type: application/json" \
  -d '{"status": "confirmed"}'
```

- **Mã trạng thái dự kiến:** `200 OK` (trả về phiếu đăng ký với `"status": "confirmed"`).

---

## 4. Huỷ đăng ký (`DELETE`)

Huỷ phiếu đăng ký có `id = 7`:

```bash
curl -i -X DELETE http://localhost:5000/api/v1/registrations/7
```

- **Mã trạng thái dự kiến:** `204 No Content` (chuyển trạng thái phiếu trong CSDL thành `cancelled`).
