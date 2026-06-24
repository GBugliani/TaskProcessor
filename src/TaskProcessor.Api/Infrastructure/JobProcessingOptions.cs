namespace JobProcessor.Api.Infrastructure;

public sealed class JobProcessingOptions
{
    public const string SectionName = "JobProcessing";

    public int WorkerCount { get; set; } = 2;
    public ushort PrefetchCount { get; set; } = 1;
    public int DefaultMaxAttempts { get; set; } = 3;
    public int MaxAllowedAttempts { get; set; } = 10;
    public int RetryDelaySeconds { get; set; } = 5;
    public int SimulatedWorkDelayMilliseconds { get; set; } = 250;
    public int ConnectionRetryDelaySeconds { get; set; } = 5;
}
