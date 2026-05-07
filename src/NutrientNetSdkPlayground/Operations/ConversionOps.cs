using NutrientNetSdkPlayground.Sdk;

namespace NutrientNetSdkPlayground.Operations;

/// <summary>
/// Conversion operations.
///
/// Office and document conversions go through <c>GdPictureDocumentConverter</c>
/// (one instance per conversion: load source, call SaveAs<i>Format</i>).
/// PDF/A and PDF/UA conversion live on <c>GdPicturePDF.ConvertToPDFA/UA</c>.
/// PDF→Image renders a page via <c>GdPicturePDF.RenderPageToGdPictureImage</c>
/// and saves through <c>GdPictureImaging</c>.
/// </summary>
public static class ConversionOps
{
    // -----------------------------------------------------------------
    // Office / web formats <-> PDF (via GdPictureDocumentConverter)
    // -----------------------------------------------------------------

    public static OperationResult WordToPdf(string s, string o) =>
        DocConvert(s, o, "SaveAsPDF", "conversion.word_to_pdf");

    public static OperationResult PowerPointToPdf(string s, string o) =>
        DocConvert(s, o, "SaveAsPDF", "conversion.powerpoint_to_pdf");

    public static OperationResult ExcelToPdf(string s, string o) =>
        DocConvert(s, o, "SaveAsPDF", "conversion.excel_to_pdf");

    public static OperationResult MarkdownToPdf(string s, string o) =>
        DocConvert(s, o, "SaveAsPDF", "conversion.markdown_to_pdf");

    public static OperationResult PdfToWord(string s, string o) =>
        DocConvert(s, o, "SaveAsDOCX", "conversion.pdf_to_word");

    public static OperationResult PdfToHtml(string s, string o) =>
        DocConvert(s, o, "SaveAsHTML", "conversion.pdf_to_html");

    public static OperationResult PdfToMarkdown(string s, string o) =>
        DocConvert(s, o, "SaveAsMarkDown", "conversion.pdf_to_markdown");

    /// <summary>
    /// Generic document conversion through <c>GdPictureDocumentConverter</c>.
    /// We bind to the actual method overloads at runtime and supply enum
    /// defaults derived from the method signatures themselves — that way we
    /// don't need to look up internal enums (e.g. <c>DocumentFormat</c>,
    /// <c>PdfConformance</c>) by name.
    /// </summary>
    private static OperationResult DocConvert(
        string source, string output, string saveMethod, string operation)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);

        var convType = GdPictureRefl.Type("GdPicture14.GdPictureDocumentConverter");
        var conv = GdPictureRefl.New(convType);
        try
        {
            // LoadFromFile(string, DocumentFormat) — DocumentFormat is internal,
            // so grab it from the parameter type and pick a sensible default.
            var loadM = PickMethod(convType, "LoadFromFile",
                ps => ps.Length == 2 && ps[0].ParameterType == typeof(string));
            var formatType = loadM.GetParameters()[1].ParameterType;
            var formatValue = PickEnumDefault(formatType,
                preferred: new[] { "Unknown", "Auto", "Default" });
            var loadStatus = loadM.Invoke(conv, new object?[] { source, formatValue });
            GdPictureRefl.EnsureOk(loadStatus,
                $"GdPictureDocumentConverter.LoadFromFile({source}, {formatType.Name}.{formatValue})");

            // SaveAsXxx — overload count varies (some take 1 arg, some take
            // 2 with an enum). Pick the (string [, enum]) form, fill enums
            // with sensible defaults for the format-specific type.
            var saveM = PickMethod(convType, saveMethod,
                ps => ps.Length >= 1 && ps[0].ParameterType == typeof(string));
            var saveArgs = BuildArgsWithEnumDefaults(saveM, output);
            var saveStatus = saveM.Invoke(conv, saveArgs);
            GdPictureRefl.EnsureOk(saveStatus,
                $"GdPictureDocumentConverter.{saveMethod}({output})");
        }
        finally
        {
            (conv as IDisposable)?.Dispose();
        }

        var code = $$"""
            using GdPicture14;

            using var conv = new GdPictureDocumentConverter();
            conv.LoadFromFile("{{source}}", DocumentFormat.Unknown);
            conv.{{saveMethod}}("{{output}}");  // some overloads take a 2nd enum arg; the playground picks a sensible default
            """;

        return new OperationResult(
            Ok: true,
            Operation: operation,
            OutputPath: Path.GetFullPath(output),
            OutputSizeBytes: new FileInfo(output).Length,
            Code: code);
    }

    /// <summary>Pick the first public instance method whose parameters satisfy a predicate.</summary>
    private static System.Reflection.MethodInfo PickMethod(
        Type t, string name, Func<System.Reflection.ParameterInfo[], bool> predicate)
    {
        var matches = t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
            .Where(m => m.Name == name && predicate(m.GetParameters()))
            .OrderBy(m => m.GetParameters().Length)
            .ToArray();
        if (matches.Length == 0)
        {
            var available = string.Join(", ",
                t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .Where(m => m.Name == name)
                    .Select(m => $"{name}({string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name))})"));
            throw new MissingMethodException(
                $"{t.FullName}.{name}: no overload matched. Available: [{available}].");
        }
        return matches[0];
    }

    /// <summary>Pick a sensible enum value for a given enum type. Tries the preferred
    /// names first, falls back to the lowest-valued enum entry.</summary>
    private static object PickEnumDefault(Type enumType, params string[] preferred)
    {
        if (!enumType.IsEnum)
            throw new ArgumentException($"{enumType.FullName} is not an enum.");
        foreach (var n in preferred)
        {
            if (Enum.TryParse(enumType, n, ignoreCase: true, out var v) && v is not null)
                return v;
        }
        // Most GdPicture enums put the "neutral" value first, but some don't —
        // pick "PDF" specifically when present (avoids PDF/A on SaveAsPDF), then
        // the lowest underlying value.
        if (Enum.TryParse(enumType, "PDF", ignoreCase: false, out var pdf) && pdf is not null)
            return pdf;
        var values = Enum.GetValues(enumType);
        if (values.Length == 0)
            throw new ArgumentException($"{enumType.FullName} has no values.");
        return values.GetValue(0)!;
    }

    /// <summary>Build the argument array for a method call where the first arg is
    /// always a string and any subsequent enum/value-type params get sensible
    /// defaults. Used for SaveAsPDF/SaveAsHTML/etc. with their second enum param.</summary>
    private static object?[] BuildArgsWithEnumDefaults(
        System.Reflection.MethodInfo m, string firstStringArg)
    {
        var ps = m.GetParameters();
        var args = new object?[ps.Length];
        args[0] = firstStringArg;
        for (int i = 1; i < ps.Length; i++)
        {
            var pt = ps[i].ParameterType;
            if (pt.IsEnum)
            {
                args[i] = PickEnumDefault(pt,
                    "PDF",          // PdfConformance: prefer regular PDF, not PDF/A
                    "PageLayout",   // HtmlLayoutType
                    "Unknown",
                    "Default",
                    "Auto");
            }
            else if (pt.IsValueType)
            {
                args[i] = Activator.CreateInstance(pt);
            }
            else
            {
                args[i] = null;
            }
        }
        return args;
    }

    // -----------------------------------------------------------------
    // PDF -> Image (one PNG per page rendered via GdPictureImaging)
    // -----------------------------------------------------------------

    public static OperationResult PdfToImage(string source, string output, float dpi = 150f)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);

        var imagingType = GdPictureRefl.Type("GdPicture14.GdPictureImaging");
        var imaging = GdPictureRefl.New(imagingType);
        long firstPageBytes = 0;
        int pageCount = 0;

        try
        {
            GdPictureRefl.WithPdf(source, (pdf, pdfType) =>
            {
                pageCount = (int)GdPictureRefl.Method(pdfType, "GetPageCount").Invoke(pdf, null)!;
                var selectM = GdPictureRefl.Method(pdfType, "SelectPage", typeof(int));

                // RenderPageToGdPictureImage(float DPI, bool RenderFormFields, double TimeoutMilliseconds)
                var renderM = GdPictureRefl.Method(pdfType, "RenderPageToGdPictureImage",
                    typeof(float), typeof(bool), typeof(double));
                var saveM = GdPictureRefl.Method(imagingType, "SaveAsPNG", typeof(int), typeof(string));
                var releaseM = GdPictureRefl.Method(imagingType, "ReleaseGdPictureImage", typeof(int));

                for (int p = 1; p <= pageCount; p++)
                {
                    var s = selectM.Invoke(pdf, new object?[] { p });
                    GdPictureRefl.EnsureOk(s, $"SelectPage({p})");

                    var id = (int)renderM.Invoke(pdf, new object?[] { dpi, false, 30000.0 })!;
                    if (id == 0)
                        throw new InvalidOperationException($"RenderPageToGdPictureImage returned 0 for page {p}.");

                    var perPagePath = pageCount == 1
                        ? output
                        : InsertPageSuffix(output, p);
                    var saveStatus = saveM.Invoke(imaging, new object?[] { id, perPagePath });
                    GdPictureRefl.EnsureOk(saveStatus, $"SaveAsPNG(page {p})");
                    releaseM.Invoke(imaging, new object?[] { id });

                    if (p == 1) firstPageBytes = new FileInfo(perPagePath).Length;
                }
            });
        }
        finally
        {
            (imaging as IDisposable)?.Dispose();
        }

        var code = $$"""
            using GdPicture14;

            using var pdf = new GdPicturePDF();
            using var imaging = new GdPictureImaging();
            pdf.LoadFromFile("{{source}}", false);
            for (int p = 1; p <= pdf.GetPageCount(); p++)
            {
                pdf.SelectPage(p);
                int imageId = pdf.RenderPageToGdPictureImage({{dpi}}f, false, 30000);
                imaging.SaveAsPNG(imageId, $"page-{p}.png");
                imaging.ReleaseGdPictureImage(imageId);
            }
            """;

        return new OperationResult(
            Ok: true,
            Operation: "conversion.pdf_to_image",
            OutputPath: pageCount == 1 ? Path.GetFullPath(output) : null,
            OutputSizeBytes: pageCount == 1 ? firstPageBytes : null,
            Code: code,
            Extra: new Dictionary<string, object?>
            {
                ["page_count"] = pageCount,
                ["dpi"] = dpi,
                ["pattern"] = pageCount == 1 ? null
                    : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output)) ?? "",
                                   InsertPageSuffix(Path.GetFileName(output), 0).Replace("-0", "-{N}")),
            });
    }

    private static string InsertPageSuffix(string path, int page)
    {
        var dir = Path.GetDirectoryName(path);
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        var withSuffix = $"{name}-{page}{ext}";
        return string.IsNullOrEmpty(dir) ? withSuffix : Path.Combine(dir, withSuffix);
    }

    /// <summary>
    /// Convert a friendly PDF/A spelling (e.g. <c>"PdfA2b"</c>, <c>"pdfa2b"</c>,
    /// <c>"PDFA2B"</c>) into GdPicture's canonical form <c>"PDF_A_2b"</c>.
    /// Returns the input unchanged if it doesn't fit the friendly pattern.
    /// </summary>
    private static string ToCanonicalPdfA(string s)
    {
        // Match "PdfA<level><variant>" or "PdfUa<n>" with any casing/punctuation.
        var clean = new string(s.Where(c => char.IsLetterOrDigit(c)).ToArray()).ToLowerInvariant();
        // pdfa1a, pdfa2b, pdfa3u, pdfa4, pdfa4e, pdfa4f
        var m = System.Text.RegularExpressions.Regex.Match(clean,
            @"^pdfa(?<level>1|2|3|4)(?<variant>[abuef]?)$");
        if (m.Success)
        {
            var level = m.Groups["level"].Value;
            var variant = m.Groups["variant"].Value;
            return string.IsNullOrEmpty(variant)
                ? $"PDF_A_{level}"
                : $"PDF_A_{level}{variant}";
        }
        var ua = System.Text.RegularExpressions.Regex.Match(clean, @"^pdfua(?<n>\d)$");
        if (ua.Success) return $"PDF_UA_{ua.Groups["n"].Value}";
        return s;
    }

    // -----------------------------------------------------------------
    // PDF -> PDF/A and PDF/UA
    // -----------------------------------------------------------------

    public static OperationResult ToPdfA(string source, string output, string conformance = "PDF_A_2b")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);

        var conformanceEnum = GdPictureRefl.Type("GdPicture14.PdfConversionConformance");
        // GdPicture spells the values like PDF_A_1a / PDF_A_2b / PDF_A_4 / PDF_UA_1.
        // Accept either the canonical form or the friendlier "PdfA2b" / "PDFA2B"
        // spellings the user might guess.
        var conformanceValue = GdPictureRefl.ParseEnum(
            conformanceEnum,
            conformance,
            ToCanonicalPdfA(conformance),
            "PDF_A_2b");

        GdPictureRefl.WithPdf(source, (pdf, pdfType) =>
        {
            // ConvertToPDFA(string FilePath, PdfConversionConformance, bool AllowVectorization, bool AllowRasterization)
            var status = GdPictureRefl.Method(
                pdfType, "ConvertToPDFA",
                typeof(string), conformanceEnum, typeof(bool), typeof(bool))
                .Invoke(pdf, new object?[] { output, conformanceValue, true, true });
            GdPictureRefl.EnsureOk(status, $"ConvertToPDFA({conformance})");
        });

        var code = $$"""
            using GdPicture14;

            using var pdf = new GdPicturePDF();
            pdf.LoadFromFile("{{source}}", false);
            pdf.ConvertToPDFA("{{output}}", PdfConversionConformance.{{conformance}},
                              AllowVectorization: true, AllowRasterization: true);
            """;

        return new OperationResult(
            Ok: true,
            Operation: "conversion.pdf_to_pdf_a",
            OutputPath: Path.GetFullPath(output),
            OutputSizeBytes: new FileInfo(output).Length,
            Code: code,
            Extra: new Dictionary<string, object?> { ["conformance"] = conformance });
    }

    public static OperationResult ToPdfUa(string source, string output)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);

        var conformanceEnum = GdPictureRefl.Type("GdPicture14.PdfConversionConformance");
        var conformanceValue = GdPictureRefl.ParseEnum(
            conformanceEnum, "PDF_UA_1", "PdfUa1", "PdfUA1", "PdfUa");

        GdPictureRefl.WithPdf(source, (pdf, pdfType) =>
        {
            // ConvertToPDFUA(string FilePath, PdfConversionConformance)
            var status = GdPictureRefl.Method(
                pdfType, "ConvertToPDFUA", typeof(string), conformanceEnum)
                .Invoke(pdf, new object?[] { output, conformanceValue });
            GdPictureRefl.EnsureOk(status, "ConvertToPDFUA");
        });

        var code = $$"""
            using GdPicture14;

            using var pdf = new GdPicturePDF();
            pdf.LoadFromFile("{{source}}", false);
            pdf.ConvertToPDFUA("{{output}}", PdfConversionConformance.PdfUa1);
            """;

        return new OperationResult(
            Ok: true,
            Operation: "conversion.pdf_to_pdf_ua",
            OutputPath: Path.GetFullPath(output),
            OutputSizeBytes: new FileInfo(output).Length,
            Code: code);
    }
}
