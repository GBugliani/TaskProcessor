using System.Text.Json;
using JobProcessor.Api.Infrastructure;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace JobProcessor.Api.Processing;

public sealed class RabbitMqJobWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqConnection _connection;
    private readonly RabbitMqOptions _rabbitMqOptions;
    private readonly JobProcessingOptions _processingOptions;
    private readonly ILogger<RabbitMqJobWorker> _logger;

    public RabbitMqJobWorker(
        IServiceScopeFactory scopeFactory,
        RabbitMqConnection connection,
        IOptions<RabbitMqOptions> rabbitMqOptions,
        IOptions<JobProcessingOptions> processingOptions,
        ILogger<RabbitMqJobWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _connection = connection;
        _rabbitMqOptions = rabbitMqOptions.Value;
        _processingOptions = processingOptions.Value;
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerCount = Math.Max(1, _processingOptions.WorkerCount);
        var workers = Enumerable
            .Range(1, workerCount)
            .Select(workerId => Task.Run(() => ConsumeAsync(workerId, stoppingToken), stoppingToken));

        return Task.WhenAll(workers);
    }

    private async Task ConsumeAsync(int workerId, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await StartConsumerAsync(workerId, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Worker {WorkerId} could not consume jobs. Retrying in {DelaySeconds} second(s).",
                    workerId,
                    _processingOptions.ConnectionRetryDelaySeconds);

                await Task.Delay(
                    TimeSpan.FromSeconds(Math.Max(1, _processingOptions.ConnectionRetryDelaySeconds)),
                    cancellationToken);
            }
        }
    }

    private async Task StartConsumerAsync(int workerId, CancellationToken cancellationToken)
    {
        using var channel = _connection.CreateChannel();
        RabbitMqJobQueue.DeclareQueue(channel, _rabbitMqOptions);
        channel.BasicQos(
            prefetchSize: 0,
            prefetchCount: Math.Max((ushort)1, _processingOptions.PrefetchCount),
            global: false);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.Received += (_, delivery) => HandleDeliveryAsync(channel, workerId, delivery, cancellationToken);

        var consumerTag = channel.BasicConsume(
            queue: _rabbitMqOptions.QueueName,
            autoAck: false,
            consumer: consumer);

        _logger.LogInformation(
            "Worker {WorkerId} is consuming queue {QueueName}.",
            workerId,
            _rabbitMqOptions.QueueName);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        finally
        {
            TryCancel(channel, consumerTag);
        }
    }

    private async Task HandleDeliveryAsync(
        IModel channel,
        int workerId,
        BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        try
        {
            var message = JsonSerializer.Deserialize<JobMessage>(delivery.Body.Span);
            if (message is null || string.IsNullOrWhiteSpace(message.JobId))
            {
                _logger.LogWarning("Worker {WorkerId} received an invalid queue message.", workerId);
                TryAck(channel, delivery.DeliveryTag);
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IJobProcessor>();
            var result = await processor.ProcessAsync(message.JobId, cancellationToken);

            if (result.ShouldRetry)
            {
                var retryDelay = TimeSpan.FromSeconds(Math.Max(0, _processingOptions.RetryDelaySeconds));
                if (retryDelay > TimeSpan.Zero)
                {
                    await Task.Delay(retryDelay, cancellationToken);
                }

                var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
                await queue.EnqueueAsync(message.JobId, cancellationToken);
            }

            TryAck(channel, delivery.DeliveryTag);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TryNack(channel, delivery.DeliveryTag, requeue: true);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Worker {WorkerId} failed to handle a queue delivery. The message will be requeued.",
                workerId);

            TryNack(channel, delivery.DeliveryTag, requeue: true);
        }
    }

    private static void TryAck(IModel channel, ulong deliveryTag)
    {
        lock (channel)
        {
            if (channel.IsOpen)
            {
                channel.BasicAck(deliveryTag, multiple: false);
            }
        }
    }

    private static void TryNack(IModel channel, ulong deliveryTag, bool requeue)
    {
        lock (channel)
        {
            if (channel.IsOpen)
            {
                channel.BasicNack(deliveryTag, multiple: false, requeue);
            }
        }
    }

    private static void TryCancel(IModel channel, string consumerTag)
    {
        lock (channel)
        {
            if (channel.IsOpen)
            {
                channel.BasicCancel(consumerTag);
            }
        }
    }
}
