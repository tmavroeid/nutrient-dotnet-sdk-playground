// MCP server entry point. Compile with `IncludeMcp=true` to enable.
//
// Run with:
//     dotnet run --project src/NutrientNetSdkPlayground -- --mcp
// or expose as a separate command-line tool by setting IncludeMcp in the
// .csproj's PropertyGroup and registering a new ToolCommandName.
//
// The MCP tool surface mirrors the operations module 1:1 — same names,
// same parameters as the Python project's MCP server, so agent prompts
// transfer between the two.

#if INCLUDE_MCP
using System.Text.Json;
using ModelContextProtocol.Server;
using NutrientNetSdkPlayground.Operations;

namespace NutrientNetSdkPlayground;

[McpServerToolType]
public static class NutrientMcpTools
{
    [McpServerTool, System.ComponentModel.Description("License + SDK status snapshot.")]
    public static object Info() => Sdk.SdkLoader.Get().Status();

    [McpServerTool, System.ComponentModel.Description("Convert .docx to PDF.")]
    public static OperationResult ConvertWordToPdf(string source, string outputPath = "out.pdf")
        => ConversionOps.WordToPdf(source, outputPath);

    [McpServerTool, System.ComponentModel.Description("Convert PDF to .docx.")]
    public static OperationResult ConvertPdfToWord(string source, string outputPath = "out.docx")
        => ConversionOps.PdfToWord(source, outputPath);

    [McpServerTool, System.ComponentModel.Description("Merge two or more documents into a single PDF.")]
    public static OperationResult Merge(string[] sources, string outputPath = "merged.pdf")
        => EditorOps.Merge(sources, outputPath);

    [McpServerTool, System.ComponentModel.Description("OCR an image / scanned PDF.")]
    public static OperationResult ExtractWithOcr(string source, string? outputPath = null)
        => ExtractionOps.Ocr(source, outputPath);

    [McpServerTool, System.ComponentModel.Description("ICR semantic layout extraction.")]
    public static OperationResult ExtractWithIcr(string source, string? outputPath = null)
        => ExtractionOps.Icr(source, outputPath);

    [McpServerTool, System.ComponentModel.Description("VLM extraction (OpenAI / Claude / local).")]
    public static OperationResult ExtractWithVlm(
        string source, string provider = "OpenAI", string? outputPath = null)
        => ExtractionOps.Vlm(source, provider, outputPath);
}
#endif
