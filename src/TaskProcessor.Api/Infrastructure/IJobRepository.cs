using JobProcessor.Api.Domain;

namespace JobProcessor.Api.Infrastructure;

public interface IJobRepository
{
    Task CreateAsync(JobDocument job, CancellationToken cancellationToken);
    Task<JobDocument?> GetAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<JobDocument>> ListAsync(JobStatus? status, int take, CancellationToken cancellationToken);
    Task<JobDocument?> TryMarkProcessingAsync(string id, CancellationToken cancellationToken);
    Task MarkSucceededAsync(string id, CancellationToken cancellationToken);
    Task<JobDocument?> RecordFailureAsync(string id, string error, CancellationToken cancellationToken);
}
