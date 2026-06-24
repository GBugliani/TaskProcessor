using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace JobProcessor.Api.Infrastructure;

public sealed class RabbitMqJobQueue : IJobQueue
{
    private readonly RabbitMqConnection _connection;
    private readonly RabbitMqOptions _options;

    public RabbitMqJobQueue(RabbitMqConnection connection, IOptions<RabbitMqOptions> options)
    {
        _connection = connection;
        _options = options.Value;
    }

    public Task EnqueueAsync(string jobId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var channel = _connection.CreateChannel();
        DeclareQueue(channel, _options);

        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = "application/json";

        var body = JsonSerializer.SerializeToUtf8Bytes(new JobMessage(jobId));

        channel.BasicPublish(
            exchange: string.Empty,
            routingKey: _options.QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body);

        return Task.CompletedTask;
    }

    public static void DeclareQueue(IModel channel, RabbitMqOptions options)
    {
        channel.QueueDeclare(
            queue: options.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);
    }
}
