#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

if ! command -v dotnet >/dev/null 2>&1; then
  export DOTNET_ROOT="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet/libexec}"
  export PATH="$DOTNET_ROOT:$PATH"
fi

dotnet build "$ROOT/src/PaneDeck.App/PaneDeck.App.csproj" -c Debug
exec dotnet run --project "$ROOT/src/PaneDeck.App/PaneDeck.App.csproj" -c Debug --no-build
