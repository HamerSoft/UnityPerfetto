#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
NDK="${ANDROID_NDK_HOME:-${NDK:-}}"
if [[ -z "$NDK" ]]; then
  if [[ -n "${ANDROID_HOME:-}" && -d "${ANDROID_HOME}/ndk" ]]; then
    NDK="$(ls -1d "${ANDROID_HOME}/ndk"/* 2>/dev/null | sort | tail -n1 || true)"
  elif [[ -d "$HOME/Android/Sdk/ndk" ]]; then
    NDK="$(ls -1d "$HOME/Android/Sdk/ndk"/* 2>/dev/null | sort | tail -n1 || true)"
  fi
fi
if [[ -z "$NDK" || ! -d "$NDK" ]]; then
  echo "Android NDK not found. Set ANDROID_NDK_HOME (or ANDROID_HOME/ndk)." >&2
  exit 1
fi

ABIS=(arm64-v8a armeabi-v7a x86_64)
for ABI in "${ABIS[@]}"; do
  BUILD_DIR="$ROOT/native/build/android-$ABI"
  cmake -S "$ROOT/native" -B "$BUILD_DIR" \
    -DCMAKE_TOOLCHAIN_FILE="$NDK/build/cmake/android.toolchain.cmake" \
    -DANDROID_ABI="$ABI" \
    -DANDROID_PLATFORM=android-24 \
    -DCMAKE_BUILD_TYPE=Release
  cmake --build "$BUILD_DIR" --config Release -j

  SRC="$BUILD_DIR/libunityperfetto.so"
  if [[ ! -f "$SRC" ]]; then
    echo "Missing build output: $SRC" >&2
    exit 1
  fi

  mkdir -p "$ROOT/UnityPerfettoPackage/Plugins/Android/libs/$ABI" \
           "$ROOT/UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/$ABI"
  PKG_SO="$ROOT/UnityPerfettoPackage/Plugins/Android/libs/$ABI/libunityperfetto.so"
  JNI_SO="$ROOT/UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/$ABI/libunityperfetto.so"
  cp -f "$SRC" "$PKG_SO"
  cp -f "$SRC" "$JNI_SO"

  # NDK's Release toolchain keeps DWARF by default; strip debug info only so
  # exported dynamic symbols remain available to P/Invoke and JNI.
  STRIP=""
  for candidate in "$NDK"/toolchains/llvm/prebuilt/*/bin/llvm-strip; do
    if [[ -e "$candidate" ]]; then
      STRIP="$candidate"
      break
    fi
  done
  if [[ -n "$STRIP" ]]; then
    "$STRIP" --strip-debug "$PKG_SO" "$JNI_SO"
  else
    echo "WARNING: llvm-strip not found; shipping unstripped libraries" >&2
  fi

  echo "copied $ABI -> package + android jniLibs"
done
