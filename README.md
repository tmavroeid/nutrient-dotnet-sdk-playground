# Nutrient .NET SDK Playground

A hands-on **CLI** for learning the [Nutrient native .NET SDK](https://www.nutrient.io/) — every feature behind a focused subcommand, plus an **MCP server** for agents.

This is the .NET twin of [`nutrient-python-sdk-playground`](../nutrient-python-sdk-playground/) — same architecture, same operation names, same JSON envelope, same exit codes. If you've used one, you know the other.

> **Heads up.** The Nutrient native .NET SDK is a license-gated NuGet package; the exact assembly + type names below (`Nutrient.Sdk`, `Document.Open`, `PdfExporter`, `PdfEditor`, `Vision`, ...) are the most plausible mirror of the Python SDK API and are likely correct, but **need a one-pass verification against the official .NET docs** once you have the SDK installed. Where the names disagree, the fix is a single edit in `src/NutrientNetSdkPlayground/Operations/*.cs` — every method already prints the equivalent `Nutrient.Sdk` snippet via `--show-code`, so you can compare the playground's invocation against your IDE's IntelliSense.

## Why this exists

1. Run `nutrient-net-sdk-play <feature>` and see the output on disk — same UX as the Python playground.
2. Pass `--show-code` and the CLI prints the **exact `Nutrient.Sdk` C# snippet** that produced it. Copy it into your own code.
3. Hand the MCP server to an agent — the tool surface mirrors the Python project so prompts transfer.

## Install

```bash
git clone https://github.com/your-org/nutrient-net-sdk-playground.git
cd nutrient-net-sdk-playground

# Build the playground
dotnet build

## Getting started

### Prerequisites

- .NET SDK 8.0 or newer (this repo is configured for .NET 10)
- Internet access to pull `GdPicture.API` from nuget.org on first restore

### One-time setup

The Nutrient .NET SDK ships as the `GdPicture.API` NuGet package and the
playground's loader uses reflection to find its types. Run the bootstrap
script once to install the package and patch `Sdk/SdkLoader.cs` to point
at the right assembly + license-manager type:

```bash
./setup-nutrient-sdk.sh
```

You're done when the script prints `"sdk_installed": true`. Re-running it
is a no-op.

### Build and run

`GdPicture.API` and `ModelContextProtocol` are normal NuGet dependencies of
the project, so the standard .NET workflow works with no flags:

```bash
dotnet build
dotnet run --project src/NutrientNetSdkPlayground -- --json info
dotnet run --project src/NutrientNetSdkPlayground -- convert word-to-pdf in.docx -o out.pdf
```

### Trial mode vs. licensed mode

Without a license key, the SDK runs in trial mode:

- A licensing banner prints on every invocation
- Output is watermarked
- Each process is time-limited to 1 hour

To switch to a real license, export your key before running:

```bash
export NUTRIENT_LICENSE_KEY="your-license-key"
dotnet run --project src/NutrientNetSdkPlayground -- --json info
# → "trial_mode": false, "watermark_on_output": false
```

Get a key at <https://my.nutrient.io/users/sign_in>.


# Optional: install as a global tool
dotnet pack
dotnet tool install --global --add-source ./src/NutrientNetSdkPlayground/bin/Release NutrientNetSdkPlayground
```

Or run directly without packing:

```bash
dotnet run --project src/NutrientNetSdkPlayground -- <subcommand> ...
```

To enable the SDK / MCP server, build with the appropriate flag:

```bash
dotnet build /p:IncludeNutrientSdk=true /p:IncludeMcp=true
```

The Nutrient .NET SDK is license-gated; without it the CLI builds cleanly but every command exits with code 4 (`SdkMissing`). [Contact Sales](https://www.nutrient.io/contact-sales/?=sdk) for a real key.

## License (trial vs. real)

```bash
cp .env.example .env
# edit .env:
#   NUTRIENT_LICENSE_KEY=                           # trial mode (watermarked)
#   NUTRIENT_LICENSE_KEY=your-real-license-key      # no watermark
```

Internally the playground does this once per process (via reflection until you NuGet-reference the package directly):

```csharp
using Nutrient.Sdk;
License.RegisterKey(Environment.GetEnvironmentVariable("NUTRIENT_LICENSE_KEY") ?? "");
```

## Verify the install

```bash
nutrient-net-sdk-play info
# sdk_installed: True
# sdk_version: ...
# trial_mode: True              ← change to False once you set NUTRIENT_LICENSE_KEY
# watermark_on_output: True
```

## Quick tour

```bash
# Conversion
nutrient-net-sdk-play convert word-to-pdf report.docx -o report.pdf
nutrient-net-sdk-play convert pdf-to-word report.pdf -o report.docx
nutrient-net-sdk-play convert pdf-to-image report.pdf -o report.png
nutrient-net-sdk-play convert markdown-to-pdf notes.md -o notes.pdf
nutrient-net-sdk-play convert to-pdfa report.pdf -o report-pdfa.pdf --conformance PdfA2B
nutrient-net-sdk-play convert to-pdfua report.pdf -o report-pdfua.pdf

# Editor
nutrient-net-sdk-play editor merge cover.pdf body.pdf -o final.pdf
nutrient-net-sdk-play editor metadata report.pdf --title "Q4 Report" --author "Ada Lovelace" -o tagged.pdf

# Extraction (returns JSON)
nutrient-net-sdk-play extract ocr scan.png -o scan.json
nutrient-net-sdk-play extract icr scan.png -o scan.json
nutrient-net-sdk-play extract vlm doc.pdf --provider OpenAI -o vlm.json
```

## Copy-paste recipes

Every recipe below is the **same C# code** the CLI runs internally — copy any block straight into your own application. Click a section to expand it.

<details>
<summary><strong>Setup &amp; license activation</strong> — register a key once at process start</summary>

```csharp
using Nutrient.Sdk;

// Empty key  → trial mode, output is watermarked.
// Real key   → watermark removed.
License.RegisterKey(Environment.GetEnvironmentVariable("NUTRIENT_LICENSE_KEY") ?? "");
```

</details>

<details>
<summary><strong>Word → PDF</strong> &nbsp;·&nbsp; <code>new PdfExporter()</code></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("report.docx");
document.Export("report.pdf", new PdfExporter());
```

</details>

<details>
<summary><strong>PDF → Word</strong> &nbsp;·&nbsp; <code>new WordExporter()</code></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("report.pdf");
document.Export("report.docx", new WordExporter());
```

</details>

<details>
<summary><strong>PDF → image</strong> &nbsp;·&nbsp; <code>new ImageExporter()</code></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("report.pdf");
document.Export("report.png", new ImageExporter());
```

</details>

<details>
<summary><strong>PDF → Markdown / HTML / Excel / PowerPoint</strong></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("report.pdf");
document.Export("report.md",   new MarkdownExporter());
document.Export("report.html", new HtmlExporter());
document.Export("report.xlsx", new SpreadsheetExporter());
document.Export("report.pptx", new PresentationExporter());
```

</details>

<details>
<summary><strong>Convert to PDF/A or PDF/UA</strong> &nbsp;·&nbsp; <code>PdfSettings.Conformance</code></summary>

```csharp
using Nutrient.Sdk;

var settings = new PdfSettings { Conformance = PdfConformance.PdfA2B };
//                                              PdfUa, PdfA1A, PdfA3U, ...

using var document = Document.Open("report.pdf");
document.Export("report-pdfa.pdf", new PdfExporter(settings));
```

</details>

<details>
<summary><strong>Merge multiple documents</strong> &nbsp;·&nbsp; <code>PdfEditor.AppendDocument()</code></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("cover.pdf");
var editor = PdfEditor.Edit(document);

foreach (var path in new[] { "body.pdf", "appendix.pdf" })
{
    using var other = Document.Open(path);
    editor.AppendDocument(other);
}

editor.Save();
editor.Close();
document.Export("final.pdf", new PdfExporter());
```

The SDK auto-converts non-PDF inputs (DOCX, PPTX, XLSX, RTF, HTML, ...) before appending.

</details>

<details>
<summary><strong>Add a blank page / reorder pages</strong> &nbsp;·&nbsp; <code>PdfEditor.Pages</code></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("report.pdf");
var editor = PdfEditor.Edit(document);

editor.Pages.AppendBlank(PdfPageSizes.A4);          // add at end
editor.Pages.InsertBlank(0, PdfPageSizes.A4);       // add at front
editor.Pages.Reorder(new[] { 2, 0, 1 });            // 0-indexed permutation

editor.Save();
editor.Close();
document.Export("report-edited.pdf", new PdfExporter());
```

</details>

<details>
<summary><strong>Edit metadata (title / author / subject / keywords)</strong></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("report.pdf");
var editor = PdfEditor.Edit(document);
var metadata = editor.Metadata;
metadata.Title = "Q4 Report";
metadata.Author = "Ada Lovelace";
metadata.Subject = "Quarterly results";
metadata.Keywords = "finance, Q4, 2026";
editor.Save();
editor.Close();
document.Export("report-tagged.pdf", new PdfExporter());
```

</details>

<details>
<summary><strong>OCR an image / scanned PDF</strong> &nbsp;·&nbsp; <code>VisionEngine.Ocr</code></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("scan.png");
document.Settings.VisionSettings.Engine = VisionEngine.Ocr;
var vision = Vision.Set(document);
string contentJson = vision.ExtractContent();

File.WriteAllText("scan.json", contentJson);
```

</details>

<details>
<summary><strong>ICR (semantic layout extraction)</strong> &nbsp;·&nbsp; <code>VisionEngine.Icr</code></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("invoice.png");
document.Settings.VisionSettings.Engine = VisionEngine.Icr;
var vision = Vision.Set(document);
string contentJson = vision.ExtractContent();
```

</details>

<details>
<summary><strong>VLM extraction (OpenAI / Claude / local)</strong> &nbsp;·&nbsp; <code>VisionEngine.Vlm</code></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("doc.pdf");
document.Settings.VisionSettings.Engine = VisionEngine.Vlm;
document.Settings.VisionSettings.VlmProvider = VlmProvider.OpenAI;
var vision = Vision.Set(document);
string contentJson = vision.ExtractContent();
```

</details>

<details>
<summary><strong>Image description via VLM</strong></summary>

```csharp
using Nutrient.Sdk;

using var document = Document.Open("photo.png");
document.Settings.VisionSettings.Engine = VisionEngine.Vlm;
document.Settings.VisionSettings.VlmProvider = VlmProvider.Claude;
document.Settings.VisionSettings.Features = VisionFeatures.ImageDescription;
var vision = Vision.Set(document);
string descriptionJson = vision.ExtractContent();
```

</details>

<details>
<summary><strong>Add a visible digital signature</strong> &nbsp;·&nbsp; <code>PdfSigner</code></summary>

```csharp
using Nutrient.Sdk;

var options = new DigitalSignatureOptions
{
    CertificatePath = "cert.p12",
    Reason = "Approval",
    Location = "Vienna",
    Appearance = new SignatureAppearance(),  // configure as needed
};

using var document = Document.Open("contract.pdf");
var signer = new PdfSigner(document);
signer.Sign(options);
document.Export("signed.pdf", new PdfExporter());
```

</details>

<details>
<summary><strong>Render a Word template with JSON data</strong></summary>

```csharp
using Nutrient.Sdk;

var data = new { customer = "Ada Lovelace", invoice_no = "INV-001", total = 1234.56 };

using var document = Document.Open("invoice-template.docx");
document.FillTemplate(data);
document.Export("invoice.pdf", new PdfExporter());
```

</details>

> Every recipe was generated by `--show-code` against the same `Operations` module that powers the CLI and the MCP server. To get the snippet for any feature you don't see here, run the corresponding command with `--show-code`.

## See the equivalent SDK code

```bash
nutrient-net-sdk-play --show-code convert word-to-pdf report.docx -o report.pdf
```

prints (to stderr) the snippet you'd write in your own application:

```csharp
using Nutrient.Sdk;

using var document = Document.Open("report.docx");
document.Export("report.pdf", new PdfExporter());
```

## For agents

Two integration paths, both backed by the same `Operations` module:

**1. CLI with `--json`**:

```bash
nutrient-net-sdk-play --json convert word-to-pdf report.docx -o report.pdf
# {"ok":true,"operation":"conversion.word_to_pdf","output_path":"...","output_size_bytes":...}
```

| Code | Meaning |
| --- | --- |
| `0` | Success |
| `1` | Generic error |
| `2` | Usage error |
| `3` | License error |
| `4` | SDK not installed |
| `5` | SDK runtime error (`NutrientException`) |
| `6` | Local file I/O error |

**2. MCP server** — every operation is also exposed as an MCP tool,
callable from any MCP client (Claude Desktop, Cowork, Cursor, …).

Inspect the tool catalog:

```bash
dotnet run --project src/NutrientNetSdkPlayground -- --list-tools
```

Register with Claude Desktop by merging this into
`~/Library/Application Support/Claude/claude_desktop_config.json` (macOS) or
`%APPDATA%\Claude\claude_desktop_config.json` (Windows):

```json
{
  "mcpServers": {
    "nutrient-net-sdk-playground": {
      "command": "dotnet",
      "args": [
        "run", "--project",
        "/absolute/path/to/nutrient-net-sdk-playground/src/NutrientNetSdkPlayground",
        "--", "mcp"
      ],
      "env": { "NUTRIENT_LICENSE_KEY": "" }
    }
  }
}
```

For faster startup, publish a self-contained binary first:

```bash
dotnet publish src/NutrientNetSdkPlayground -c Release -o ./publish
```

…then point `command` at `./publish/nutrient-net-sdk-play` with
`args: ["mcp"]`. After restarting Claude Desktop, the catalog appears as
`nutrient-net-sdk-playground.*`. Smoke-test it with: *"call `info` on
nutrient-net-sdk-playground"*.

Full agent docs in [AGENTS.md](AGENTS.md).

## Project layout

```
nutrient-net-sdk-playground/
├── NutrientNetSdkPlayground.sln
├── Directory.Build.props
├── src/NutrientNetSdkPlayground/
│   ├── Sdk/
│   │   ├── Settings.cs              # NUTRIENT_LICENSE_KEY env handling
│   │   └── SdkLoader.cs             # lazy reflective load + GdPictureLicenseManager.RegisterKEY()
│   ├── Operations/                  # one file per feature area
│   ├── Cli/Runner.cs                # JSON envelope + exit codes
│   ├── ExitCode.cs
│   ├── Program.cs                   # System.CommandLine root
│   └── McpServer.cs                 # MCP tools — every operation as an MCP tool
└── tests/NutrientNetSdkPlayground.Tests/
    ├── SettingsTests.cs
    └── SdkLoaderTests.cs
```

## License

[MIT](LICENSE)

## Links

- [Nutrient .NET](https://www.nutrient.io/) — product page
- [Get a license](https://www.nutrient.io/contact-sales/?=sdk)
- Python twin: [`../nutrient-python-sdk-playground/`](../nutrient-python-sdk-playground/)
