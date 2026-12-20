# Android JNI/Kotlin AAR Bindings Design

## Intent

Add the Android-host half of the UnityPerfetto bindings: an installable `:perfetto-bindings` Android library module (AAR) that exposes the same tracing primitives as the C# package, backed by the existing native `up_*` C API. This lets an Android/UaaL host start and end trace work in the same process as Unity.

## Goals

- Add `:perfetto-bindings` to `UnityPerfettoAndroid/` with namespace `com.hamersoft.unityperfetto`, `minSdk 24`, and ABIs `arm64-v8a`, `armeabi-v7a`, `x86_64`.
- Compile the existing native C core and a new `unityperfetto_jni.cpp` directly from the module's CMake (`src/main/cpp/CMakeLists.txt`) into a single `libunityperfetto.so`.
- Provide Kotlin `object Perfetto` mirroring the C# surface: `init/shutdown/isInitialized`, `startSession/stopSession/stopSessionToFile`, `beginSlice/endSlice/trace`, `instant`, `counter` (Long/Double), `beginAsync/endAsync`, `nextFlowId`, `setThreadName`, `lastError`.
- Wire `settings.gradle.kts` and `app/build.gradle.kts`; `:perfetto-bindings:assembleDebug` builds.

## Non-goals / Anti-goals

- Android instrumentation tests (separate card) and release-workflow AAR attachment (later card).
- Changing the native C API, Perfetto category set, or C# bindings.
- UI/demo changes in the host app beyond adding the module dependency.

## Constraints

- Android only; one process, one shared native library. Fixed categories: `default`, `unity`, `android`, `cpu`, `frame`.
- JNI uses `JNIEXPORT` / `extern "C"` names matching the Kotlin object's `@JvmStatic` external methods; no exceptions cross the ABI.
- `System.loadLibrary("unityperfetto")` loads the library built by `externalNativeBuild`.
- Kotlin enums mirror the native `up_status` / `up_backend` integer values.

## Approaches

1. **Single-source CMake (chosen):** module CMake compiles `native/src/unityperfetto.cpp`, `native/perfetto/perfetto_c.cc`, and `unityperfetto_jni.cpp` into one `libunityperfetto.so`. Remove the copied prebuilts from `perfetto-bindings/src/main/jniLibs/` and update `native/build_android.sh` so it only copies to the Unity package. One source of truth; matches the card's stated preference and the existing project plan. Cost: Gradle builds the Perfetto amalgamation per ABI.
2. **Consume prebuilts:** keep `jniLibs/*.so` and build a separate JNI-only shared library that loads them. Faster Gradle builds, but two native libraries, duplicated packaging, and a split source of truth. Rejected.

## Chosen Design

- `UnityPerfettoAndroid/perfetto-bindings/build.gradle.kts`: `com.android.library`, namespace `com.hamersoft.unityperfetto`, `minSdk 24`, `compileSdk 36`, three `abiFilters`, `externalNativeBuild.cmake.path = src/main/cpp/CMakeLists.txt`, Java/Kotlin 11.
- `UnityPerfettoAndroid/perfetto-bindings/src/main/cpp/CMakeLists.txt`: `add_library(unityperfetto SHARED ...)` from the two native sources plus `unityperfetto_jni.cpp`; include `native/include` and `native/perfetto`; C++17; link `log` and `android` on Android; keep hidden visibility with `UP_API`/`JNIEXPORT` exports.
- `unityperfetto_jni.cpp`: thin `up_*` wrappers. Convert `jstring` to UTF-8 C strings, `jbyteArray` config to bytes, and `up_session_stop`'s malloc'd buffer into a `jbyteArray` before `up_buffer_free`. No exception propagation.
- `Perfetto.kt`: enums `Backend` and `Status`; `object Perfetto` loads the library once and declares private `external fun native*` methods; public functions delegate and map status codes. `stopSession()` returns `ByteArray?` (null on failure); `trace()` uses try/finally. `lastError()` delegates to `up_last_error`.
- `settings.gradle.kts`: `include(":perfetto-bindings")`; `app/build.gradle.kts`: `implementation(project(":perfetto-bindings"))`.
- `gradle/libs.versions.toml`: add `android-library` plugin alias mirroring the existing `android-application` alias.
- Delete the three copied `jniLibs/*/libunityperfetto.so` files and change `native/build_android.sh` to stop copying into the Android module.

## Verification

- `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:assembleDebug` succeeds; AAR contains `libunityperfetto.so` for all three ABIs.
- `./gradlew :app:assembleDebug` succeeds with the new dependency.
- `git status` shows no unintended changes to `native/` sources or the Unity package.

## Left to the Builder

Exact JNI method names and Perfetto SDK macro details are implementation details, as long as the Kotlin surface and build outputs above hold.
