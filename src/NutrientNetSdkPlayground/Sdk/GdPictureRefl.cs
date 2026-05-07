using System.Reflection;

namespace NutrientNetSdkPlayground.Sdk;

/// <summary>
/// Thin reflection helpers used by every Operations/* class. The playground
/// never references <c>GdPicture14.*</c> types directly so it can compile +
/// run tests without the SDK installed; this helper centralises the
/// reflection boilerplate (type lookup, method binding, status checks).
/// </summary>
internal static class GdPictureRefl
{
    /// <summary>Resolve a type by full name across all GdPicture assemblies, or throw.</summary>
    public static Type Type(string fullName)
    {
        // Force SDK loader init so every GdPicture.NET.14.*.dll is force-loaded
        // before we search. Without this, callers reach FindType before
        // SdkLoader.Get() has ever run and the AppDomain only sees the API
        // DLL, missing types in Common/PDF/Imaging/etc.
        var loader = SdkLoader.Get();
        if (!loader.IsInstalled)
            throw new SdkNotInstalledException(
                $"Nutrient .NET SDK is not loadable: {loader.LoadError}");

        return SdkLoader.FindType(fullName)
            ?? throw new InvalidOperationException(
                $"GdPicture type '{fullName}' not found in any loaded assembly. " +
                $"Run `nutrient-net-sdk-play find-types {fullName.Split('.').Last()}` " +
                $"to discover the right name.");
    }

    /// <summary>New instance of <paramref name="type"/> using the parameterless ctor.</summary>
    public static object New(Type type) =>
        Activator.CreateInstance(type)
        ?? throw new InvalidOperationException($"Could not instantiate {type.FullName}.");

    /// <summary>Find a method by name + parameter types; throws if missing or ambiguous.</summary>
    public static MethodInfo Method(Type t, string name, params Type[] paramTypes)
    {
        var m = t.GetMethod(
            name,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static,
            binder: null,
            types: paramTypes,
            modifiers: null);
        if (m is null)
        {
            var candidates = string.Join("\n  ", t.GetMethods()
                .Where(x => x.Name == name)
                .Select(x => $"{x.Name}({string.Join(", ", x.GetParameters().Select(p => p.ParameterType.Name))})"));
            throw new MissingMethodException(
                $"{t.FullName}.{name}({string.Join(", ", paramTypes.Select(x => x.Name))}) not found." +
                (candidates.Length > 0 ? $"\nCandidates with same name:\n  {candidates}" : ""));
        }
        return m;
    }

    /// <summary>
    /// Most GdPicture mutating methods return <c>GdPicture14.GdPictureStatus</c>
    /// (an enum where <c>OK = 0</c>). Throw a clean error when the call didn't
    /// return OK so the playground surfaces the underlying SDK reason.
    /// </summary>
    public static void EnsureOk(object? statusObject, string contextLabel)
    {
        if (statusObject is null) return;
        var t = statusObject.GetType();
        if (!t.IsEnum) return;
        var name = Enum.GetName(t, statusObject) ?? statusObject.ToString();
        if (name == "OK" || name == "Ok") return;
        throw new InvalidOperationException(
            $"{contextLabel} returned {t.Name}.{name} (expected OK).");
    }

    /// <summary>
    /// Convenience: resolve an enum value by name, optionally trying a few
    /// alternate spellings before giving up. Useful when the SDK's enum casing
    /// differs from what the user passed on the CLI (e.g. "PdfA2B" vs "PDF_A_2B").
    /// </summary>
    public static object ParseEnum(Type enumType, params string[] candidateNames)
    {
        foreach (var n in candidateNames)
        {
            if (Enum.TryParse(enumType, n, ignoreCase: true, out var v) && v is not null)
                return v;
        }
        var values = string.Join(", ", Enum.GetNames(enumType));
        throw new ArgumentException(
            $"None of [{string.Join(", ", candidateNames)}] is a valid {enumType.Name} value. " +
            $"Allowed: [{values}].");
    }

    /// <summary>Common PDF lifecycle: load, do stuff, save, return status.</summary>
    public static void WithPdf(string source, Action<object, Type> work)
    {
        var pdfType = Type("GdPicture14.GdPicturePDF");
        var pdf = New(pdfType);
        try
        {
            // LoadFromFile(string FilePath, bool LoadInMemory)
            var loadStatus = Method(pdfType, "LoadFromFile", typeof(string), typeof(bool))
                .Invoke(pdf, new object?[] { source, false });
            EnsureOk(loadStatus, $"LoadFromFile({source})");
            work(pdf, pdfType);
        }
        finally
        {
            // CloseDocument() returns GdPictureStatus; we don't fail the op if it errors.
            try { Method(pdfType, "CloseDocument").Invoke(pdf, null); } catch { /* swallow */ }
            (pdf as IDisposable)?.Dispose();
        }
    }
}
