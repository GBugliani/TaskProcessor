using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace JobProcessor.Api.Domain;

public sealed class JobDocument
{
    [BsonId]
    public string Id { get; init; } = Guid.NewGuid().ToString("D");

    [BsonElement("type")]
    public string Type { get; set; } = string.Empty;

    [BsonElement("data")]
    public BsonDocument Data { get; set; } = [];

    [BsonElement("status")]
    [BsonRepresentation(BsonType.String)]
    public JobStatus Status { get; set; } = JobStatus.Pendente;

    [BsonElement("attempts")]
    public int Attempts { get; set; }

    [BsonElement("maxAttempts")]
    public int MaxAttempts { get; set; }

    [BsonElement("lastError")]
    public string? LastError { get; set; }

    [BsonElement("createdAtUtc")]
    public DateTime CreatedAtUtc { get; init; }

    [BsonElement("startedAtUtc")]
    public DateTime? StartedAtUtc { get; set; }

    [BsonElement("completedAtUtc")]
    public DateTime? CompletedAtUtc { get; set; }

    [BsonElement("updatedAtUtc")]
    public DateTime UpdatedAtUtc { get; set; }

    public static JobDocument Create(string type, BsonDocument data, int maxAttempts)
    {
        var now = DateTime.UtcNow;

        return new JobDocument
        {
            Type = type,
            Data = data,
            MaxAttempts = maxAttempts,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }
}
