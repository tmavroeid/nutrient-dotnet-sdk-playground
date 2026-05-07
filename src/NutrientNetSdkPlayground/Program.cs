using System.CommandLine;
using System.Text.Json;
using NutrientNetSdkPlayground;
using NutrientNetSdkPlayground.Cli;
using NutrientNetSdkPlayground.Operations;
using NutrientNetSdkPlayground.Sdk;

// ---------------------------------------------------------------------------
// Root command + global flags
// ---------------------------------------------------------------------------

var jsonOpt = new Option<bool>("--json", "Emit a JSON envelope on stdout.");
var quietOpt = new Option<bool>("--quiet", "Print only the resulting path / JSON.");
var showCodeOpt = new Option<bool>(
    "--show-code",
    "Print the equivalent Nutrient.Sdk C# snippet for the operation.");

var root = new RootCommand(
    "Nutrient .NET SDK Playground — explore the native Nutrient .NET SDK from the CLI. "
    + "Every operation runs in-process via Nutrient.Sdk (no DWS, no Document Engine).");
root.AddGlobalOption(jsonOpt);
root.AddGlobalOption(quietOpt);
root.AddGlobalOption(showCodeOpt);

Runner.Flags Flags(System.CommandLine.Invocation.InvocationContext ctx) =>
    new(ctx.ParseResult.GetValueForOption(jsonOpt),
        ctx.ParseResult.GetValueForOption(quietOpt),
        ctx.ParseResult.GetValueForOption(showCodeOpt));

// ---------------------------------------------------------------------------
// info
// ---------------------------------------------------------------------------

var info = new Command("info", "Show license / SDK status.");
info.SetHandler(ctx =>
{
    var status = SdkLoader.Get().Status();
    var flags = Flags(ctx);
    if (flags.Json)
    {
        var envelope = new Dictionary<string, object?>(status) { ["ok"] = true, ["command"] = "info" };
        Console.WriteLine(JsonSerializer.Serialize(envelope));
        return;
    }
    foreach (var (k, v) in status) Console.WriteLine($"{k}: {v}");
});
root.AddCommand(info);

// ---------------------------------------------------------------------------
// convert
// ---------------------------------------------------------------------------

var convert = new Command("convert", "Convert documents between formats.");
root.AddCommand(convert);

void AddConvertCommand(string name, string description, Func<string, string, OperationResult> op,
    string defaultOutput)
{
    var cmd = new Command(name, description);
    var sourceArg = new Argument<FileInfo>("source");
    var outputOpt = new Option<FileInfo>(new[] { "-o", "--output" }, () => new FileInfo(defaultOutput));
    cmd.AddArgument(sourceArg);
    cmd.AddOption(outputOpt);
    cmd.SetHandler(ctx =>
    {
        var src = ctx.ParseResult.GetValueForArgument(sourceArg);
        var outp = ctx.ParseResult.GetValueForOption(outputOpt)!;
        ctx.ExitCode = Runner.Run(Flags(ctx), () => op(src.FullName, outp.FullName));
    });
    convert.AddCommand(cmd);
}

AddConvertCommand("word-to-pdf", "Convert .docx to PDF.", ConversionOps.WordToPdf, "out.pdf");
AddConvertCommand("pdf-to-word", "Convert PDF to .docx.", ConversionOps.PdfToWord, "out.docx");
AddConvertCommand("powerpoint-to-pdf", "Convert .pptx to PDF.", ConversionOps.PowerPointToPdf, "out.pdf");
AddConvertCommand("excel-to-pdf", "Convert .xlsx to PDF.", ConversionOps.ExcelToPdf, "out.pdf");
AddConvertCommand("markdown-to-pdf", "Render Markdown as PDF.", ConversionOps.MarkdownToPdf, "out.pdf");
AddConvertCommand("pdf-to-image", "Render each PDF page as PNG (multi-page PDFs produce <name>-N.png).",
    (s, o) => ConversionOps.PdfToImage(s, o), "out.png");
AddConvertCommand("pdf-to-markdown", "Convert PDF to Markdown.", ConversionOps.PdfToMarkdown, "out.md");
AddConvertCommand("pdf-to-html", "Convert PDF to HTML.", ConversionOps.PdfToHtml, "out.html");

var toPdfA = new Command("to-pdfa", "Convert any input to PDF/A.");
{
    var sourceArg = new Argument<FileInfo>("source");
    var outOpt = new Option<FileInfo>(new[] { "-o", "--output" }, () => new FileInfo("out.pdf"));
    var conformanceOpt = new Option<string>(
        "--conformance", () => "PdfA2B",
        "PdfConformance member (PdfA1A, PdfA2B, PdfA3U, PdfUa, ...).");
    toPdfA.AddArgument(sourceArg);
    toPdfA.AddOption(outOpt);
    toPdfA.AddOption(conformanceOpt);
    toPdfA.SetHandler(ctx =>
    {
        var src = ctx.ParseResult.GetValueForArgument(sourceArg);
        var outp = ctx.ParseResult.GetValueForOption(outOpt)!;
        var conf = ctx.ParseResult.GetValueForOption(conformanceOpt)!;
        ctx.ExitCode = Runner.Run(Flags(ctx),
            () => ConversionOps.ToPdfA(src.FullName, outp.FullName, conf));
    });
    convert.AddCommand(toPdfA);
}

var toPdfUa = new Command("to-pdfua", "Convert any input to PDF/UA.");
{
    var sourceArg = new Argument<FileInfo>("source");
    var outOpt = new Option<FileInfo>(new[] { "-o", "--output" }, () => new FileInfo("out.pdf"));
    toPdfUa.AddArgument(sourceArg);
    toPdfUa.AddOption(outOpt);
    toPdfUa.SetHandler(ctx =>
    {
        var src = ctx.ParseResult.GetValueForArgument(sourceArg);
        var outp = ctx.ParseResult.GetValueForOption(outOpt)!;
        ctx.ExitCode = Runner.Run(Flags(ctx),
            () => ConversionOps.ToPdfUa(src.FullName, outp.FullName));
    });
    convert.AddCommand(toPdfUa);
}

// ---------------------------------------------------------------------------
// editor
// ---------------------------------------------------------------------------

var editor = new Command("editor", "Edit PDF documents (merge, metadata).");
root.AddCommand(editor);

var merge = new Command("merge", "Merge two or more documents into a single PDF.");
{
    var sourcesArg = new Argument<FileInfo[]>("sources") { Arity = ArgumentArity.OneOrMore };
    var outOpt = new Option<FileInfo>(new[] { "-o", "--output" }, () => new FileInfo("merged.pdf"));
    merge.AddArgument(sourcesArg);
    merge.AddOption(outOpt);
    merge.SetHandler(ctx =>
    {
        var srcs = ctx.ParseResult.GetValueForArgument(sourcesArg).Select(f => f.FullName).ToList();
        var outp = ctx.ParseResult.GetValueForOption(outOpt)!;
        ctx.ExitCode = Runner.Run(Flags(ctx),
            () => EditorOps.Merge(srcs, outp.FullName));
    });
    editor.AddCommand(merge);
}

var metadata = new Command("metadata", "Update PDF metadata (title/author/subject/keywords).");
{
    var sourceArg = new Argument<FileInfo>("source");
    var outOpt = new Option<FileInfo>(new[] { "-o", "--output" }, () => new FileInfo("with-metadata.pdf"));
    var titleOpt = new Option<string?>("--title");
    var authorOpt = new Option<string?>("--author");
    var subjectOpt = new Option<string?>("--subject");
    var keywordsOpt = new Option<string?>("--keywords");
    metadata.AddArgument(sourceArg);
    metadata.AddOption(outOpt);
    metadata.AddOption(titleOpt);
    metadata.AddOption(authorOpt);
    metadata.AddOption(subjectOpt);
    metadata.AddOption(keywordsOpt);
    metadata.SetHandler(ctx =>
    {
        var src = ctx.ParseResult.GetValueForArgument(sourceArg);
        var outp = ctx.ParseResult.GetValueForOption(outOpt)!;
        ctx.ExitCode = Runner.Run(Flags(ctx), () => EditorOps.EditMetadata(
            src.FullName, outp.FullName,
            ctx.ParseResult.GetValueForOption(titleOpt),
            ctx.ParseResult.GetValueForOption(authorOpt),
            ctx.ParseResult.GetValueForOption(subjectOpt),
            ctx.ParseResult.GetValueForOption(keywordsOpt)));
    });
    editor.AddCommand(metadata);
}

// ---------------------------------------------------------------------------
// extract
// ---------------------------------------------------------------------------

var extract = new Command("extract", "Run OCR / ICR / VLM extraction.");
root.AddCommand(extract);

void AddExtract(string name, string description, Func<string, string?, OperationResult> op)
{
    var cmd = new Command(name, description);
    var sourceArg = new Argument<FileInfo>("source");
    var outOpt = new Option<FileInfo?>(new[] { "-o", "--output" });
    cmd.AddArgument(sourceArg);
    cmd.AddOption(outOpt);
    cmd.SetHandler(ctx =>
    {
        var src = ctx.ParseResult.GetValueForArgument(sourceArg);
        var outp = ctx.ParseResult.GetValueForOption(outOpt);
        ctx.ExitCode = Runner.Run(Flags(ctx), () => op(src.FullName, outp?.FullName));
    });
    extract.AddCommand(cmd);
}

// `extract ocr` has extra options (language, dpi, tessdata-path) so we wire
// it manually instead of via AddExtract.
var ocrCmd = new Command("ocr", "OCR a scanned PDF (Tesseract; defaults: lang=eng, dpi=200).");
{
    var sourceArg = new Argument<FileInfo>("source");
    var outOpt = new Option<FileInfo?>(new[] { "-o", "--output" });
    var langOpt = new Option<string>("--language", () => "eng",
        "Tesseract language code (eng, deu, fra, …). Requires the matching .traineddata file.");
    var dpiOpt = new Option<float>("--dpi", () => 200f, "DPI used to render pages for OCR.");
    var tessdataOpt = new Option<string?>("--tessdata-path",
        "Directory containing {language}.traineddata. Falls back to NUTRIENT_TESSDATA_PATH " +
        "or ~/.nutrient-tessdata/. Run scripts/bootstrap-tessdata.sh to download.");
    ocrCmd.AddArgument(sourceArg);
    ocrCmd.AddOption(outOpt);
    ocrCmd.AddOption(langOpt);
    ocrCmd.AddOption(dpiOpt);
    ocrCmd.AddOption(tessdataOpt);
    ocrCmd.SetHandler(ctx =>
    {
        var src = ctx.ParseResult.GetValueForArgument(sourceArg);
        var outp = ctx.ParseResult.GetValueForOption(outOpt);
        var lang = ctx.ParseResult.GetValueForOption(langOpt)!;
        var dpi = ctx.ParseResult.GetValueForOption(dpiOpt);
        var tess = ctx.ParseResult.GetValueForOption(tessdataOpt);
        ctx.ExitCode = Runner.Run(Flags(ctx),
            () => ExtractionOps.Ocr(src.FullName, outp?.FullName, lang, dpi, tess));
    });
    extract.AddCommand(ocrCmd);
}

AddExtract("icr", "ICR — not supported by the in-process .NET SDK (cloud only).",
    (s, o) => ExtractionOps.Icr(s, o));

var vlm = new Command("vlm", "VLM extraction (provider-selectable).");
{
    var sourceArg = new Argument<FileInfo>("source");
    var providerOpt = new Option<string>("--provider", () => "OpenAI");
    var outOpt = new Option<FileInfo?>(new[] { "-o", "--output" });
    vlm.AddArgument(sourceArg);
    vlm.AddOption(providerOpt);
    vlm.AddOption(outOpt);
    vlm.SetHandler(ctx =>
    {
        var src = ctx.ParseResult.GetValueForArgument(sourceArg);
        var provider = ctx.ParseResult.GetValueForOption(providerOpt)!;
        var outp = ctx.ParseResult.GetValueForOption(outOpt);
        ctx.ExitCode = Runner.Run(Flags(ctx),
            () => ExtractionOps.Vlm(src.FullName, provider, outp?.FullName));
    });
    extract.AddCommand(vlm);
}

// ---------------------------------------------------------------------------
// probe — reflective diagnostics over the loaded GdPicture assemblies.
// Useful when porting against a new SDK version or when reflection drifts.
// ---------------------------------------------------------------------------

var probe = new Command("probe", "Inspect a GdPicture type by full name and dump its public surface.");
{
    var typeArg = new Argument<string>("type-name",
        "Full name (e.g. GdPicture14.GdPicturePDF) or short name (e.g. GdPicturePDF).");
    var inheritedOpt = new Option<bool>("--inherited",
        () => false, "Include inherited members.");
    probe.AddArgument(typeArg);
    probe.AddOption(inheritedOpt);
    probe.SetHandler(ctx =>
    {
        var name = ctx.ParseResult.GetValueForArgument(typeArg);
        var inherited = ctx.ParseResult.GetValueForOption(inheritedOpt);
        ctx.ExitCode = Runner.Run(Flags(ctx), () => DiagnosticOps.ProbeType(name, inherited));
    });
    root.AddCommand(probe);
}

var findTypes = new Command("find-types",
    "List GdPicture types whose name contains a substring.");
{
    var subArg = new Argument<string>("substring");
    findTypes.AddArgument(subArg);
    findTypes.SetHandler(ctx =>
    {
        var sub = ctx.ParseResult.GetValueForArgument(subArg);
        ctx.ExitCode = Runner.Run(Flags(ctx), () => DiagnosticOps.FindTypes(sub));
    });
    root.AddCommand(findTypes);
}

// ---------------------------------------------------------------------------
// dispatch
// ---------------------------------------------------------------------------

return await root.InvokeAsync(args);
