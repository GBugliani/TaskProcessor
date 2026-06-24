namespace JobProcessor.Api.Infrastructure;

public interface IJobQueue
{
    Task EnqueueAsync(string jobId, CancellationToken cancellationToken);
}
