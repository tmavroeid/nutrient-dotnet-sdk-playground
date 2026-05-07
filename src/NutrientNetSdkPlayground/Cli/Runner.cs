using System.Text.Json;
using NutrientNetSdkPlayground.Operations;
using NutrientNetSdkPlayground.Sdk;

namespace NutrientNetSdkPlayground.Cli;

/// <summary>
/// Glue between the CLI and the operations layer. Handles the JSON envelope,
/// --show-code, --quiet, and translates SDK exceptions into the right exit
/// code. Mirrors the Python <c>runner.py</c> shape.
/// </summary>
public static class Runner
{
    public sealed record Flags(bool Json, bool Quiet, bool ShowCode);

    public static int Run(Flags flags, Func<OperationResult> builder)
    {
        try
        {
            var result = builder();
            EmitSuccess(result, flags);
            return (int)ExitCode.Ok;
        }
        catch (SdkNotInstalledException ex)
        {
            EmitError(flags, ex, ExitCode.SdkMissing);
            return (int)ExitCode.SdkMissing;
        }
        catch (FileNotFoundException ex)
        {
            EmitError(flags, ex, ExitCode.File);
            return (int)ExitCode.File;
        }
        catch (ArgumentException ex)
        {
            EmitError(flags, ex, ExitCode.Usage);
            return (int)ExitCode.Usage;
        }
        catch (Exception ex)
        {
            EmitError(flags, ex, ExitCode.SdkError);
            return (int)ExitCode.SdkError;
        }
    }

    private static void EmitSuccess(OperationResult result, Flags flags)
    {
        if (flags.Json)
        {
            var envelope = new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["operation"] = result.Operation,
                ["output_path"] = result.OutputPath,
                ["output_size_bytes"] = result.OutputSizeBytes,
                ["json_result"] = result.JsonResult,
            };
            if (flags.ShowCode) envelope["code"] = result.Code;
            if (result.Extra is not null) envelope["extra"] = result.Extra;
            Console.WriteLine(JsonSerializer.Serialize(envelope));
            return;
        }

        if (flags.Quiet)
        {
            if (result.OutputPath is not null) Console.WriteLine(result.OutputPath);
            else if (result.JsonResult is not null)
                Console.WriteLine(JsonSerializer.Serialize(result.JsonResult));
            return;
        }

        if (flags.ShowCode)
        {
            Console.Error.WriteLine("// Equivalent SDK code:");
            Console.Error.WriteLine(result.Code);
        }

        if (result.OutputPath is not null)
            Console.WriteLine($"✔ Wrote {result.OutputPath} ({HumanBytes(result.OutputSizeBytes ?? 0)})");
        else if (result.JsonResult is not null)
            Console.WriteLine(JsonSerializer.Serialize(
                result.JsonResult, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void EmitError(Flags flags, Exception ex, ExitCode code)
    {
        if (flags.Json)
        {
            var envelope = new Dictionary<string, object?>
            {
                ["ok"] = false,
                ["error"] = ex.Message,
                ["error_type"] = ex.GetType().Name,
                ["exit_code"] = (int)code,
            };
            Console.WriteLine(JsonSerializer.Serialize(envelope));
        }
        else
        {
            Console.Error.WriteLine($"error ({ex.GetType().Name}): {ex.Message}");
        }
    }

    private static string HumanBytes(long n)
    {
        double size = n;
        foreach (var unit in new[] { "B", "KB", "MB", "GB" })
        {
            if (size < 1024)
                return unit == "B" ? $"{n} {unit}" : $"{size:F1} {unit}";
            size /= 1024;
        }
        return $"{size:F1} TB";
    }
}
