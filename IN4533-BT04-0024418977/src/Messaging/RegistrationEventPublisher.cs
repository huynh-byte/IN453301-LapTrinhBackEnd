using System.Text.Json;
using Confluent.Kafka;

namespace EduHub.MiniApi.Messaging;

/// <summary>Event published after a registration has been saved (topic registration-created).</summary>
public record RegistrationCreated(
    int RegistrationId, int MemberId, string MemberEmail, int CourseId, string CourseTitle, DateTimeOffset OccurredAt);

public interface IRegistrationEventPublisher
{
    Task PublishAsync(RegistrationCreated evt, CancellationToken ct = default);
}

/// <summary>Kafka producer wrapper; register it as a singleton (one producer per process).</summary>
public sealed class KafkaRegistrationEventPublisher : IRegistrationEventPublisher, IDisposable
{
    private readonly string _topic;
    private readonly ILogger<KafkaRegistrationEventPublisher> _log;
    private readonly IProducer<string, string> _producer;

    public KafkaRegistrationEventPublisher(IConfiguration config, ILogger<KafkaRegistrationEventPublisher> log)
    {
        _log = log;
        _topic = config["Kafka:Topic"] ?? "registration-created";
        // TODO(bt04-3.2): build an IProducer<string, string> from a ProducerConfig:
        //   BootstrapServers = config["Kafka:BootstrapServers"], Acks = Acks.All,
        //   MessageTimeoutMs = 5000 (fail after 5 s instead of hanging when Kafka is down).
        var producerConfig = new ProducerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            Acks = Acks.All,                 // chờ broker ghi xong mới coi là gửi thành công
            MessageTimeoutMs = 5000,         // Kafka sập thì báo lỗi sau 5 giây, không treo request
            EnableIdempotence = true,        // producer tự gửi lại mà không tạo bản trùng trong topic
        };
        _producer = new ProducerBuilder<string, string>(producerConfig).Build();
    }

    public async Task PublishAsync(RegistrationCreated evt, CancellationToken ct = default)
    {
        // TODO(bt04-3.2): ProduceAsync(_topic, new Message<string, string> { Key = ..., Value = json }, ct)
        //   Key: evt.MemberId.ToString() (same member -> same partition -> order kept).
        //   Value: JsonSerializer.Serialize(evt, JsonSerializerOptions.Web).
        var message = new Message<string, string>
        {
            Key = evt.MemberId.ToString(),   // cùng thành viên -> cùng partition -> giữ thứ tự
            Value = JsonSerializer.Serialize(evt, JsonSerializerOptions.Web),
        };

        var result = await _producer.ProduceAsync(_topic, message, ct);
        _log.LogInformation("Published registration {Id} to {TopicPartitionOffset}",
            evt.RegistrationId, result.TopicPartitionOffset);
    }

    public void Dispose()
    {
        // TODO(bt04-3.2): Flush the producer (deliver buffered messages), then Dispose it.
        _producer.Flush(TimeSpan.FromSeconds(5));
        _producer.Dispose();
    }
}
