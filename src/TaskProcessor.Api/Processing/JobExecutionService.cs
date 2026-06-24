using JobProcessor.Api.Domain;
using JobProcessor.Api.Infrastructure;

namespace JobProcessor.Api.Processing;

public sealed class JobExecutionService : IJobProcessor
{
    private readonly IJobRepository _repository;
    private readonly IJobHandler _handler;
    private readonly ILogger<JobExecutionService> _logger;

    public JobExecutionService(
        IJobRepository repository,
        IJobHandler handler,
        ILogger<JobExecutionService> logger)
    {
        _repository = repository;
        _handler = handler;
        _logger = logger;
    }

    public async Task<JobProcessingResult> ProcessAsync(string jobId, CancellationToken cancellationToken)
    {
        var job = await _repository.TryMarkProcessingAsync(jobId, cancellationToken);
        if (job is null)
        {
            _logger.LogDebug("Job {JobId} was already claimed or does not exist.", jobId);
            return JobProcessingResult.Done;
        }

        try
        {
            await _handler.HandleAsync(job, cancellationToken);
            await _repository.MarkSucceededAsync(job.Id, cancellationToken);

            _logger.LogInformation("Job {JobId} ({JobType}) completed.", job.Id, job.Type);
            return JobProcessingResult.Done;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var updated = await _repository.RecordFailureAsync(job.Id, exception.Message, cancellationToken);
            if (updated is null)
            {
                return JobProcessingResult.Done;
            }

            if (updated.Status == JobStatus.Erro)
            {
                _logger.LogError(
                    exception,
                    "Job {JobId} failed permanently after {Attempts} attempt(s).",
                    updated.Id,
                    updated.Attempts);

                return JobProcessingResult.Done;
            }

            _logger.LogWarning(
                exception,
                "Job {JobId} failed on attempt {Attempts}/{MaxAttempts}; it will be retried.",
                updated.Id,
                updated.Attempts,
                updated.MaxAttempts);

            return JobProcessingResult.Retry;
        }
    }
}
