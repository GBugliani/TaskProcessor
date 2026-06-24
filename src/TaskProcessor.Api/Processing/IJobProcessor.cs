namespace JobProcessor.Api.Processing;

public interface IJobProcessor
{
    Task<JobProcessingResult> ProcessAsync(string jobId, CancellationToken cancellationToken);
}
