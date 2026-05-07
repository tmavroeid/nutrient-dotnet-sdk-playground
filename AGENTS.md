# AGENTS.md — using nutrient-net-sdk-playground from an agent

This file is the entry point for AI agents. The .NET twin of `nutrient-python-sdk-playground`.

## Configuration (env)

| Variable | Purpose |
| --- | --- |
| `NUTRIENT_LICENSE_KEY` | Empty (or unset) ⇒ trial mode (watermark on outputs). Real key ⇒ no watermark. |

## Path 1: CLI with `--json`

```bash
nutrient-net-sdk-play --json convert word-to-pdf report.docx -o report.pdf
# {"ok":true,"operation":"conversion.word_to_pdf","output_path":"/abs/.../report.pdf",
#  "output_size_bytes":54213,"json_result":null}
```

Add `--show-code` to embed the equivalent `Nutrient.Sdk` C# snippet in the envelope.

### Exit codes

| Code | Meaning |
| --- | --- |
| `0` | Success |
| `1` | Generic error |
| `2` | Usage error |
| `3` | License error |
| `4` | `Nutrient.Sdk` not installed / not loadable |
| `5` | SDK runtime error (`NutrientException` / `VisionException`) |
| `6` | Local file I/O error |

### CLI command catalog

| Command | Purpose |
| --- | --- |
| `convert word-to-pdf SRC -o OUT` | DOCX → PDF |
| `convert pdf-to-word SRC -o OUT` | PDF → DOCX |
| `convert powerpoint-to-pdf SRC -o OUT` | PPTX → PDF |
| `convert excel-to-pdf SRC -o OUT` | XLSX → PDF |
| `convert markdown-to-pdf SRC -o OUT` | MD → PDF |
| `convert pdf-to-markdown SRC -o OUT` | PDF → MD |
| `convert pdf-to-html SRC -o OUT` | PDF → HTML |
| `convert pdf-to-image SRC -o OUT` | PDF → image |
| `convert to-pdfa SRC --conformance PdfA2B -o OUT` | PDF/A conversion |
| `convert to-pdfua SRC -o OUT` | PDF/UA conversion |
| `editor merge A.pdf B.pdf [...] -o OUT` | Merge documents |
| `editor metadata SRC --title ... --author ... -o OUT` | Update metadata |
| `extract ocr SRC [-o JSON]` | OCR (fast, word-level) |
| `extract icr SRC [-o JSON]` | ICR (semantic layout) |
| `extract vlm SRC --provider OpenAI [-o JSON]` | VLM extraction |
| `info` | License + SDK status |

## Path 2: MCP server

Build with `IncludeMcp=true`:

```bash
dotnet build /p:IncludeMcp=true
```

The MCP tool surface mirrors `nutrient-python-sdk-playground` 1:1 — same names, same parameter shapes, same envelope. Agent prompts transfer between the two without changes.

Sample Claude Desktop / Claude Code config:

```json
{
  "mcpServers": {
    "nutrient-net-sdk-playground": {
      "command": "nutrient-net-sdk-mcp",
      "env": {
        "NUTRIENT_LICENSE_KEY": "your-license-key"
      }
    }
  }
}
```

## Tips for agents

1. Always pass `--json` to the CLI. Output becomes one parseable line.
2. Add `--show-code` once per new operation to learn the underlying `Nutrient.Sdk` C# snippet.
3. `info` first — if `sdk_installed` is false, exit early with code 4. If `trial_mode` is true, expect watermarked outputs.
4. `extract ocr` is the cheapest extraction; `extract vlm` uses external providers and may incur latency or cost.
5. Files referenced by tools must be local paths the process can read.
