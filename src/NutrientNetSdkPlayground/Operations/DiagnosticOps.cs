using System.Reflection;
using NutrientNetSdkPlayground.Sdk;

namespace NutrientNetSdkPlayground.Operations;

/// <summary>
/// Reflection-driven diagnostics. Useful for porting against new SDK versions
/// or debugging when an operation throws "method not found" because the
/// GdPicture API surface drifted.
///
/// Exposed via the <c>probe</c> CLI subcommand.
/// </summary>
public static class DiagnosticOps
{
    /// <summary>
    /// Find a type by full name across every loaded GdPicture assembly and
    /// return a structured summary of its public surface.
    /// </summary>
    public static OperationResult ProbeType(string typeName, bool includeInherited = false)
    {
        // Force-load the SDK so AppDomain has the GdPicture assemblies.
        _ = SdkLoader.Get();

        var t = SdkLoader.FindType(typeName);
        if (t is null)
        {
            // Fuzzy fallback: any type whose Name (not full name) matches.
            var fuzzy = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name?.StartsWith("GdPicture", StringComparison.OrdinalIgnoreCase) == true)
                .SelectMany(a =>
                {
                    try { return a.GetExportedTypes(); }
                    catch { return Array.Empty<Type>(); }
                })
                .Where(x => x.Name.Equals(typeName, StringComparison.OrdinalIgnoreCase)
                            || (x.FullName ?? x.Name).EndsWith("." + typeName, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.FullName ?? x.Name)
                .Distinct()
                .OrderBy(n => n)
                .ToArray();

            return new OperationResult(
                Ok: true,
                Operation: "diagnostic.probe_type",
                JsonResult: new Dictionary<string, object?>
                {
                    ["type_name"] = typeName,
                    ["found"] = false,
                    ["fuzzy_matches"] = fuzzy,
                });
        }

        var instanceFlags = BindingFlags.Public | BindingFlags.Instance
                            | (includeInherited ? 0 : BindingFlags.DeclaredOnly);
        var staticFlags = BindingFlags.Public | BindingFlags.Static
                          | (includeInherited ? 0 : BindingFlags.DeclaredOnly);

        return new OperationResult(
            Ok: true,
            Operation: "diagnostic.probe_type",
            JsonResult: new Dictionary<string, object?>
            {
                ["type_name"] = t.FullName,
                ["assembly"] = t.Assembly.GetName().Name,
                ["found"] = true,
                ["is_enum"] = t.IsEnum,
                ["enum_values"] = t.IsEnum
                    ? Enum.GetNames(t)
                    : null,
                ["constructors"] = t.GetConstructors()
                    .Select(c => "ctor(" + ParamSummary(c.GetParameters()) + ")")
                    .ToArray(),
                ["properties"] = t.GetProperties(instanceFlags | BindingFlags.Static)
                    .Select(p => $"{p.PropertyType.Name} {p.Name}{(p.CanRead ? " { get;" : "")}{(p.CanWrite ? " set; }" : (p.CanRead ? " }" : ""))}")
                    .OrderBy(s => s).ToArray(),
                ["static_methods"] = MethodSummaries(t.GetMethods(staticFlags)),
                ["instance_methods"] = MethodSummaries(t.GetMethods(instanceFlags)),
            });
    }

    /// <summary>List every type exported by GdPicture assemblies whose name matches a substring (case-insensitive).</summary>
    public static OperationResult FindTypes(string substring)
    {
        _ = SdkLoader.Get();

        var matches = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => a.GetName().Name?.StartsWith("GdPicture", StringComparison.OrdinalIgnoreCase) == true)
            .SelectMany(a =>
            {
                try { return a.GetExportedTypes(); }
                catch { return Array.Empty<Type>(); }
            })
            .Where(t => (t.FullName ?? t.Name).IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
            .Select(t => new { name = t.FullName ?? t.Name, asm = t.Assembly.GetName().Name })
            .OrderBy(x => x.name)
            .Cast<object>()
            .ToArray();

        return new OperationResult(
            Ok: true,
            Operation: "diagnostic.find_types",
            JsonResult: new Dictionary<string, object?>
            {
                ["substring"] = substring,
                ["count"] = matches.Length,
                ["matches"] = matches,
            });
    }

    private static string[] MethodSummaries(IEnumerable<MethodInfo> methods) =>
        methods
            .Where(m => !m.IsSpecialName)
            .Select(m => $"{Friendly(m.ReturnType)} {m.Name}({ParamSummary(m.GetParameters())})")
            .OrderBy(s => s)
            .ToArray();

    private static string ParamSummary(ParameterInfo[] ps) =>
        string.Join(", ", ps.Select(p => $"{Friendly(p.ParameterType)} {p.Name}"));

    private static string Friendly(Type t)
    {
        if (t == typeof(void)) return "void";
        if (t.IsGenericType)
        {
            var name = t.Name.Substring(0, t.Name.IndexOf('`'));
            var args = string.Join(", ", t.GetGenericArguments().Select(Friendly));
            return $"{name}<{args}>";
        }
        return t.Name;
    }
}
