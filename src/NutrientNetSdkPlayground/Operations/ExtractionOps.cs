using System.Text.Json;
using NutrientNetSdkPlayground.Sdk;

namespace NutrientNetSdkPlayground.Operations;

/// <summary>
/// Text-extraction operations.
///
/// OCR is supported in-process via GdPicture's Tesseract integration.
/// ICR and VLM extraction are part of Nutrient's cloud (DWS) stack, not the
/// in-process .NET SDK; this surface returns a clean "not supported here"
/// rather than a confusing reflection failure when called.
/// </summary>
public static class ExtractionOps
{
    public static OperationResult Ocr(string source, string? outputPath = null,
        string language = "eng", float dpi = 200f, string? tessdataPath = null)
    {
        var perPage = new List<Dictionary<string, object?>>();
        var resolvedPath = ResolveTessdataPath(tessdataPath, language);

        GdPictureRefl.WithPdf(source, (pdf, pdfType) =>
        {
            // GdPicturePDF.OcrPages(string PageRange, int ThreadCount, string Dictionary,
            //                       string DictionaryPath, string CharWhiteList, float DPI)
            var ocrStatus = GdPictureRefl.Method(
                pdfType, "OcrPages",
                typeof(string), typeof(int), typeof(string),
                typeof(string), typeof(string), typeof(float))
                .Invoke(pdf, new object?[] { "*", 1, language, resolvedPath, "", dpi });
            GdPictureRefl.EnsureOk(ocrStatus, "OcrPages");

            // Iterate pages: SelectPage(int) → GetPageText()
            var pageCount = (int)GdPictureRefl.Method(pdfType, "GetPageCount").Invoke(pdf, null)!;
            var selectMethod = GdPictureRefl.Method(pdfType, "SelectPage", typeof(int));
            var getTextMethod = GdPictureRefl.Method(pdfType, "GetPageText");

            for (int p = 1; p <= pageCount; p++)
            {
                var s = selectMethod.Invoke(pdf, new object?[] { p });
                GdPictureRefl.EnsureOk(s, $"SelectPage({p})");
                var text = (string?)getTextMethod.Invoke(pdf, null) ?? "";
                perPage.Add(new Dictionary<string, object?>
                {
                    ["page"] = p,
                    ["text"] = text,
                });
            }
        });

        var result = new Dictionary<string, object?>
        {
            ["language"] = language,
            ["dpi"] = dpi,
            ["page_count"] = perPage.Count,
            ["pages"] = perPage,
        };

        var json = JsonSerializer.Serialize(result,
            new JsonSerializerOptions { WriteIndented = true });

        if (outputPath is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            File.WriteAllText(outputPath, json);
        }

        var code = $$"""
            using GdPicture14;

            using var pdf = new GdPicturePDF();
            pdf.LoadFromFile("{{source}}", false);
            pdf.OcrPages("*", 1, "{{language}}", "", "", {{dpi}}f);
            int pageCount = pdf.GetPageCount();
            for (int p = 1; p <= pageCount; p++)
            {
                pdf.SelectPage(p);
                Console.WriteLine($"--- Page {p} ---");
                Console.WriteLine(pdf.GetPageText());
            }
            """;

        return new OperationResult(
            Ok: true,
            Operation: "extraction.ocr",
            OutputPath: outputPath is null ? null : Path.GetFullPath(outputPath),
            OutputSizeBytes: outputPath is null ? null : new FileInfo(outputPath).Length,
            JsonResult: result,
            Code: code,
            Extra: new Dictionary<string, object?>
            {
                ["engine"] = "Tesseract (bundled with GdPicture)",
            });
    }

    public static OperationResult Icr(string source, string? outputPath = null) =>
        throw new NotSupportedException(
            "ICR (intelligent character recognition / handwriting) is part of " +
            "Nutrient's cloud DWS API, not the in-process .NET SDK. Use the " +
            "Python SDK's Vision API or the DWS HTTP client instead.");

    /// <summary>
    /// Resolve the directory holding Tesseract .traineddata files. Order:
    /// 1. Explicit <paramref name="tessdataPath"/> argument
    /// 2. <c>NUTRIENT_TESSDATA_PATH</c> environment variable
    /// 3. <c>runtimes/any/native/</c> next to the binary — this is where the
    ///    <c>GdPicture.Resources</c> NuGet package deploys 128+ language packs
    ///    (eng, deu, fra, ita, spa, por, nld, ara, heb, vie, chi_sim, jpn,
    ///    kor, tha, …). Comes for free with <c>dotnet build</c>.
    /// 4. <c>./tessdata/</c> next to the binary (legacy / manual override)
    ///
    /// The path must exist and contain <c>{language}.traineddata</c>; otherwise
    /// we throw a clear error.
    /// </summary>
    private static string ResolveTessdataPath(string? explicitPath, string language)
    {
        var candidates = new List<string?>
        {
            explicitPath,
            Environment.GetEnvironmentVariable("NUTRIENT_TESSDATA_PATH"),
            // Where GdPicture.Resources NuGet package puts its dictionaries
            Path.Combine(AppContext.BaseDirectory, "runtimes", "any", "native"),
            Path.Combine(AppContext.BaseDirectory, "tessdata"),
        };

        foreach (var c in candidates)
        {
            if (string.IsNullOrEmpty(c)) continue;
            var withTraineddata = Path.Combine(c, $"{language}.traineddata");
            if (File.Exists(withTraineddata))
                return c.EndsWith(Path.DirectorySeparatorChar) ? c : c + Path.DirectorySeparatorChar;
        }

        var checkedDirs = string.Join(", ", candidates.Where(c => !string.IsNullOrEmpty(c)));
        throw new FileNotFoundException(
            $"Could not find {language}.traineddata in any of: [{checkedDirs}]. " +
            $"Make sure the GdPicture.Resources NuGet package is referenced " +
            $"(it ships 128+ language packs), or pass --tessdata-path / set " +
            $"NUTRIENT_TESSDATA_PATH for a custom location.");
    }

    public static OperationResult Vlm(string source, string provider = "OpenAI",
        string? outputPath = null) =>
        throw new NotSupportedException(
            "VLM extraction is part of Nutrient's cloud DWS API, not the " +
            "in-process .NET SDK. Use the Python SDK's Vision API or the DWS " +
            "HTTP client to call a VLM provider.");
}
