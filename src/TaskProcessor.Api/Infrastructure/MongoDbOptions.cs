namespace JobProcessor.Api.Infrastructure;

public sealed class MongoDbOptions
{
    public const string SectionName = "MongoDb";

    public string ConnectionString { get; set; } = "mongodb://localhost:27017";
    public string DatabaseName { get; set; } = "job_processor";
    public string JobsCollectionName { get; set; } = "jobs";
}
