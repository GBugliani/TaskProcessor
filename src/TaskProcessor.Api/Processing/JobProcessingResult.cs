namespace JobProcessor.Api.Processing;

public sealed record JobProcessingResult(bool ShouldRetry)
{
    public static JobProcessingResult Done { get; } = new(false);
    public static JobProcessingResult Retry { get; } = new(true);
}
