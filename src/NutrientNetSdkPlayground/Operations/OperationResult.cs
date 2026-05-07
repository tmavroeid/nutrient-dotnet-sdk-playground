namespace NutrientNetSdkPlayground.Operations;

/// <summary>
/// The single result envelope every operation returns. Mirrors the shape
/// the Python playground uses so agents can share prompts across both.
/// </summary>
public sealed record OperationResult(
    bool Ok,
    string Operation,
    string? OutputPath = null,
    long? OutputSizeBytes = null,
    object? JsonResult = null,
    string Code = "",
    Dictionary<string, object?>? Extra = null);
