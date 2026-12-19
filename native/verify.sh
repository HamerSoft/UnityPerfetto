#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
BUILD_DIR="$ROOT/native/build/host"
SMOKE_BIN="$BUILD_DIR/up_smoke"

mkdir -p "$BUILD_DIR"
cmake -S "$ROOT/native" -B "$BUILD_DIR" -DCMAKE_BUILD_TYPE=Release
cmake --build "$BUILD_DIR" -j

cc -I"$ROOT/native/include" "$ROOT/native/tests/smoke.c" "$BUILD_DIR/libunityperfetto.so" -o "$SMOKE_BIN"
LD_LIBRARY_PATH="$BUILD_DIR" "$SMOKE_BIN"

ABIS=(arm64-v8a armeabi-v7a x86_64)
EXPECTED=17
missing=0
for ABI in "${ABIS[@]}"; do
  SO="$ROOT/UnityPerfettoPackage/Plugins/Android/libs/$ABI/libunityperfetto.so"
  if [[ ! -f "$SO" ]]; then
    echo "SKIP $ABI: $SO not found"
    missing=1
    continue
  fi
  COUNT=$(nm -D "$SO" | grep -c " T up_" || true)
  if [[ "$COUNT" -ne "$EXPECTED" ]]; then
    echo "ERROR $ABI: expected $EXPECTED exported up_* symbols, found $COUNT" >&2
    nm -D "$SO" | grep " T up_" || true
    exit 1
  fi
  echo "$ABI: $COUNT up_* symbols"
done

if [[ "$missing" -ne 0 ]]; then
  echo "NOTE: Android .so files missing for some ABIs (skipped symbol checks). Run native/build_android.sh to produce them." >&2
fi
