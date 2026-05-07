namespace NutrientNetSdkPlayground.Sdk;

/// <summary>
/// Reads NUTRIENT_LICENSE_KEY once and exposes a frozen settings record.
/// An empty key is the SDK's documented "trial mode" (watermarked output).
/// </summary>
public sealed record Settings(string LicenseKey)
{
    public bool TrialMode => string.IsNullOrEmpty(LicenseKey);

    public static Settings Load()
    {
        // Mirror python-dotenv behavior: read .env if present, then env.
        DotEnv.LoadIfPresent();
        var key = Environment.GetEnvironmentVariable("NUTRIENT_LICENSE_KEY") ?? string.Empty;
        return new Settings(key);
    }
}

internal static class DotEnv
{
    public static void LoadIfPresent()
    {
        var path = Path.Combine(Directory.GetCurrentDirectory(), ".env");
        if (!File.Exists(path)) return;
        foreach (var line in File.ReadAllLines(path))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#')) continue;
            var eq = trimmed.IndexOf('=');
            if (eq <= 0) continue;
            var name = trimmed[..eq].Trim();
            var value = trimmed[(eq + 1)..].Trim().Trim('"');
            if (Environment.GetEnvironmentVariable(name) is null)
                Environment.SetEnvironmentVariable(name, value);
        }
    }
}
