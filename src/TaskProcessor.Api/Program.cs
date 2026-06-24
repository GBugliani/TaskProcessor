using System.Text.Json.Serialization;
using JobProcessor.Api.Contracts;
using JobProcessor.Api.Domain;
using JobProcessor.Api.Infrastructure;
using JobProcessor.Api.Processing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MongoDB.Bson;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.Configure<MongoDbOptions>(builder.Configuration.GetSection(MongoDbOptions.SectionName));
builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.Configure<JobProcessingOptions>(builder.Configuration.GetSection(JobProcessingOptions.SectionName));

builder.Services.AddSingleton<IJobRepository, MongoJobRepository>();
builder.Services.AddSingleton<RabbitMqConnection>();
builder.Services.AddSingleton<IJobQueue, RabbitMqJobQueue>();
builder.Services.AddScoped<IJobHandler, SimulatedJobHandler>();
builder.Services.AddScoped<IJobProcessor, JobExecutionService>();
builder.Services.AddHostedService<RabbitMqJobWorker>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/", () => Results.Ok(new
{
    service = "Job Processor API",
    docs = "/swagger",
    health = "/health"
}));

app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    checkedAtUtc = DateTime.UtcNow
}));

app.MapPost("/api/jobs", async (
    [FromBody] CreateJobRequest request,
    IJobRepository repository,
    IJobQueue queue,
    IOptions<JobProcessingOptions> processingOptions,
    CancellationToken cancellationToken) =>
{
    var options = processingOptions.Value;
    var validationErrors = request.Validate(options.MaxAllowedAttempts);
    if (validationErrors.Count > 0)
    {
        return Results.ValidationProblem(validationErrors);
    }

    var job = JobDocument.Create(
        request.Type.Trim(),
        BsonDocument.Parse(request.Data.GetRawText()),
        request.MaxAttempts ?? options.DefaultMaxAttempts);

    await repository.CreateAsync(job, cancellationToken);
    await queue.EnqueueAsync(job.Id, cancellationToken);

    return Results.Created($"/api/jobs/{job.Id}", JobResponse.From(job));
})
.WithName("CreateJob")
.WithTags("Jobs");

app.MapGet("/api/jobs/{id}", async (
    string id,
    IJobRepository repository,
    CancellationToken cancellationToken) =>
{
    var job = await repository.GetAsync(id, cancellationToken);
    return job is null
        ? Results.NotFound(new { message = "Job not found." })
        : Results.Ok(JobResponse.From(job));
})
.WithName("GetJob")
.WithTags("Jobs");

app.MapGet("/api/jobs", async (
    [FromQuery] string? status,
    [FromQuery] int? take,
    IJobRepository repository,
    CancellationToken cancellationToken) =>
{
    if (!TryParseStatus(status, out var parsedStatus))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["status"] = [$"Invalid status '{status}'."]
        });
    }

    var limit = Math.Clamp(take ?? 50, 1, 200);
    var jobs = await repository.ListAsync(parsedStatus, limit, cancellationToken);

    return Results.Ok(jobs.Select(JobResponse.From));
})
.WithName("ListJobs")
.WithTags("Jobs");

app.Run();

static bool TryParseStatus(string? value, out JobStatus? status)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        status = null;
        return true;
    }

    if (Enum.TryParse<JobStatus>(value, ignoreCase: true, out var parsed))
    {
        status = parsed;
        return true;
    }

    status = null;
    return false;
}
