using JobProcessor.Api.Domain;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace JobProcessor.Api.Infrastructure;

public sealed class MongoJobRepository : IJobRepository
{
    private readonly IMongoCollection<JobDocument> _jobs;

    public MongoJobRepository(IOptions<MongoDbOptions> options)
    {
        var settings = options.Value;
        var client = new MongoClient(settings.ConnectionString);
        var database = client.GetDatabase(settings.DatabaseName);

        _jobs = database.GetCollection<JobDocument>(settings.JobsCollectionName);
        EnsureIndexes();
    }

    public Task CreateAsync(JobDocument job, CancellationToken cancellationToken) =>
        _jobs.InsertOneAsync(job, cancellationToken: cancellationToken);

    public async Task<JobDocument?> GetAsync(string id, CancellationToken cancellationToken) =>
        await _jobs.Find(job => job.Id == id).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyCollection<JobDocument>> ListAsync(
        JobStatus? status,
        int take,
        CancellationToken cancellationToken)
    {
        var filter = status is null
            ? Builders<JobDocument>.Filter.Empty
            : Builders<JobDocument>.Filter.Eq(job => job.Status, status.Value);

        return await _jobs
            .Find(filter)
            .SortByDescending(job => job.CreatedAtUtc)
            .Limit(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<JobDocument?> TryMarkProcessingAsync(string id, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var filter = Builders<JobDocument>.Filter.And(
            Builders<JobDocument>.Filter.Eq(job => job.Id, id),
            Builders<JobDocument>.Filter.Eq(job => job.Status, JobStatus.Pendente));

        var update = Builders<JobDocument>.Update
            .Set(job => job.Status, JobStatus.EmProcessamento)
            .Set(job => job.StartedAtUtc, now)
            .Set(job => job.UpdatedAtUtc, now);

        return await _jobs.FindOneAndUpdateAsync(
            filter,
            update,
            new FindOneAndUpdateOptions<JobDocument>
            {
                ReturnDocument = ReturnDocument.After
            },
            cancellationToken);
    }

    public Task MarkSucceededAsync(string id, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var update = Builders<JobDocument>.Update
            .Set(job => job.Status, JobStatus.Concluido)
            .Set(job => job.CompletedAtUtc, now)
            .Set(job => job.UpdatedAtUtc, now)
            .Set(job => job.LastError, null);

        return _jobs.UpdateOneAsync(
            job => job.Id == id,
            update,
            cancellationToken: cancellationToken);
    }

    public async Task<JobDocument?> RecordFailureAsync(
        string id,
        string error,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var filter = Builders<JobDocument>.Filter.And(
            Builders<JobDocument>.Filter.Eq(job => job.Id, id),
            Builders<JobDocument>.Filter.Eq(job => job.Status, JobStatus.EmProcessamento));

        var update = Builders<JobDocument>.Update
            .Inc(job => job.Attempts, 1)
            .Set(job => job.LastError, error)
            .Set(job => job.UpdatedAtUtc, now);

        var updated = await _jobs.FindOneAndUpdateAsync(
            filter,
            update,
            new FindOneAndUpdateOptions<JobDocument>
            {
                ReturnDocument = ReturnDocument.After
            },
            cancellationToken);

        if (updated is null)
        {
            return null;
        }

        var nextStatus = updated.Attempts >= updated.MaxAttempts
            ? JobStatus.Erro
            : JobStatus.Pendente;

        var finalUpdate = Builders<JobDocument>.Update
            .Set(job => job.Status, nextStatus)
            .Set(job => job.UpdatedAtUtc, now);

        if (nextStatus == JobStatus.Erro)
        {
            finalUpdate = finalUpdate.Set(job => job.CompletedAtUtc, now);
        }

        await _jobs.UpdateOneAsync(
            job => job.Id == id,
            finalUpdate,
            cancellationToken: cancellationToken);

        updated.Status = nextStatus;
        updated.UpdatedAtUtc = now;
        if (nextStatus == JobStatus.Erro)
        {
            updated.CompletedAtUtc = now;
        }

        return updated;
    }

    private void EnsureIndexes()
    {
        var indexes = new[]
        {
            new CreateIndexModel<JobDocument>(
                Builders<JobDocument>.IndexKeys.Ascending(job => job.Status).Descending(job => job.CreatedAtUtc)),
            new CreateIndexModel<JobDocument>(
                Builders<JobDocument>.IndexKeys.Ascending(job => job.Type))
        };

        _jobs.Indexes.CreateMany(indexes);
    }
}
