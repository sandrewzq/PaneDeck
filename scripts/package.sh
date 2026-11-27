#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
VERSION="${VERSION:-0.5.1}"
PUBLISH="$ROOT/artifacts/publish/osx-arm64"
APP="$ROOT/dist/PaneDeck.app"
DMG="$ROOT/dist/PaneDeck-$VERSION-arm64.dmg"

if ! command -v dotnet >/dev/null 2>&1; then
  export DOTNET_ROOT="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet/libexec}"
  export PATH="$DOTNET_ROOT:$PATH"
fi

"$ROOT/scripts/build-native.sh"
rm -rf "$PUBLISH" "$APP" "$DMG"
mkdir -p "$ROOT/dist"

dotnet publish "$ROOT/src/PaneDeck.App/PaneDeck.App.csproj" \
  -c Release \
  -r osx-arm64 \
  --self-contained true \
  -p:PublishSingleFile=false \
  -o "$PUBLISH"

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R "$PUBLISH/." "$APP/Contents/MacOS/"
cp "$ROOT/artifacts/native/libpanedeck_native.dylib" "$APP/Contents/Resources/"
cp "$ROOT/packaging/Info.plist" "$APP/Contents/Info.plist"
for lang in en zh-Hans; do
  mkdir -p "$APP/Contents/Resources/$lang.lproj"
  cp "$ROOT/packaging/InfoPlist.strings.$lang" "$APP/Contents/Resources/$lang.lproj/InfoPlist.strings"
done

plutil -lint "$APP/Contents/Info.plist"
for lang in en zh-Hans; do
  plutil -lint "$APP/Contents/Resources/$lang.lproj/InfoPlist.strings"
done
codesign --force --deep --sign - "$APP"
codesign --verify --deep --strict "$APP"

hdiutil create \
  -volname "PaneDeck" \
  -srcfolder "$APP" \
  -ov \
  -format UDZO \
  "$DMG"

echo "app: $APP"
echo "dmg: $DMG"
shasum -a 256 "$DMG"
