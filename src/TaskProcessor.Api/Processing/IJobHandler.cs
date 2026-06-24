using JobProcessor.Api.Domain;

namespace JobProcessor.Api.Processing;

public interface IJobHandler
{
    Task HandleAsync(JobDocument job, CancellationToken cancellationToken);
}
