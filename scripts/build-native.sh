#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="$ROOT/artifacts/native"
SOURCE="$ROOT/native/PaneDeckNative/Sources/PaneDeckNative/PaneDeckNative.swift"

mkdir -p "$OUT"

SDK_PATH="$(xcrun --sdk macosx --show-sdk-path)"

xcrun --sdk macosx swiftc \
  -O \
  -swift-version 6 \
  -target arm64-apple-macos14.0 \
  -sdk "$SDK_PATH" \
  -emit-library \
  -module-name PaneDeckNative \
  -Xlinker -install_name -Xlinker @rpath/libpanedeck_native.dylib \
  -o "$OUT/libpanedeck_native.dylib" \
  "$SOURCE"

codesign --force --sign - "$OUT/libpanedeck_native.dylib"

lipo -info "$OUT/libpanedeck_native.dylib"
echo "native library: $OUT/libpanedeck_native.dylib"
