using System.Text.Json;
using JobProcessor.Api.Domain;
using MongoDB.Bson;
using MongoDB.Bson.IO;

namespace JobProcessor.Api.Contracts;

public sealed record JobResponse(
    string Id,
    string Type,
    JsonElement Data,
    JobStatus Status,
    int Attempts,
    int MaxAttempts,
    string? LastError,
    DateTime CreatedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    DateTime UpdatedAtUtc)
{
    private static readonly JsonWriterSettings JsonWriterSettings = new()
    {
        OutputMode = JsonOutputMode.RelaxedExtendedJson
    };

    public static JobResponse From(JobDocument job)
    {
        using var data = JsonDocument.Parse(job.Data.ToJson(JsonWriterSettings));

        return new JobResponse(
            job.Id,
            job.Type,
            data.RootElement.Clone(),
            job.Status,
            job.Attempts,
            job.MaxAttempts,
            job.LastError,
            job.CreatedAtUtc,
            job.StartedAtUtc,
            job.CompletedAtUtc,
            job.UpdatedAtUtc);
    }
}
