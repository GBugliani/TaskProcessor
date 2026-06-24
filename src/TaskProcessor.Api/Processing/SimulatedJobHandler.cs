using JobProcessor.Api.Domain;
using JobProcessor.Api.Infrastructure;
using Microsoft.Extensions.Options;
using MongoDB.Bson;

namespace JobProcessor.Api.Processing;

public sealed class SimulatedJobHandler : IJobHandler
{
    private readonly JobProcessingOptions _options;
    private readonly ILogger<SimulatedJobHandler> _logger;

    public SimulatedJobHandler(
        IOptions<JobProcessingOptions> options,
        ILogger<SimulatedJobHandler> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task HandleAsync(JobDocument job, CancellationToken cancellationToken)
    {
        var delayMilliseconds = GetInt32(
            job.Data,
            "delayMs",
            _options.SimulatedWorkDelayMilliseconds,
            min: 0,
            max: 30_000);

        if (delayMilliseconds > 0)
        {
            await Task.Delay(delayMilliseconds, cancellationToken);
        }

        if (GetBoolean(job.Data, "forceFail"))
        {
            throw new InvalidOperationException("The job payload requested a forced failure.");
        }

        var failUntilAttempt = GetInt32(job.Data, "failUntilAttempt", 0, min: 0, max: job.MaxAttempts);
        if (job.Attempts < failUntilAttempt)
        {
            throw new InvalidOperationException(
                $"The job is configured to fail until attempt {failUntilAttempt}.");
        }

        _logger.LogInformation(
            "Simulated processing for job {JobId} of type {JobType} finished.",
            job.Id,
            job.Type);
    }

    private static bool GetBoolean(BsonDocument data, string name)
    {
        return data.TryGetValue(name, out var value)
            && value.BsonType == BsonType.Boolean
            && value.AsBoolean;
    }

    private static int GetInt32(BsonDocument data, string name, int fallback, int min, int max)
    {
        if (!data.TryGetValue(name, out var value))
        {
            return fallback;
        }

        var parsed = value.BsonType switch
        {
            BsonType.Int32 => value.AsInt32,
            BsonType.Int64 => (int)Math.Clamp(value.AsInt64, int.MinValue, int.MaxValue),
            BsonType.Double => (int)value.AsDouble,
            _ => fallback
        };

        return Math.Clamp(parsed, min, max);
    }
}
