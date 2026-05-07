namespace NutrientNetSdkPlayground;

/// <summary>
/// Numeric exit codes used by the CLI. Pair with <c>--json</c> for fully
/// machine-readable output. Documented in AGENTS.md for agents to branch on.
/// </summary>
public enum ExitCode
{
    Ok = 0,
    Error = 1,
    Usage = 2,           // System.CommandLine parse error
    License = 3,         // License registration failed / SDK not authorized
    SdkMissing = 4,      // Nutrient.Sdk types could not be loaded
    SdkError = 5,        // SDK threw NutrientException at runtime
    File = 6,            // Local file I/O error
}
