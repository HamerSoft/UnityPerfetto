# Android JNI/Kotlin AAR Bindings Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add the `:perfetto-bindings` Android library module that exposes the existing `up_*` C API to Kotlin/Java via JNI and produces an AAR with `libunityperfetto.so` for three ABIs.

**Architecture:** One `libunityperfetto.so` is built by the module's `externalNativeBuild` CMake directly from the vendored native C core plus a thin `unityperfetto_jni.cpp`. A Kotlin `object Perfetto` loads that library and mirrors the C# surface; the host app consumes the module as a project dependency. Copied jniLibs prebuilts are removed so the AAR has one source of truth.

**Tech Stack:** Kotlin 2.2.10, AGP 9.1.1, Android library/AAR, CMake + NDK, C++17 JNI, JUnit 4 JVM unit tests.

**Spec:** `docs/superpowers/specs/2026-12-20-android-jni-kotlin-aar-bindings-design.md`

## Global Constraints

- Namespace: `com.hamersoft.unityperfetto`; `minSdk 24`; `compileSdk` release 36, `minorApiLevel = 1`.
- ABIs: `arm64-v8a`, `armeabi-v7a`, `x86_64`.
- Native API: `native/include/unityperfetto.h`, source `native/src/unityperfetto.cpp`, amalgamation `native/perfetto/perfetto_c.cc`.
- Fixed categories: `default`, `unity`, `android`, `cpu`, `frame`.
- Kotlin `Backend` values: `IN_PROCESS = 0`, `SYSTEM = 1`; `Status` values: `OK = 0`, `NOT_INITIALIZED = 1`, `ALREADY_INITIALIZED = 2`, `INVALID_ARGUMENT = 3`, `NOT_SUPPORTED = 4`, `INTERNAL = 5`, `NO_SESSION = 6`.
- JNI method names: `Java_com_hamersoft_unityperfetto_Perfetto_native*`; library name `unityperfetto`.
- No Android device is required for this card; runtime instrumentation tests belong to the next card.
- Do not modify `native/src/unityperfetto.cpp`, `native/include/unityperfetto.h`, or the C# package.

## Review Focus

- Calls before `init` / after `shutdown` must return `NOT_INITIALIZED` and never throw — pinned by `native/tests/smoke.c` assertions at lines 58 and 115-116, run via `./native/verify.sh` in Task 3.
- Session start/stop with no active session or in `SYSTEM` mode must return `NO_SESSION`/`NOT_SUPPORTED`, not read invalid memory — pinned by `native/tests/smoke.c` lines 98-99 and 122-125, run in Task 3.
- Async begin/end by the same numeric id must remain a single coherent span — pinned by `native/tests/smoke.c` lines 84-85 (same C API); the Kotlin/JNI thin wrappers are pinned by the 16-symbol JNI inventory in Task 2 and by the follow-up instrumentation card.
- Default in-process config must emit named slices/markers/counters — pinned by `native/tests/smoke.c` lines 76-96, run in Task 3.
- `ByteArray` config and trace-buffer conversion across JNI must not leak or free invalid memory — pinned by the exact `nativeStartSession`/`nativeStopSession` signatures in Task 2 plus the AAR assembly check in Task 3; device round-trip is in the follow-up instrumentation card.

---

## File / Module Map

- Modify: `UnityPerfettoAndroid/gradle/libs.versions.toml` — add `android-library` and `kotlin-android` plugin aliases.
- Modify: `UnityPerfettoAndroid/build.gradle.kts` — declare `android-library` plugin with `apply false`.
- Modify: `UnityPerfettoAndroid/settings.gradle.kts` — include `:perfetto-bindings`.
- Create: `UnityPerfettoAndroid/perfetto-bindings/build.gradle.kts` — library module config and `externalNativeBuild`.
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/AndroidManifest.xml`.
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/test/java/com/hamersoft/unityperfetto/PerfettoTypesTest.kt`.
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/java/com/hamersoft/unityperfetto/PerfettoTypes.kt`.
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/java/com/hamersoft/unityperfetto/Perfetto.kt`.
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/cpp/CMakeLists.txt`.
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/cpp/unityperfetto_jni.cpp`.
- Delete: `UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/*/libunityperfetto.so` (three files).
- Modify: `native/build_android.sh` — stop copying/stripping into the Android module's `jniLibs`.
- Modify: `UnityPerfettoAndroid/app/build.gradle.kts` — add `implementation(project(":perfetto-bindings"))`.

---

### Task 1: Module scaffold, enums, and JVM unit test

**Files:**
- Modify: `UnityPerfettoAndroid/gradle/libs.versions.toml`
- Modify: `UnityPerfettoAndroid/build.gradle.kts`
- Modify: `UnityPerfettoAndroid/settings.gradle.kts`
- Create: `UnityPerfettoAndroid/perfetto-bindings/build.gradle.kts`
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/AndroidManifest.xml`
- Test: `UnityPerfettoAndroid/perfetto-bindings/src/test/java/com/hamersoft/unityperfetto/PerfettoTypesTest.kt`

**Interfaces:**
- Consumes: nothing from earlier tasks.
- Produces: `com.hamersoft.unityperfetto.Backend` (`IN_PROCESS(value: Int)`, `SYSTEM(value: Int)`, `companion object from(value: Int): Backend`) and `com.hamersoft.unityperfetto.Status` (`OK`, `NOT_INITIALIZED`, `ALREADY_INITIALIZED`, `INVALID_ARGUMENT`, `NOT_SUPPORTED`, `INTERNAL`, `NO_SESSION`, each with `value: Int`, plus `companion object from(value: Int): Status`). `from` throws `IllegalArgumentException` for unknown values. The Gradle module `:perfetto-bindings` exists and runs JVM unit tests.

- [ ] **Step 1: Scaffold the module and write the failing test**

Add to `gradle/libs.versions.toml`:
```toml
[plugins]
android-library = { id = "com.android.library", version.ref = "agp" }
kotlin-android = { id = "org.jetbrains.kotlin.android", version.ref = "kotlin" }
```
Add `alias(libs.plugins.android.library) apply false` to the root `build.gradle.kts` plugins block. Add `include(":perfetto-bindings")` to `settings.gradle.kts`.

Create `perfetto-bindings/build.gradle.kts`:
```kotlin
plugins {
    alias(libs.plugins.android.library)
    alias(libs.plugins.kotlin.android)
}

android {
    namespace = "com.hamersoft.unityperfetto"
    compileSdk {
        version = release(36) {
            minorApiLevel = 1
        }
    }
    defaultConfig {
        minSdk = 24
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
        ndk {
            abiFilters += listOf("arm64-v8a", "armeabi-v7a", "x86_64")
        }
    }
    externalNativeBuild {
        cmake {
            path = file("src/main/cpp/CMakeLists.txt")
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_11
        targetCompatibility = JavaVersion.VERSION_11
    }
}

dependencies {
    testImplementation(libs.junit)
}
```
Create `perfetto-bindings/src/main/AndroidManifest.xml` containing `<manifest />`.

Create the failing test `perfetto-bindings/src/test/java/com/hamersoft/unityperfetto/PerfettoTypesTest.kt`:
```kotlin
package com.hamersoft.unityperfetto

import org.junit.Assert.assertEquals
import org.junit.Test

class PerfettoTypesTest {
    @Test
    fun backend_values_match_native() {
        assertEquals(0, Backend.IN_PROCESS.value)
        assertEquals(1, Backend.SYSTEM.value)
        assertEquals(Backend.SYSTEM, Backend.from(1))
    }

    @Test
    fun status_values_match_native() {
        assertEquals(0, Status.OK.value)
        assertEquals(1, Status.NOT_INITIALIZED.value)
        assertEquals(2, Status.ALREADY_INITIALIZED.value)
        assertEquals(3, Status.INVALID_ARGUMENT.value)
        assertEquals(4, Status.NOT_SUPPORTED.value)
        assertEquals(5, Status.INTERNAL.value)
        assertEquals(6, Status.NO_SESSION.value)
        assertEquals(Status.NO_SESSION, Status.from(6))
    }

    @Test(expected = IllegalArgumentException::class)
    fun status_from_rejects_unknown_value() {
        Status.from(99)
    }
}
```
Note: CMake/JNI sources are created in Task 2; until then Gradle may warn about the missing CMake path, which is fine for this test run.

- [ ] **Step 2: Run the test to verify it fails**

Run: `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:testDebugUnitTest`
Expected: FAIL with unresolved references to `Backend` and `Status`.

- [ ] **Step 3: Implement `PerfettoTypes.kt`**

Create `perfetto-bindings/src/main/java/com/hamersoft/unityperfetto/PerfettoTypes.kt` with the two enums and `from` companions exactly as described in Interfaces. Do not reference `Perfetto` or load a native library from this file.

- [ ] **Step 4: Run the test to verify it passes**

Run: `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:testDebugUnitTest`
Expected: PASS — all three tests green.

- [ ] **Step 5: Commit**

```bash
git add UnityPerfettoAndroid/gradle/libs.versions.toml UnityPerfettoAndroid/build.gradle.kts UnityPerfettoAndroid/settings.gradle.kts UnityPerfettoAndroid/perfetto-bindings
git commit -m "feat(android): scaffold perfetto-bindings module and enums"
```

---

### Task 2: CMake JNI build and remove duplicate prebuilts

**Files:**
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/cpp/CMakeLists.txt`
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/cpp/unityperfetto_jni.cpp`
- Delete: `UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/arm64-v8a/libunityperfetto.so`
- Delete: `UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/armeabi-v7a/libunityperfetto.so`
- Delete: `UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/x86_64/libunityperfetto.so`
- Modify: `native/build_android.sh`

**Interfaces:**
- Consumes: `native/include/unityperfetto.h` (`up_*` functions listed verbatim in Global Constraints), `native/src/unityperfetto.cpp`, `native/perfetto/perfetto_c.cc`.
- Produces: `libunityperfetto.so` exporting exactly these 16 JNI symbols (all with `JNIEnv*`, `jclass` first two parameters):
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeInit(jint) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeShutdown() -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeIsInitialized() -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeStartSession(jbyteArray?) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeStopSession() -> jbyteArray?`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeStopSessionToFile(jstring) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeBeginSlice(jstring, jstring) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeEndSlice(jstring) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeInstant(jstring, jstring) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeCounterInt64(jstring, jstring, jlong) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeCounterDouble(jstring, jstring, jdouble) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeBeginAsync(jstring, jstring, jlong) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeEndAsync(jstring, jlong) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeNextFlowId() -> jlong`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeSetThreadName(jstring) -> jint`
  - `Java_com_hamersoft_unityperfetto_Perfetto_nativeLastError() -> jstring`

- [ ] **Step 1: Create the module CMake project**

Create `perfetto-bindings/src/main/cpp/CMakeLists.txt`:
```cmake
cmake_minimum_required(VERSION 3.22)
project(unityperfetto_jni LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

set(UP_NATIVE_DIR "${CMAKE_CURRENT_LIST_DIR}/../../../../../native")

add_library(unityperfetto SHARED
  ${UP_NATIVE_DIR}/src/unityperfetto.cpp
  ${UP_NATIVE_DIR}/perfetto/perfetto_c.cc
  unityperfetto_jni.cpp
)

target_include_directories(unityperfetto
  PRIVATE
    ${UP_NATIVE_DIR}/include
    ${UP_NATIVE_DIR}/perfetto
)

find_library(log-lib log)
find_library(android-lib android)
target_link_libraries(unityperfetto PRIVATE ${log-lib} ${android-lib})

target_compile_options(unityperfetto PRIVATE -Wall -Wextra -Wno-unused-parameter -fvisibility=hidden)
set_target_properties(unityperfetto PROPERTIES
  CXX_VISIBILITY_PRESET hidden
  VISIBILITY_INLINES_HIDDEN YES
)
```

- [ ] **Step 2: Implement the JNI bridge**

Create `perfetto-bindings/src/main/cpp/unityperfetto_jni.cpp` implementing the 16 functions from Interfaces. Use these exact conversion rules:
- `jstring` → `const char*` with `GetStringUTFChars`/`ReleaseStringUTFChars`; a null `jstring` passes `nullptr` through so native argument validation applies.
- `nativeStartSession`: null or zero-length `jbyteArray` calls `up_session_start(nullptr, 0)`; otherwise copy bytes with `GetByteArrayRegion` into a `std::vector<uint8_t>` and call `up_session_start(data.data(), data.size())`.
- `nativeStopSession`: call `up_session_stop(&data, &len)`; on `UP_OK` create `jbyteArray` with `NewByteArray(len)`, fill with `SetByteArrayRegion`, then always `up_buffer_free(data)`; on failure return `nullptr`.
- `nativeStopSessionToFile`: convert `jstring` path to C string and call `up_session_stop_to_file`.
- All other wrappers forward arguments directly to the matching `up_*` function and return its `up_status` as `jint`; `nativeNextFlowId` returns `up_next_flow_id()` as `jlong`; `nativeLastError` returns `up_last_error()` via `NewStringUTF`.

- [ ] **Step 3: Remove the duplicate prebuilts and stop producing them**

Delete the three `perfetto-bindings/src/main/jniLibs/*/libunityperfetto.so` files. In `native/build_android.sh`, remove the `JNI_SO` variable, remove the `mkdir -p .../jniLibs/$ABI` target, remove `cp -f "$SRC" "$JNI_SO"`, and change the strip call to `"$STRIP" --strip-debug "$PKG_SO"` and its log message to `copied $ABI -> package`.

- [ ] **Step 4: Build native libs and verify the JNI symbol inventory**

Run:
```bash
cd UnityPerfettoAndroid
./gradlew :perfetto-bindings:externalNativeBuildDebug
find perfetto-bindings/build -name libunityperfetto.so -print
for so in $(find perfetto-bindings/build -name libunityperfetto.so); do nm -D "$so" | grep -c " T Java_com_hamersoft_unityperfetto_Perfetto_native"; done
```
Expected: three `.so` files (one per ABI) and each prints `16`.

- [ ] **Step 5: Commit**

```bash
git add UnityPerfettoAndroid/perfetto-bindings/src/main/cpp native/build_android.sh
git rm UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/arm64-v8a/libunityperfetto.so UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/armeabi-v7a/libunityperfetto.so UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/x86_64/libunityperfetto.so
git commit -m "feat(android): build JNI bridge with single-source CMake"
```

---

### Task 3: Kotlin facade, app wiring, and full verification

**Files:**
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/java/com/hamersoft/unityperfetto/Perfetto.kt`
- Modify: `UnityPerfettoAndroid/app/build.gradle.kts`

**Interfaces:**
- Consumes: `Backend`, `Status` from Task 1; the 16 JNI native methods from Task 2.
- Produces: `object Perfetto` with this public API:
  - `fun init(backend: Backend): Status`
  - `fun shutdown(): Status`
  - `fun isInitialized(): Boolean`
  - `fun startSession(config: ByteArray? = null): Status`
  - `fun stopSession(): ByteArray?`
  - `fun stopSessionToFile(path: String): Status`
  - `fun beginSlice(category: String, name: String)`
  - `fun endSlice(category: String)`
  - `inline fun trace(category: String, name: String, block: () -> Unit)`
  - `fun instant(category: String, name: String)`
  - `fun counter(category: String, name: String, value: Long)`
  - `fun counter(category: String, name: String, value: Double)`
  - `fun beginAsync(category: String, name: String, trackId: Long)`
  - `fun endAsync(category: String, trackId: Long)`
  - `fun nextFlowId(): Long`
  - `fun setThreadName(name: String)`
  - `fun lastError(): String`

- [ ] **Step 1: Implement the Kotlin facade**

Create `Perfetto.kt` with `init { System.loadLibrary("unityperfetto") }`, private `external fun native*` declarations matching Task 2 exactly, and the public API above. Public status-returning methods map JNI `Int` via `Status.from`. Event methods call their native counterpart and ignore the returned status. `stopSession()` returns `ByteArray?` directly from `nativeStopSession()`. `trace()` calls `beginSlice`, then `block()` inside `try`, then `endSlice` in `finally`. `lastError()` returns `nativeLastError() ?: "ok"`.

- [ ] **Step 2: Wire the app dependency**

Add this line to the `dependencies` block of `UnityPerfettoAndroid/app/build.gradle.kts`:
```kotlin
implementation(project(":perfetto-bindings"))
```

- [ ] **Step 3: Re-run JVM unit tests**

Run: `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:testDebugUnitTest`
Expected: PASS (same three tests as Task 1).

- [ ] **Step 4: Assemble module and app**

Run: `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:assembleDebug :app:assembleDebug`
Expected: BUILD SUCCESSFUL.

- [ ] **Step 5: Verify AAR contents**

Run:
```bash
cd UnityPerfettoAndroid
unzip -Z1 perfetto-bindings/build/outputs/aar/perfetto-bindings-debug.aar | grep 'jni/.*/libunityperfetto.so'
```
Expected: exactly three lines for `arm64-v8a`, `armeabi-v7a`, and `x86_64`.

- [ ] **Step 6: Re-run native behavior smoke**

Run: `cd /home/plcbo/Projects/Unity/UnityPerfetto && ./native/verify.sh`
Expected: `SMOKE_OK` and `17 up_* symbols` for each ABI that has a package prebuilt. This confirms the CMake build did not alter the C API behavior.

- [ ] **Step 7: Commit**

```bash
git add UnityPerfettoAndroid/perfetto-bindings/src/main/java/com/hamersoft/unityperfetto/Perfetto.kt UnityPerfettoAndroid/app/build.gradle.kts
git commit -m "feat(android): add Kotlin Perfetto facade and wire app dependency"
```

---

## Final Verification

- [ ] `:perfetto-bindings:testDebugUnitTest` passes.
- [ ] `:perfetto-bindings:assembleDebug` and `:app:assembleDebug` pass.
- [ ] AAR contains `libunityperfetto.so` for `arm64-v8a`, `armeabi-v7a`, `x86_64`, with 16 exported `Java_com_hamersoft_unityperfetto_Perfetto_native*` symbols each.
- [ ] No `jniLibs/*.so` files remain in the Android module; `native/build_android.sh` only copies to the Unity package.
- [ ] `./native/verify.sh` prints `SMOKE_OK`.
- [ ] `git status` shows only expected files changed; the card remains in `in-progress` until the whole card is done.

## Notes for the Implementer

- Use `GetByteArrayRegion` rather than `GetByteArrayElements` so no JNI critical-section pinning is held while native tracing runs.
- Keep JNI wrappers free of C++ exceptions; all failures flow back as `up_status` integers.
- Do not add instrumentation tests here — that is the next card (`android-instrumentation-tests-for-perfetto-bindings.md`).
- If Gradle cannot resolve the Android SDK/NDK in this environment, record the exact error and keep the code changes; do not silently switch to consuming the deleted prebuilts.
