using System.Text.Json;
using Confluent.Kafka;
using Npgsql;

namespace EduHub.EmailWorker;

/// <summary>
/// Consumes registration-created and "sends" the confirmation email (writes a log line).
/// Delivery is at-least-once, so the handler must be idempotent.
/// </summary>
public sealed class EmailWorker(IConfiguration config, NpgsqlDataSource db, ILogger<EmailWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Consume() blocks the thread; leave the host startup path first.
        await Task.Yield();

        var topic = config["Kafka:Topic"] ?? "registration-created";
        var cfg = new ConsumerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            GroupId = config["Kafka:GroupId"] ?? "email-service",
            // TODO(bt04-3.3): EnableAutoCommit = false, AutoOffsetReset = AutoOffsetReset.Earliest
            EnableAutoCommit = false,                      // tự commit SAU khi xử lý xong
            AutoOffsetReset = AutoOffsetReset.Earliest,     // group mới: đọc từ đầu topic, không bỏ sót
        };

        // TODO(bt04-3.3):
        //   1. Build an IConsumer<string, string>, Subscribe(config["Kafka:Topic"]).
        //   2. Loop until stoppingToken is cancelled: var r = consumer.Consume(stoppingToken);
        //      deserialize r.Message.Value into RegistrationCreated (JsonSerializerOptions.Web),
        //      await HandleAsync(evt, ...), then consumer.Commit(r)  (commit AFTER processing).
        //   3. Catch OperationCanceledException (normal shutdown); finally consumer.Close().
        using var consumer = new ConsumerBuilder<string, string>(cfg).Build();
        consumer.Subscribe(topic);
        log.LogInformation("Email worker started: topic {Topic}, group {GroupId}", topic, cfg.GroupId);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var r = consumer.Consume(stoppingToken);

                RegistrationCreated? evt;
                try
                {
                    evt = JsonSerializer.Deserialize<RegistrationCreated>(r.Message.Value, JsonSerializerOptions.Web);
                }
                catch (JsonException ex)
                {
                    // Tin hỏng thì xử lý lại bao nhiêu lần cũng hỏng: ghi log rồi bỏ qua (vẫn commit)
                    log.LogError(ex, "Invalid message at {Offset}, skipped", r.TopicPartitionOffset);
                    consumer.Commit(r);
                    continue;
                }

                if (evt is null)
                {
                    consumer.Commit(r);
                    continue;
                }

                try
                {
                    await HandleAsync(evt, stoppingToken);
                    consumer.Commit(r);                     // commit SAU khi xử lý thành công
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Lỗi tạm thời (ví dụ CSDL chưa sẵn sàng): không commit, đọc lại đúng tin này sau 2 giây
                    log.LogError(ex, "Handling registration {Id} failed, retrying", evt.RegistrationId);
                    consumer.Seek(r.TopicPartitionOffset);
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown (docker stop / Ctrl+C).
        }
        finally
        {
            consumer.Close();                               // rời group gọn gàng để rebalance nhanh
        }
    }

    // TODO(bt04-3.3): make this idempotent: if evt.RegistrationId was already handled, log
    //   "Bỏ qua sự kiện trùng: registrationId=..." and return. Remember handled ids in PostgreSQL
    //   (table email_log, INSERT ... ON CONFLICT DO NOTHING) or, at least, in a HashSet<int>.
    /// <summary>
    /// Idempotent: email_log.registration_id là khoá chính, INSERT ... ON CONFLICT DO NOTHING
    /// chỉ thêm được 1 lần cho mỗi registrationId. Gửi email và ghi log nằm trong một transaction:
    /// nếu "gửi" lỗi thì rollback, lần sau xử lý lại.
    /// </summary>
    private async Task HandleAsync(RegistrationCreated evt, CancellationToken ct)
    {
        await using var conn = await Database.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using var cmd = new NpgsqlCommand("""
            INSERT INTO email_log (registration_id, email)
            VALUES (@id, @email)
            ON CONFLICT (registration_id) DO NOTHING
            """, conn, tx);
        cmd.Parameters.AddWithValue("id", evt.RegistrationId);
        cmd.Parameters.AddWithValue("email", evt.MemberEmail);

        if (await cmd.ExecuteNonQueryAsync(ct) == 0)
        {
            log.LogInformation("Bỏ qua sự kiện trùng: registrationId={RegistrationId} (đã gửi email trước đó)",
                evt.RegistrationId);
            await tx.RollbackAsync(ct);
            return;
        }

        // "Gửi" email: bài tập chỉ ghi một dòng log
        log.LogInformation("Gửi email xác nhận: registrationId={RegistrationId} tới {Email}, khoá \"{CourseTitle}\"",
            evt.RegistrationId, evt.MemberEmail, evt.CourseTitle);

        await tx.CommitAsync(ct);
    }

    // Use this data source in HandleAsync for the email_log table (it also keeps the constructor
    // parameter "read", so the skeleton builds without warning CS9113).
    private NpgsqlDataSource Database => db;
}
