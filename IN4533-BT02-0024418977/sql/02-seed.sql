-- sql/02-seed.sql
-- Dữ liệu mẫu: tối thiểu 4 thành viên, 3 khoá học và 6 phiếu đăng ký
-- Đảm bảo đủ 3 trạng thái (pending, confirmed, cancelled) và có thành viên chưa đăng ký khoá nào

INSERT INTO members (full_name, email) VALUES
    ('Nguyễn Văn An', 'an.nguyen@example.com'),
    ('Trần Thị Bình', 'binh.tran@example.com'),
    ('Lê Hoàng Cường', 'cuong.le@example.com'),
    ('Phạm Minh Dung', 'dung.pham@example.com'),
    ('Võ Thị Hoa', 'hoa.vo@example.com');

INSERT INTO courses (title, capacity) VALUES
    ('Lập trình Web với ASP.NET Core', 30),
    ('Cơ sở dữ liệu PostgreSQL thực chiến', 25),
    ('Thiết kế RESTful API chuẩn mực', 20),
    ('Kiến trúc Microservices cơ bản', 15);

-- Lưu ý: Thành viên 3 (Lê Hoàng Cường) chưa đăng ký khoá 2 để phục vụ kiểm thử POST tạo đăng ký mới.
-- Thành viên 5 (Võ Thị Hoa) chưa đăng ký khoá học nào.
-- Khoá học 4 (Kiến trúc Microservices cơ bản) chưa có phiếu đăng ký nào.
INSERT INTO registrations (member_id, course_id, status) VALUES
    (1, 1, 'confirmed'),
    (1, 2, 'pending'),
    (2, 1, 'confirmed'),
    (2, 3, 'cancelled'),
    (3, 1, 'confirmed'),
    (4, 2, 'pending');
