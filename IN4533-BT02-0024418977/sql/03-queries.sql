-- sql/03-queries.sql
-- Ba truy vấn kiểm tra dữ liệu EduHub mini

-- (a) Họ tên thành viên và tên khoá học của các phiếu đăng ký ở trạng thái confirmed, sắp xếp theo họ tên
SELECT m.full_name, c.title
FROM registrations r
JOIN members m ON m.id = r.member_id
JOIN courses c ON c.id = r.course_id
WHERE r.status = 'confirmed'
ORDER BY m.full_name ASC, c.title ASC;

-- (b) Số phiếu đăng ký của từng khoá học, kể cả khoá học chưa có phiếu nào
-- Dùng LEFT JOIN thay vì INNER JOIN để giữ lại tất cả các dòng của bảng courses bên trái ngay cả khi không có bản ghi khớp ở registrations (COUNT(r.id) sẽ trả về 0, tránh dùng COUNT(*) vì COUNT(*) sẽ đếm thành 1).
SELECT c.id, c.title, COUNT(r.id) AS so_dang_ky
FROM courses c
LEFT JOIN registrations r ON r.course_id = c.id
GROUP BY c.id, c.title
ORDER BY c.id ASC;

-- (c) Các thành viên chưa đăng ký khoá học nào
SELECT m.id, m.full_name, m.email
FROM members m
LEFT JOIN registrations r ON r.member_id = m.id
WHERE r.id IS NULL
ORDER BY m.id ASC;
