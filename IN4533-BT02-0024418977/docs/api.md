# Thiết kế REST API — EduHub mini (`registrations`)

## 1. Bảng thiết kế Endpoint (Mục 2.1)

Quy ước thiết kế:
- Tài nguyên sử dụng danh từ số nhiều (`courses`, `registrations`), **không chứa động từ** trong URI.
- Phiên bản API nằm trên đường dẫn `/api/v1`.
- Định dạng trao đổi dữ liệu: `application/json`; định dạng lỗi tuân theo **Problem Details (RFC 9457)** với `Content-Type: application/problem+json`.

| Chức năng | Method | URI | Mã thành công | Các mã lỗi có thể gặp | Ghi chú |
| :--- | :--- | :--- | :--- | :--- | :--- |
| Xem danh sách đăng ký của một khoá học | `GET` | `/api/v1/courses/{courseId}/registrations` | `200 OK` | `400 Bad Request` (`courseId` không hợp lệ)<br>`404 Not Found` (không tìm thấy khoá học)<br>`500 Internal Server Error` | Trả về mảng các phiếu đăng ký thuộc khoá học `courseId` (có thể là mảng rỗng `[]` nếu khoá học tồn tại nhưng chưa có đăng ký). |
| Tạo đăng ký | `POST` | `/api/v1/courses/{courseId}/registrations` | `201 Created` | `400 Bad Request` (`memberId` thiếu hoặc không hợp lệ)<br>`404 Not Found` (khoá học hoặc thành viên không tồn tại)<br>`409 Conflict` (thành viên đã đăng ký khoá học này hoặc khoá học đã đủ sĩ số)<br>`500 Internal Server Error` | Trả về header `Location` trỏ tới tài nguyên vừa tạo và trạng thái mặc định `pending`. |
| Xác nhận đăng ký | `PATCH` | `/api/v1/registrations/{registrationId}` | `200 OK` | `400 Bad Request` (trạng thái yêu cầu không hợp lệ)<br>`404 Not Found` (không tìm thấy phiếu đăng ký)<br>`409 Conflict` (phiếu đã `cancelled` hoặc đã `confirmed`, hoặc khoá học đã đạt giới hạn `capacity`)<br>`500 Internal Server Error` | Body gửi lên `{ "status": "confirmed" }` để cập nhật một phần tài nguyên phiếu đăng ký sang trạng thái xác nhận. |
| Huỷ đăng ký | `DELETE` | `/api/v1/registrations/{registrationId}` | `204 No Content` | `400 Bad Request` (`registrationId` không hợp lệ)<br>`404 Not Found` (không tìm thấy phiếu đăng ký)<br>`409 Conflict` (phiếu đăng ký đã ở trạng thái `cancelled` trước đó)<br>`500 Internal Server Error` | Thực hiện huỷ mềm (chuyển `status` thành `cancelled` để lưu vết lịch sử đăng ký). |

---

## 2. Request & Response mẫu cho chức năng Tạo đăng ký (Mục 2.2)

### 2.1. Request

```http
POST /api/v1/courses/2/registrations HTTP/1.1
Host: localhost:5000
Content-Type: application/json

{
  "memberId": 3
}
```

### 2.2. Response thành công (`201 Created`)

```http
HTTP/1.1 201 Created
Content-Type: application/json; charset=utf-8
Location: /api/v1/registrations/7

{
  "id": 7,
  "memberId": 3,
  "courseId": 2,
  "status": "pending"
}
```

### 2.3. Response lỗi trùng đăng ký theo chuẩn Problem Details — RFC 9457 (`409 Conflict`)

Khi thành viên `3` gửi lại yêu cầu đăng ký vào khoá học `2` (đã tồn tại cặp `(member_id, course_id)` trong bảng `registrations`):

```http
HTTP/1.1 409 Conflict
Content-Type: application/problem+json; charset=utf-8

{
  "type": "https://eduhub.local/errors/duplicate-registration",
  "title": "Duplicate registration",
  "status": 409,
  "detail": "Member 3 is already registered for course 2.",
  "instance": "/api/v1/courses/2/registrations"
}
```
