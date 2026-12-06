-- sql/03-email-log.sql
-- TODO(bt04-3.3) (optional): a table that remembers which registrationId already got an email,
--   e.g. email_log (registration_id INT PRIMARY KEY, sent_at TIMESTAMPTZ DEFAULT now()).
--   The postgres image runs this file only on an EMPTY volume: after editing it, run docker compose down -v.

-- Bảng ghi nhớ registrationId nào đã được gửi email, để worker xử lý idempotent
-- (Kafka giao "ít nhất một lần" nên cùng một sự kiện có thể đến nhiều lần).
CREATE TABLE email_log (
  registration_id INT PRIMARY KEY,
  email           VARCHAR(150) NOT NULL,
  sent_at         TIMESTAMPTZ  NOT NULL DEFAULT now()
);
