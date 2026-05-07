#!/usr/bin/env bash
# setup-nutrient-sdk.sh
#
# Automated wiring of the Nutrient .NET SDK into nutrient-net-sdk-playground.
#
# What it does, in order:
#   1. Probes nuget.org for likely Nutrient .NET package ids
#   2. If none are public, asks once for a private feed URL (with optional API key)
#      and re-probes against that feed
#   3. Patches Directory.Build.props / csproj to use whatever package id won
#   4. Builds with /p:IncludeNutrientSdk=true /p:IncludeMcp=true
#   5. Runs `dotnet run -- info` and asserts sdk_installed: True
#
# Usage (from inside the playground repo):
#   chmod +x setup-nutrient-sdk.sh
#   ./setup-nutrient-sdk.sh                        # interactive
#   NUTRIENT_LICENSE_KEY=xxx ./setup-nutrient-sdk.sh   # also activate the license

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CSPROJ="$REPO_ROOT/src/NutrientNetSdkPlayground/NutrientNetSdkPlayground.csproj"
PROPS="$REPO_ROOT/Directory.Build.props"
SDK_LOADER="$REPO_ROOT/src/NutrientNetSdkPlayground/Sdk/SdkLoader.cs"

if [[ ! -f "$CSPROJ" ]]; then
  echo "error: $CSPROJ not found. Run this script from the repo root." >&2
  exit 1
fi

# ---------------------------------------------------------------------------
# 1. Probe public NuGet for likely package ids.
# ---------------------------------------------------------------------------

CANDIDATES=(
  "GdPicture.API"
  "Nutrient.Sdk"
  "Nutrient.NET"
  "Nutrient"
  "PSPDFKit"
  "PSPDFKit.NET"
  "PSPDFKit.Sdk"
)

# Per-package runtime namespace (used for Assembly.Load + namespace rewriting in
# SdkLoader.cs). Nutrient .NET ships as GdPicture.API but its types live in the
# GdPicture14 namespace, so the package id and assembly name don't match.
# Implemented as a case statement instead of `declare -A` so this works on
# stock macOS bash 3.2.
runtime_ns_for() {
  case "$1" in
    "GdPicture.API") echo "GdPicture14" ;;
    "Nutrient.Sdk")  echo "Nutrient.Sdk" ;;
    "Nutrient.NET")  echo "Nutrient" ;;
    "Nutrient")      echo "Nutrient" ;;
    "PSPDFKit")      echo "PSPDFKit" ;;
    "PSPDFKit.NET")  echo "PSPDFKit" ;;
    "PSPDFKit.Sdk")  echo "PSPDFKit" ;;
    *)               echo "$1" ;;
  esac
}

probe_feed() {
  local feed="$1"
  local pkg
  for pkg in "${CANDIDATES[@]}"; do
    # `dotnet package search` is .NET 9+; fall back to a NuGet HTTP probe.
    if dotnet package search "$pkg" --source "$feed" --exact-match 2>/dev/null \
        | grep -qi "$pkg"; then
      echo "$pkg"
      return 0
    fi
    if curl -fsSL "https://api.nuget.org/v3-flatcontainer/${pkg,,}/index.json" \
        >/dev/null 2>&1 && [[ "$feed" == *"nuget.org"* ]]; then
      echo "$pkg"
      return 0
    fi
  done
  return 1
}

echo "==> Probing public nuget.org for Nutrient packages..."
PUBLIC_FEED="https://api.nuget.org/v3/index.json"
PACKAGE_ID=""
if PACKAGE_ID="$(probe_feed "$PUBLIC_FEED")"; then
  WINNING_FEED="$PUBLIC_FEED"
  echo "    found: $PACKAGE_ID on nuget.org"
else
  echo "    not on public nuget.org."
  echo
  echo "Nutrient's .NET SDK is typically distributed via a private feed."
  read -r -p "Private feed URL (or press Enter to abort and check docs): " PRIVATE_FEED
  if [[ -z "$PRIVATE_FEED" ]]; then
    cat <<'EOF'

Stopped. Two options to find the right package id and feed:

  1. Email sales@nutrient.io and ask for the .NET NuGet feed URL.
  2. Check https://www.nutrient.io/guides/dotnet/ for the current package id.

Once you have them, re-run this script with the feed URL, or:

  dotnet nuget add source <FEED_URL> -n nutrient
  dotnet add src/NutrientNetSdkPlayground package <PACKAGE_ID>
EOF
    exit 1
  fi
  read -r -p "Feed API key (optional, press Enter to skip): " FEED_KEY || true

  if ! dotnet nuget list source 2>/dev/null | grep -q "$PRIVATE_FEED"; then
    if [[ -n "${FEED_KEY:-}" ]]; then
      dotnet nuget add source "$PRIVATE_FEED" -n nutrient \
        --username apikey --password "$FEED_KEY" --store-password-in-clear-text
    else
      dotnet nuget add source "$PRIVATE_FEED" -n nutrient
    fi
  fi

  echo "==> Probing private feed..."
  if PACKAGE_ID="$(probe_feed "$PRIVATE_FEED")"; then
    WINNING_FEED="$PRIVATE_FEED"
    echo "    found: $PACKAGE_ID"
  else
    echo "error: none of the candidate package ids were found on the private feed." >&2
    echo "       candidates tried: ${CANDIDATES[*]}" >&2
    echo "       run \`dotnet package search Nutrient --source $PRIVATE_FEED\`" >&2
    exit 1
  fi
fi

# ---------------------------------------------------------------------------
# 2. Patch the csproj if the package id isn't Nutrient.Sdk.
# ---------------------------------------------------------------------------

RUNTIME_NAMESPACE="$(runtime_ns_for "$PACKAGE_ID")"

if [[ "$PACKAGE_ID" != "Nutrient.Sdk" ]]; then
  echo "==> Patching $CSPROJ: Nutrient.Sdk -> $PACKAGE_ID"
  sed -i.bak "s|Include=\"Nutrient\\.Sdk\"|Include=\"$PACKAGE_ID\"|g" "$CSPROJ"
  rm -f "$CSPROJ.bak"

  # SdkLoader.cs uses Assembly.Load("Nutrient.Sdk") and types under the
  # "Nutrient.Sdk.*" namespace. For GdPicture.API the runtime namespace is
  # GdPicture14, so we rewrite both — getting either wrong leaves
  # sdk_installed: false even after a successful build.
  if [[ -f "$SDK_LOADER" ]]; then
    echo "==> Patching $SDK_LOADER: assembly -> $RUNTIME_NAMESPACE, namespace -> $RUNTIME_NAMESPACE"
    sed -i.bak "s|Assembly\\.Load(\"Nutrient\\.Sdk\")|Assembly.Load(\"$RUNTIME_NAMESPACE\")|g" "$SDK_LOADER"
    sed -i.bak "s|\"Nutrient\\.Sdk\\.|\"${RUNTIME_NAMESPACE}.|g" "$SDK_LOADER"
    rm -f "$SDK_LOADER.bak"
  fi
fi

# ---------------------------------------------------------------------------
# 3. Build with the SDK + MCP enabled.
# ---------------------------------------------------------------------------

echo "==> Restoring + building (IncludeNutrientSdk=true, IncludeMcp=true)..."
dotnet restore "$CSPROJ" /p:IncludeNutrientSdk=true /p:IncludeMcp=true
dotnet build   "$CSPROJ" /p:IncludeNutrientSdk=true /p:IncludeMcp=true -c Debug

# ---------------------------------------------------------------------------
# 4. Verify.
# ---------------------------------------------------------------------------

echo "==> Verifying with \`info\`..."
INFO_OUT="$(dotnet run --project "$CSPROJ" \
  /p:IncludeNutrientSdk=true /p:IncludeMcp=true \
  -- --json info 2>&1 | tail -n 1)"

echo "$INFO_OUT"

if echo "$INFO_OUT" | grep -q '"sdk_installed": *true'; then
  echo
  echo "Nutrient .NET SDK wired up. Package: $PACKAGE_ID  Feed: $WINNING_FEED"
  if [[ -n "${NUTRIENT_LICENSE_KEY:-}" ]]; then
    echo "License key picked up from env. trial_mode should be false above."
  else
    echo "Tip: export NUTRIENT_LICENSE_KEY=... to leave trial mode."
  fi
  exit 0
else
  echo
  echo "Build succeeded but sdk_installed is still false."
  echo "Most likely the runtime assembly name differs from \"$PACKAGE_ID\"."
  echo "Inspect with:"
  echo "  dotnet list $CSPROJ package"
  echo "  ls src/NutrientNetSdkPlayground/bin/Debug/*/Nutrient*.dll  2>/dev/null || true"
  echo "Then update Assembly.Load(...) in SdkLoader.cs to match the dll name."
  exit 2
fi
