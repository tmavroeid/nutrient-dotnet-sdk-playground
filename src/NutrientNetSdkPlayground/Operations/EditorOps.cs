using NutrientNetSdkPlayground.Sdk;

namespace NutrientNetSdkPlayground.Operations;

/// <summary>
/// PDF editor operations: merge, metadata.
///
/// All operations route through <see cref="GdPictureRefl"/> so the playground
/// compiles without the GdPicture .NET SDK; types resolve at runtime.
/// </summary>
public static class EditorOps
{
    public static OperationResult Merge(IReadOnlyList<string> sources, string output)
    {
        if (sources.Count < 2)
            throw new ArgumentException("merge requires at least two source files");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);

        // GdPicturePDF.MergeDocuments(string[] SrcDocPath, string DstDoc) — instance.
        var pdfType = GdPictureRefl.Type("GdPicture14.GdPicturePDF");
        var pdf = GdPictureRefl.New(pdfType);
        try
        {
            var status = GdPictureRefl.Method(
                pdfType, "MergeDocuments", typeof(string[]), typeof(string))
                .Invoke(pdf, new object?[] { sources.ToArray(), output });
            GdPictureRefl.EnsureOk(status, "MergeDocuments");
        }
        finally
        {
            (pdf as IDisposable)?.Dispose();
        }

        var quoted = string.Join(", ", sources.Select(p => $"\"{p}\""));
        var code = $$"""
            using GdPicture14;

            using var pdf = new GdPicturePDF();
            var status = pdf.MergeDocuments(new[] { {{quoted}} }, "{{output}}");
            if (status != GdPictureStatus.OK) throw new Exception(status.ToString());
            """;

        return new OperationResult(
            Ok: true,
            Operation: "editor.merge",
            OutputPath: Path.GetFullPath(output),
            OutputSizeBytes: new FileInfo(output).Length,
            Code: code);
    }

    public static OperationResult EditMetadata(
        string source,
        string output,
        string? title = null,
        string? author = null,
        string? subject = null,
        string? keywords = null)
    {
        if (title is null && author is null && subject is null && keywords is null)
            throw new ArgumentException(
                "edit-metadata: pass at least one of title/author/subject/keywords");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);

        GdPictureRefl.WithPdf(source, (pdf, pdfType) =>
        {
            // GdPicturePDF.SetTitle/SetAuthor/SetSubject/SetKeywords are void instance.
            if (title is not null)
                GdPictureRefl.Method(pdfType, "SetTitle", typeof(string)).Invoke(pdf, new object?[] { title });
            if (author is not null)
                GdPictureRefl.Method(pdfType, "SetAuthor", typeof(string)).Invoke(pdf, new object?[] { author });
            if (subject is not null)
                GdPictureRefl.Method(pdfType, "SetSubject", typeof(string)).Invoke(pdf, new object?[] { subject });
            if (keywords is not null)
                GdPictureRefl.Method(pdfType, "SetKeywords", typeof(string)).Invoke(pdf, new object?[] { keywords });

            // SaveToFile(string)
            var status = GdPictureRefl.Method(pdfType, "SaveToFile", typeof(string))
                .Invoke(pdf, new object?[] { output });
            GdPictureRefl.EnsureOk(status, "SaveToFile");
        });

        var assigns = new List<string>();
        if (title is not null) assigns.Add($"pdf.SetTitle(\"{title}\");");
        if (author is not null) assigns.Add($"pdf.SetAuthor(\"{author}\");");
        if (subject is not null) assigns.Add($"pdf.SetSubject(\"{subject}\");");
        if (keywords is not null) assigns.Add($"pdf.SetKeywords(\"{keywords}\");");

        var code = $$"""
            using GdPicture14;

            using var pdf = new GdPicturePDF();
            pdf.LoadFromFile("{{source}}", false);
            {{string.Join("\n            ", assigns)}}
            pdf.SaveToFile("{{output}}");
            """;

        return new OperationResult(
            Ok: true,
            Operation: "editor.edit_metadata",
            OutputPath: Path.GetFullPath(output),
            OutputSizeBytes: new FileInfo(output).Length,
            Code: code);
    }
}
