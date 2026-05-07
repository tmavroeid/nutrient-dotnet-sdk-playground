using System.Reflection;

namespace NutrientNetSdkPlayground.Sdk;

/// <summary>
/// Lazy loader for the Nutrient native .NET SDK (ships as the GdPicture.API
/// NuGet package, runtime namespace <c>GdPicture14</c>).
///
/// The SDK is split across many assemblies (<c>GdPicture.NET.14.API.dll</c>,
/// <c>GdPicture.NET.14.Common.dll</c>, <c>GdPicture.NET.14.PDF.dll</c>, …),
/// so we force-load every <c>GdPicture.NET.14.*.dll</c> next to the
/// executable and then search across the whole AppDomain for the types we
/// need. That keeps us decoupled from which specific DLL a given type lives
/// in (those layouts can shift between versions).
///
/// We still use reflection (rather than <c>using GdPicture14;</c>) so the
/// playground compiles and tests run without the SDK installed. With the
/// SDK installed, this gives a clean <see cref="ExitCode.SdkMissing"/>
/// only when the package really isn't there.
/// </summary>
public sealed class SdkLoader
{
    private static readonly object _lock = new();
    private static SdkLoader? _instance;

    public Assembly Assembly { get; }
    public bool LicenseRegistered { get; private set; }
    public string? LoadError { get; }

    private SdkLoader(Assembly assembly, string? loadError = null)
    {
        Assembly = assembly;
        LoadError = loadError;
    }

    public static SdkLoader Get()
    {
        lock (_lock)
        {
            if (_instance is { } cached) return cached;

            try
            {
                LoadAllGdPictureAssemblies();
                var apiAsm = FindLoaded("GdPicture.NET.14.API")
                             ?? throw new InvalidOperationException(
                                 "GdPicture.NET.14.API.dll did not load. Did you build with " +
                                 "/p:IncludeNutrientSdk=true?");
                _instance = new SdkLoader(apiAsm);
                _instance.RegisterLicense();
                return _instance;
            }
            catch (Exception ex)
            {
                _instance = new SdkLoader(typeof(SdkLoader).Assembly, ex.Message);
                return _instance;
            }
        }
    }

    /// <summary>
    /// Force-load every <c>GdPicture.NET.14.*.dll</c> sitting next to the
    /// playground binary. Without this, types in unreferenced GdPicture
    /// assemblies (like <c>GdPictureLicenseManager</c> in
    /// <c>GdPicture.NET.14.Common</c>) won't be visible to
    /// <see cref="AppDomain.GetAssemblies"/> until something else triggers
    /// the JIT to resolve them.
    /// </summary>
    private static void LoadAllGdPictureAssemblies()
    {
        var binDir = Path.GetDirectoryName(typeof(SdkLoader).Assembly.Location);
        if (string.IsNullOrEmpty(binDir)) return;

        foreach (var path in Directory.GetFiles(binDir, "GdPicture.NET.14.*.dll"))
        {
            try
            {
                AssemblyName name = AssemblyName.GetAssemblyName(path);
                if (FindLoaded(name.Name!) is null)
                {
                    Assembly.LoadFrom(path);
                }
            }
            catch
            {
                // Best-effort: a single bad DLL shouldn't sink the loader.
            }
        }
    }

    private static Assembly? FindLoaded(string simpleName) =>
        AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => string.Equals(a.GetName().Name, simpleName,
                                               StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Search every loaded assembly for a type by full name. Necessary
    /// because GdPicture types are spread across multiple DLLs.
    /// </summary>
    public static Type? FindType(string fullName)
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = a.GetType(fullName, throwOnError: false);
            if (t is not null) return t;
        }
        return null;
    }

    private void RegisterLicense()
    {
        if (LicenseRegistered) return;

        var settings = Settings.Load();

        // Try the documented type name first, then a few plausible variants
        // before giving up and dumping every License-shaped type we can see
        // so the developer can pick the right one.
        string[] candidates =
        {
            "GdPicture14.GdPictureLicenseManager",
            "GdPicture14.LicenseManager",
            "GdPicture14.GdPictureLicense",
            "GdPicture14.License",
            "GdPicture.NET.LicenseManager",
        };
        Type? licenseType = null;
        foreach (var name in candidates)
        {
            licenseType = FindType(name);
            if (licenseType is not null) break;
        }

        if (licenseType is null)
        {
            var found = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name?.StartsWith("GdPicture", StringComparison.OrdinalIgnoreCase) == true)
                .SelectMany(a =>
                {
                    try { return a.GetExportedTypes(); }
                    catch { return Array.Empty<Type>(); }
                })
                .Where(t => t.Name.IndexOf("License", StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(t => t.FullName ?? t.Name)
                .OrderBy(n => n)
                .Distinct()
                .ToArray();

            throw new InvalidOperationException(
                "Could not find a license-manager type. Tried: " +
                string.Join(", ", candidates) +
                ". License-shaped types actually exported: " +
                (found.Length == 0 ? "(none)" : string.Join(", ", found)));
        }

        // GdPicture's method is RegisterKEY (all caps KEY) on an instance of
        // GdPictureLicenseManager. There are multiple overloads (e.g. one
        // taking string, one taking byte[]) so we have to disambiguate by
        // parameter types — otherwise Type.GetMethod throws "Ambiguous match".
        const BindingFlags Pub = BindingFlags.Public;
        var stringArg = new[] { typeof(string) };
        MethodInfo? PickRegister(string name, BindingFlags scope) =>
            licenseType!.GetMethod(name, Pub | scope, binder: null, types: stringArg, modifiers: null);

        var register =
            PickRegister("RegisterKEY", BindingFlags.Static)
            ?? PickRegister("RegisterKey", BindingFlags.Static)
            ?? PickRegister("RegisterKEY", BindingFlags.Instance)
            ?? PickRegister("RegisterKey", BindingFlags.Instance);

        if (register is null)
        {
            var staticMethods = string.Join(", ",
                licenseType.GetMethods(Pub | BindingFlags.Static).Select(m => m.Name));
            var instanceMethods = string.Join(", ",
                licenseType.GetMethods(Pub | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(m => m.Name));
            throw new InvalidOperationException(
                $"Could not find Register[KEY|Key] on {licenseType.FullName}. " +
                $"Static methods: [{staticMethods}]. " +
                $"Instance methods (declared): [{instanceMethods}].");
        }

        var key = settings.LicenseKey ?? string.Empty;

        // GdPicture's RegisterKEY prints a multi-line trial-mode banner to
        // stdout. That breaks `--json` callers piping our envelope through
        // jq/json.tool/etc. Redirect stdout to a sink for the duration of
        // the call, then restore. (Stderr is left alone — the banner is
        // an informational notice and arguably belongs there.)
        var originalOut = Console.Out;
        Console.SetOut(TextWriter.Null);
        try
        {
            if (register.IsStatic)
            {
                register.Invoke(null, new object?[] { key });
            }
            else
            {
                // Instantiate the license manager (parameterless ctor expected).
                var ctor = licenseType.GetConstructor(Type.EmptyTypes)
                           ?? throw new InvalidOperationException(
                               $"{licenseType.FullName} has no parameterless constructor.");
                var lm = ctor.Invoke(null);
                register.Invoke(lm, new object?[] { key });
            }
        }
        finally
        {
            Console.SetOut(originalOut);
        }

        LicenseRegistered = true;
    }

    public bool IsInstalled => LoadError is null;

    public IReadOnlyDictionary<string, object?> Status()
    {
        var settings = Settings.Load();
        var snapshot = new Dictionary<string, object?>
        {
            ["sdk_installed"] = IsInstalled,
            ["license_key_set"] = !settings.TrialMode,
            ["trial_mode"] = settings.TrialMode,
            ["watermark_on_output"] = settings.TrialMode,
        };
        if (LoadError is not null) snapshot["sdk_error"] = LoadError;
        if (IsInstalled)
            snapshot["sdk_version"] = Assembly.GetName().Version?.ToString() ?? "unknown";
        return snapshot;
    }
}

public sealed class SdkNotInstalledException : Exception
{
    public SdkNotInstalledException(string message) : base(message) { }
}
