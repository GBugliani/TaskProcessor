using System.Text.Json;

namespace JobProcessor.Api.Contracts;

public sealed record CreateJobRequest(string Type, JsonElement Data, int? MaxAttempts)
{
    public Dictionary<string, string[]> Validate(int maxAllowedAttempts)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(Type))
        {
            errors[nameof(Type).ToLowerInvariant()] = ["The job type is required."];
        }

        if (Data.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            errors[nameof(Data).ToLowerInvariant()] = ["The job data is required."];
        }
        else if (Data.ValueKind != JsonValueKind.Object)
        {
            errors[nameof(Data).ToLowerInvariant()] = ["The job data must be a JSON object."];
        }

        if (MaxAttempts is not null && (MaxAttempts < 1 || MaxAttempts > maxAllowedAttempts))
        {
            errors[nameof(MaxAttempts).ToLowerInvariant()] =
            [
                $"Max attempts must be between 1 and {maxAllowedAttempts}."
            ];
        }

        return errors;
    }
}
