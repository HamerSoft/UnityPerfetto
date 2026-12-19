# Perfetto Bindings Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship Android-only libperfetto bindings (native C core + C# P/Invoke + JNI/Kotlin-Java) so Unity and Android host code can emit Perfetto slices/markers/counters and control in-process/system tracing, including cross-boundary async spans for UaaL.

**Architecture:** One shared native library (`libunityperfetto.so`) built from the vendored Perfetto C++ SDK amalgamation exposes a stable `extern "C"` API. The Unity UPM package (`com.hamersoft.unityperfetto`) calls it via P/Invoke; an Android Gradle library module (`:perfetto-bindings`, published as AAR) calls it via JNI/Kotlin. Both wrappers share the same process state and numeric IDs, so a span started in Java can end in C#.

**Tech Stack:** C++17 (Perfetto SDK amalgamation), CMake + Android NDK (arm64-v8a, armeabi-v7a, x86_64), C# (Unity UPM, P/Invoke), Kotlin/Java + JNI (Android library/AAR), Gradle, NUnit (Unity Test Runner), JUnit/AndroidX instrumentation.

**Spec:** `docs/superpowers/specs/2026-12-19-perfetto-bindings-design.md`

## Global Constraints

- Android only; off-Android/editor calls must be safe no-ops (no crash), while the API compiles everywhere.
- Bindings, not auto-instrumentation: expose session control, slices, instants, int64/double counters, async begin/end by numeric ID, flow IDs, thread naming.
- Backends: `InProcess` and `System` both supported. In-process `StartSession()` uses a sensible default config when no config is provided; overload/variant accepts raw Perfetto `TraceConfig` proto bytes. `StopSession()` returns trace bytes / writes `.pftrace` in in-process mode only.
- Cross-boundary UaaL: same process, same native lib, shared numeric ID/track state.
- Fixed compile-time track-event categories for v1: `default`, `unity`, `android`, `cpu`, `frame`.
- Package id `com.hamersoft.unityperfetto`, namespace `Hamersoft.UnityPerfetto`.
- Native ABIs: `arm64-v8a`, `armeabi-v7a`, `x86_64`. Vendored Perfetto amalgamation version pinned and recorded.
- Android/Kotlin-Java delivery: `:perfetto-bindings` AAR attached to GitHub release; no Maven publishing in v1.
- No custom Perfetto data-source/proto schema beyond track events/counters/markers.

## Review Focus

- Calling any API before `Init` or after `Shutdown` (including from Unity editor/non-Android): returns a status/no-op, never crashes or deadlocks.
- `StopSession`/readback in `System` mode (or when no in-process session is active): returns a clear error/empty result, does not crash or free invalid memory.
- Cross-binding async span: begin in Java, end in C# (same process, same numeric id) produces one coherent span (not two orphaned events); mismatched/double end is handled safely.
- Default in-process session with no config bytes: produces a non-empty `.pftrace` containing emitted slice/marker names (standalone APK path works out of the box).
- Native lib packaging: `.so` present for all 3 ABIs and loadable by both the Unity APK path and the AAR/JNI path (no duplicated/mismatched symbol names).

---
## File / Module Map

- Create: `native/` — CMake NDK project (single source of native truth).
  - `native/CMakeLists.txt` — builds `unityperfetto` shared lib.
  - `native/perfetto/perfetto.h`, `native/perfetto/perfetto.cc` — vendored Perfetto SDK amalgamation (pinned version).
  - `native/perfetto/VERSION.txt` — pinned perfetto version/commit + source URL.
  - `native/include/unityperfetto.h` — public `extern "C"` API.
  - `native/src/unityperfetto.cpp` — C API implementation (categories, init/backends, session, events).
  - `native/src/unityperfetto_jni.cpp` — JNI bridge calling the C API.
  - `native/build_android.sh` — builds `.so` for 3 ABIs and copies into package + android module.
- Create: `UnityPerfettoPackage/Plugins/Android/libs/{arm64-v8a,armeabi-v7a,x86_64}/libunityperfetto.so` — prebuilts consumed by Unity.
- Create: `UnityPerfettoPackage/Runtime/Perfetto.cs` — C# public API + P/Invoke + no-op guards.
- Create: `UnityPerfettoPackage/Runtime/PerfettoTypes.cs` — enums/status/handle types (`PerfettoBackend`, `PerfettoStatus`).
- Modify: `UnityPerfettoPackage/Runtime/UnityPerfetto.asmdef` — (keep; no ref changes expected).
- Modify: `UnityPerfettoPackage/Tests/EditMode/UnityPerfettoEditModeTests.cs` — real API/no-op tests.
- Modify: `UnityPerfettoPackage/Tests/PlayMode/UnityPerfettoPlayModeTests.cs` — PlayMode smoke test.
- Create: `UnityPerfettoAndroid/perfetto-bindings/` — Android library module (AAR) with Kotlin facade + CMake pointing at `../../native`.
  - `UnityPerfettoAndroid/perfetto-bindings/build.gradle.kts`, `src/main/AndroidManifest.xml`, `src/main/java/com/hamersoft/unityperfetto/Perfetto.kt`, `src/androidTest/.../PerfettoInstrumentedTest.kt`.
- Modify: `UnityPerfettoAndroid/settings.gradle.kts`, `UnityPerfettoAndroid/app/build.gradle.kts` — include/consume `:perfetto-bindings`.
- Modify: `.github/workflows/package-release.yml` — build/attach AAR.
- Modify: `UnityPerfettoPackage/README.md`, `README.md` — usage (C# + Kotlin), backends, AAR consumption.

### Public C API (exact surface to implement)
Header: `native/include/unityperfetto.h` (all `extern "C"`, return `int32_t` status where noted; `0 = UP_OK`).

```c
typedef enum { UP_OK=0, UP_ERR_NOT_INITIALIZED=1, UP_ERR_ALREADY_INITIALIZED=2, UP_ERR_INVALID_ARGUMENT=3, UP_ERR_NOT_SUPPORTED=4, UP_ERR_INTERNAL=5, UP_ERR_NO_SESSION=6 } up_status;
typedef enum { UP_BACKEND_IN_PROCESS=0, UP_BACKEND_SYSTEM=1 } up_backend;

up_status up_init(int32_t backend);          // idempotent per process: returns UP_OK if already init with same backend, UP_ERR_ALREADY_INITIALIZED if different
up_status up_shutdown(void);
int32_t   up_is_initialized(void);            // 1/0

up_status up_session_start(const uint8_t* config, size_t len); // len==0 or config==NULL => default config
up_status up_session_stop(uint8_t** out_data, size_t* out_len); // in-process only; allocates with malloc; caller frees via up_buffer_free
up_status up_session_stop_to_file(const char* path);            // in-process only
void      up_buffer_free(uint8_t* data);

up_status up_slice_begin(const char* category, const char* name);
up_status up_slice_end(const char* category);
up_status up_instant(const char* category, const char* name);
up_status up_counter_int64(const char* category, const char* name, int64_t value);
up_status up_counter_double(const char* category, const char* name, double value);
up_status up_async_begin(const char* category, const char* name, uint64_t track_id);
up_status up_async_end(const char* category, uint64_t track_id);
uint64_t  up_next_flow_id(void);              // process-unique, monotonic (never 0)
up_status up_set_thread_name(const char* name);

const char* up_last_error(void);              // thread-local, never NULL
```

Notes: categories are the fixed compile-time set `default,unity,android,cpu,frame`; unknown category => `UP_ERR_INVALID_ARGUMENT` (never crash). `async_begin/end` emit a named track slice keyed by `track_id` (cross-thread/boundary). System backend: session start/stop readback returns `UP_ERR_NOT_SUPPORTED`/`UP_ERR_NO_SESSION` as appropriate (events flow to traced).

---

### Task 1: Native scaffold + vendored Perfetto SDK + CMake build

**Files:**
- Create: `native/perfetto/VERSION.txt`
- Create: `native/perfetto/perfetto.h`, `native/perfetto/perfetto.cc` (vendored amalgamation)
- Create: `native/include/unityperfetto.h`
- Create: `native/src/unityperfetto.cpp` (stub returning `UP_ERR_NOT_INITIALIZED` / safe defaults)
- Create: `native/CMakeLists.txt`
- Create: `native/build_android.sh`

**Interfaces:**
- Produces: buildable `libunityperfetto.so` exporting the C API symbols for ABIs `arm64-v8a`, `armeabi-v7a`, `x86_64`.

- [ ] **Step 1: Vendor the Perfetto amalgamation (pinned)**
  Run: `curl -L -o /tmp/perfetto.zip https://github.com/google/perfetto/releases/latest/download/perfetto-sdk.zip` (or the version pinned in spec; prefer a fixed tag, record it) then extract `sdk/perfetto.h` and `sdk/perfetto.cc` into `native/perfetto/`. Write `native/perfetto/VERSION.txt` with the exact version tag + URL + date.

- [ ] **Step 2: Add the public header and stub implementation**
  Create `native/include/unityperfetto.h` with the exact C API above. Create `native/src/unityperfetto.cpp` that includes it and implements each function with a safe stub: `up_init` sets a thread-safe initialized flag and stores backend (reject mixed backends), `up_shutdown` clears it, others return `UP_ERR_NOT_INITIALIZED` when not inited, `up_next_flow_id` returns an atomic monotonic id, `up_last_error` returns a thread-local string, `up_buffer_free` frees malloc'd memory. No Perfetto calls yet (except includes guarded) — this step proves the ABI/shape compiles.

- [ ] **Step 3: Add CMake + build script**
  `native/CMakeLists.txt`: `cmake_minimum_required(VERSION 3.22)`, project `unityperfetto`, C++17, add library `unityperfetto` SHARED from `src/unityperfetto.cpp` and `perfetto/perfetto.cc`, include `include/` and `perfetto/`, link `log` and `android` on Android, set `-fvisibility=hidden` and export only `up_*` (or rely on header export; ensure symbols visible). `native/build_android.sh`: takes `ANDROID_NDK_HOME`/`NDK` env, loops ABIs (`arm64-v8a armeabi-v7a x86_64`) running `cmake -S native -B native/build/$ABI -DCMAKE_TOOLCHAIN_FILE=$NDK/build/cmake/android.toolchain.cmake -DANDROID_ABI=$ABI -DANDROID_PLATFORM=android-24 -DCMAKE_BUILD_TYPE=Release` and `cmake --build`, then copies `libunityperfetto.so` to `UnityPerfettoPackage/Plugins/Android/libs/$ABI/` and to `UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/$ABI/`.

- [ ] **Step 4: Build and verify symbols**
  Run: `cd /home/plcbo/Projects/Unity/UnityPerfetto && chmod +x native/build_android.sh && ANDROID_NDK_HOME=${ANDROID_NDK_HOME:-$HOME/Android/Sdk/ndk/*} ./native/build_android.sh` (adjust NDK path to what exists on machine; if NDK absent, record the blocker and at minimum run a host `cmake` compile check for syntax: `cmake -S native -B /tmp/up-build-host && cmake --build /tmp/up-build-host`).
  Expected: `libunityperfetto.so` built for available ABIs; `nm -D .../libunityperfetto.so | grep " T up_"` lists the `up_*` symbols.

- [ ] **Step 5: Commit**
  `git add native UnityPerfettoPackage/Plugins/Android UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs`
  `git commit -m "feat(native): scaffold vendored perfetto sdk and C API build"`

---

### Task 2: Implement C core (init/backends, session, events)

**Files:**
- Modify: `native/src/unityperfetto.cpp`

**Interfaces:**
- Consumes: `perfetto::TracingInitArgs`, `perfetto::TrackEvent`, `perfetto::Tracing::NewTrace()` (per Perfetto SDK track-event docs).
- Produces: working C API semantics per header (real tracing, not stubs).

- [ ] **Step 1: Add categories and tracing init**
  In `unityperfetto.cpp` define `PERFETTO_DEFINE_CATEGORIES(perfetto::Category("default"), perfetto::Category("unity"), perfetto::Category("android"), perfetto::Category("cpu"), perfetto::Category("frame"));` and `PERFETTO_TRACK_EVENT_STATIC_STORAGE();`. Implement `up_init`: under a mutex, if initialized with same backend return `UP_OK`; if different return `UP_ERR_ALREADY_INITIALIZED`; else set `TracingInitArgs.backends` to `kInProcessBackend` or `kSystemBackend` based on arg (reject unknown), call `perfetto::Tracing::Initialize(args)`, `perfetto::TrackEvent::Register()`, mark initialized, store backend. `up_shutdown` clears state (note: Perfetto tracing doesn't fully uninitialize; make idempotent and safe). `up_is_initialized` returns flag.

- [ ] **Step 2: Implement session control**
  Hold a global `std::unique_ptr<perfetto::TracingSession>` + mutex + `active_backend`. `up_session_start(config,len)`: require initialized & in-process backend else `UP_ERR_NOT_SUPPORTED`/`UP_ERR_NOT_INITIALIZED`; if session active return error; build `perfetto::TraceConfig` — when `len==0||config==NULL` fill default (a small buffer, e.g. 32kb, `track_event` data source enabled for categories `*`/our set, duration not required) else `ParseFromArray(config,len)` and return `UP_ERR_INVALID_ARGUMENT` on parse failure; `auto s = perfetto::Tracing::NewTrace(); s->Setup(cfg); s->StartBlocking();` store session. `up_session_stop`: require active in-process session else `UP_ERR_NO_SESSION`; `s->StopBlocking(); std::vector<char> data = s->ReadTraceBlocking();` malloc+copy to `*out_data/*out_len`; clear session. `up_session_stop_to_file`: same but write to path (`fopen`/write) return status. `up_buffer_free` frees.

- [ ] **Step 3: Implement events + ids + errors**
  Map category name to registered category pointer (return `UP_ERR_INVALID_ARGUMENT` for null/unknown). `up_slice_begin/end`: `TRACE_EVENT_BEGIN(category, perfetto::StaticString{name})` / `TRACE_EVENT_END(category)` (use dynamic name APIs as needed, e.g. `TRACE_EVENT_BEGIN(category, nullptr, [&](perfetto::EventContext ctx){ ctx.event()->set_name(name); })` / `perfetto::DynamicString` depending on SDK). `up_instant`: `TRACE_EVENT_INSTANT`. `up_counter_*`: `TRACE_EVENT_INSTANT` is wrong for counters; use `TRACE_COUNTER(category, perfetto::DynamicString{name}, value)` / track counter API. `up_async_begin/end`: use `TRACE_EVENT_BEGIN(category, perfetto::DynamicString{name}, perfetto::Track(track_id))` and matching `TRACE_EVENT_END(category, perfetto::Track(track_id))` so a numeric id works across threads/bindings. `up_next_flow_id`: `std::atomic<uint64_t>` starting at 1, `fetch_add`. `up_set_thread_name`: `auto track = perfetto::ThreadTrack::Current(); auto desc = track.Serialize(); desc.set_name(name); perfetto::TrackEvent::SetTrackDescriptor(track, desc);` (guard null). Thread-local `last_error` set on every non-OK path.

- [ ] **Step 4: Rebuild and symbol/behavior smoke check**
  Run: `./native/build_android.sh` (or host build) and confirm it compiles. If a host test harness is easy, add a tiny `native/tests/smoke.cpp` (compiled for host only) that inits in-process, starts default session, emits slice/instant/counter/async, stops, asserts buffer non-empty and contains the name bytes; otherwise verify by Android instrumentation in Task 5.
  Expected: compiles cleanly.

- [ ] **Step 5: Commit**
  `git add native/src/unityperfetto.cpp && git commit -m "feat(native): implement perfetto init, session, and trace events"`

---
### Task 3: C# Unity bindings (P/Invoke + no-op guards)

**Files:**
- Create: `UnityPerfettoPackage/Runtime/PerfettoTypes.cs`
- Create: `UnityPerfettoPackage/Runtime/Perfetto.cs`
- Modify: `UnityPerfettoPackage/Tests/EditMode/UnityPerfettoEditModeTests.cs`
- Modify: `UnityPerfettoPackage/Tests/PlayMode/UnityPerfettoPlayModeTests.cs`

**Interfaces:**
- Consumes: C API symbols from `unityperfetto` (`DllImport("__Internal")` on Android, or library name `unityperfetto`).
- Produces: public API `Hamersoft.UnityPerfetto.Perfetto`:
  - `enum PerfettoBackend { InProcess = 0, System = 1 }`, `enum PerfettoStatus { Ok=0, NotInitialized=1, AlreadyInitialized=2, InvalidArgument=3, NotSupported=4, Internal=5, NoSession=6 }`
  - `static PerfettoStatus Init(PerfettoBackend backend)`, `static void Shutdown()`, `static bool IsInitialized`
  - `static PerfettoStatus StartSession()` / `static PerfettoStatus StartSession(byte[] config)` 
  - `static PerfettoStatus StopSession(out byte[] traceBytes)` / `static PerfettoStatus StopSessionToFile(string path)`
  - `static void BeginSlice(string category, string name)` / `static void EndSlice(string category)` / `static IDisposable ScopedSlice(string category, string name)`
  - `static void Instant(string category, string name)`
  - `static void SetCounter(string category, string name, long value)` / `static void SetCounter(string category, string name, double value)`
  - `static void BeginAsync(string category, string name, ulong trackId)` / `static void EndAsync(string category, ulong trackId)`
  - `static ulong NextFlowId()`
  - `static string LastError`

- [ ] **Step 1: Write the failing EditMode tests (API + no-op behavior)**
  Replace `UnityPerfettoEditModeTests.cs` with tests (NUnit): `Init_OnNonAndroidOrEditor_IsSafeNoOp` (calls `Perfetto.Init(PerfettoBackend.InProcess)`; in editor this returns `NotSupported`/`Ok` per guard but must not throw) — assert does not throw; `CallsBeforeInit_DoNotThrow` calls `BeginSlice/EndSlice/Instant/SetCounter/BeginAsync/EndAsync/NextFlowId/Shutdown` and asserts no exception; `NextFlowId_IsMonotonicNonZero` asserts two ids > 0 and increasing (works in editor via managed fallback or native; see step 3); `ScopedSlice_DisposesWithoutThrow`. Keep tests platform-agnostic (they run in editor).

- [ ] **Step 2: Run tests to verify they fail**
  Run (if Unity CLI/editor available): `unity test --project UnityPerfettoMono --suite editmode` or run via Unity Test Runner. If not runnable in this env, note it and rely on compile check in step 4.
  Expected: FAIL / compile error because `Perfetto` API does not exist.

- [ ] **Step 3: Implement `PerfettoTypes.cs` and `Perfetto.cs`**
  `PerfettoTypes.cs`: enums matching native values. `Perfetto.cs`: `internal static class Native` with `[DllImport("unityperfetto", CallingConvention=CallingConvention.Cdecl)]` private static externs for each `up_*` (use `IntPtr` for out buffer/size, `byte[]` for config). Public static methods guard with `#if UNITY_ANDROID && !UNITY_EDITOR` to call native; `#else` return `PerfettoStatus.NotSupported` / no-op / managed monotonic id for `NextFlowId` (so it stays useful in editor) and set `LastError` = "Perfetto is only supported on Android runtime". `StopSession(out byte[])` on success copies from native buffer then calls `up_buffer_free`. `ScopedSlice` returns an `IDisposable` struct that calls `EndSlice` on Dispose (double-dispose safe). Marshal strings as UTF-8/ANSI safely (null => treat as empty/invalid per native). All public methods catch nothing that hides crashes except argument null -> no-op/InvalidArgument.

- [ ] **Step 4: Compile/check in both Unity projects**
  Run: if `unity` CLI is available, `unity test --project UnityPerfettoMono --suite editmode`. If not, confirm the asmdef/file layout compiles by inspection (types/namespaces match asmdef refs) and run the Android-side compile in Task 4 as the native-backed smoke.
  Expected: tests compile; editor-safe no-throw behavior holds.

- [ ] **Step 5: Commit**
  `git add UnityPerfettoPackage/Runtime UnityPerfettoPackage/Tests && git commit -m "feat(unity): add C# perfetto bindings with editor-safe no-ops"`

---

### Task 4: Android library module (JNI + Kotlin facade) + app wiring

**Files:**
- Create: `UnityPerfettoAndroid/perfetto-bindings/build.gradle.kts`
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/AndroidManifest.xml`
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/cpp/CMakeLists.txt` (includes/links native sources from `../../../native` or references built lib)
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/java/com/hamersoft/unityperfetto/Perfetto.kt`
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/main/cpp/unityperfetto_jni.cpp`
- Modify: `UnityPerfettoAndroid/settings.gradle.kts`
- Modify: `UnityPerfettoAndroid/app/build.gradle.kts`
- Modify: `UnityPerfettoAndroid/gradle/libs.versions.toml` (if needed)

**Interfaces:**
- Produces: `:perfetto-bindings` AAR containing `libunityperfetto.so` and Kotlin API:
  - `object Perfetto { fun init(backend: Backend): Status; fun shutdown(); fun isInitialized(): Boolean; fun startSession(config: ByteArray? = null): Status; fun stopSession(): ByteArray?; fun stopSessionToFile(path: String): Status; fun beginSlice(cat:String,name:String); fun endSlice(cat:String); inline fun trace(cat,name,block); fun instant(cat,name); fun counter(cat,name,value:Long/Double); fun beginAsync(cat,name,trackId:Long); fun endAsync(cat,trackId:Long); fun nextFlowId(): Long; fun lastError(): String }`
  - `enum class Backend { IN_PROCESS, SYSTEM }`, `enum class Status { OK, NOT_INITIALIZED, ... }`

- [ ] **Step 1: Create the Android library module**
  `settings.gradle.kts`: add `include(":perfetto-bindings")`. `perfetto-bindings/build.gradle.kts`: `com.android.library`, `namespace = "com.hamersoft.unityperfetto"`, `minSdk 24`, `compileSdk 36`, `externalNativeBuild { cmake { path = file("src/main/cpp/CMakeLists.txt") } }`, `defaultConfig.ndk.abiFilters += listOf("arm64-v8a","armeabi-v7a","x86_64")`, kotlin/java 11. `AndroidManifest.xml`: minimal `<manifest package="com.hamersoft.unityperfetto"/>`.

- [ ] **Step 2: Add JNI bridge + CMake**
  `src/main/cpp/CMakeLists.txt`: build shared lib `unityperfetto` from `${CMAKE_CURRENT_LIST_DIR}/../../../../../native/src/unityperfetto.cpp`, `${CMAKE_CURRENT_LIST_DIR}/../../../../../native/perfetto/perfetto.cc`, and `unityperfetto_jni.cpp`; include native include/perfetto dirs; link `log android`. `unityperfetto_jni.cpp`: `extern "C"` JNI functions `Java_com_hamersoft_unityperfetto_Perfetto_nativeInit(int)` etc. mapping 1:1 to `up_*` functions, converting jstring/jbyteArray to C pointers and returning status/bytes. Ensure `System.loadLibrary("unityperfetto")` name matches.

- [ ] **Step 3: Implement Kotlin facade**
  `Perfetto.kt`: enums mirroring native values; `object Perfetto` loads library once (`System.loadLibrary("unityperfetto")`), exposes the public functions delegating to `external fun` native methods; `trace` inline function does begin/try/finally end. `stopSession()` returns `ByteArray?` (null on failure). Keep API small and matching C# names/semantics.

- [ ] **Step 4: Wire app dependency and build**
  In `app/build.gradle.kts` add `implementation(project(":perfetto-bindings"))`. Run: `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:assembleDebug` (and `:app:assembleDebug` if time allows).
  Expected: AAR/so built for 3 ABIs.

- [ ] **Step 5: Commit**
  `git add UnityPerfettoAndroid && git commit -m "feat(android): add perfetto-bindings JNI/Kotlin AAR module"`

---

### Task 5: Android instrumentation tests (in-process, cross-binding behavior)

**Files:**
- Create: `UnityPerfettoAndroid/perfetto-bindings/src/androidTest/java/com/hamersoft/unityperfetto/PerfettoInstrumentedTest.kt`
- Modify: `UnityPerfettoAndroid/perfetto-bindings/build.gradle.kts` (androidTest deps if missing)

**Interfaces:**
- Consumes: `Perfetto` Kotlin API / native lib.

- [ ] **Step 1: Write the failing instrumented test**
  Tests (AndroidX/JUnit4): `defaultSession_producesTraceWithSliceAndMarker` — `Perfetto.init(Backend.IN_PROCESS)`, `Perfetto.startSession()` (no config), emit `beginSlice("unity","test_slice")`/`endSlice("unity")`, `instant("unity","test_marker")`, `counter("cpu","fps", 60.0)`, `stopSession()` returns non-null bytes whose UTF-8/latin1 string contains `test_slice` and `test_marker` (Perfetto trace contains names); `asyncSpan_beginEndById_doesNotCrashAndProducesTrace` — beginAsync with `nextFlowId()` then endAsync, assert trace non-empty; `stopWithoutSession_returnsNullOrError` — stopSession without start returns null and does not crash. Guard with assume/skip if running on non-Android (instrumentation runs on device).

- [ ] **Step 2: Run to verify it fails (or compiles red)**
  Run: `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:connectedAndroidTest` (requires device/emulator). If no device, run `:perfetto-bindings:compileDebugAndroidTestKotlin` to at least compile.
  Expected: fails before implementation / passes after Task 4.

- [ ] **Step 3: Fix any native/Kotlin issues surfaced by tests**
  Adjust default config (ensure track_event data source enabled for our categories), name emission (`perfetto::DynamicString`/`StaticString` usage), or JNI buffer handling so tests pass. Keep fixes minimal.

- [ ] **Step 4: Run tests to verify pass**
  Run: `./gradlew :perfetto-bindings:connectedAndroidTest` (or compile check if no device).
  Expected: PASS (or compiles; document device-run result).

- [ ] **Step 5: Commit**
  `git add UnityPerfettoAndroid/perfetto-bindings && git commit -m "test(android): add perfetto bindings instrumentation coverage"`

---

### Task 6: Cross-boundary smoke harness + packaging/docs/release wiring

**Files:**
- Modify: `UnityPerfettoAndroid/app/src/main/...` (add a small demo screen/button path that starts session + begins async span + logs id; document the Unity-end call) OR add `UnityPerfettoAndroid/app/src/androidTest/...` cross-binding smoke.
- Create: `UnityPerfettoPackage/Runtime/PerfettoCrossBindingSmoke.cs` (optional small helper component, only if useful) — otherwise document manual UaaL flow.
- Modify: `UnityPerfettoPackage/README.md`
- Modify: `README.md`
- Modify: `.github/workflows/package-release.yml`
- Modify: `UnityPerfettoPackage/Plugins/Android/` meta/layout as needed

**Interfaces:**
- Produces: documented, releasable artifacts (UPM package + AAR) and a clear UaaL cross-boundary example.

- [ ] **Step 1: Add cross-boundary smoke (same-process proxy)**
  Add an Android instrumentation/JNI-level test or app code that simulates host-start/Unity-end by calling beginAsync then endAsync across the same native API (proves shared-state/id contract), and document the real UaaL flow: host calls `Perfetto.beginAsync("android","host_to_unity", id)` then `UnitySendMessage`; Unity calls `Perfetto.EndAsync("android", id)`. (Full Unity-export AAR is manual; the automated proxy is the CI-friendly check.)

- [ ] **Step 2: Update docs**
  `UnityPerfettoPackage/README.md`: install, init backend, in-process default session example, system-mode note, slice/instant/counter/async examples, cross-boundary UaaL example (Android Kotlin + C#). Root `README.md`: mention native build script, AAR module, and how to consume AAR.

- [ ] **Step 3: Update release workflow for AAR**
  In `.github/workflows/package-release.yml`: add JDK/Android setup + `./gradlew :perfetto-bindings:assembleRelease` (working dir `UnityPerfettoAndroid`), copy AAR to `release/PerfettoBindings-<version>.aar`, include in release files. Keep existing package zip behavior.

- [ ] **Step 4: Verify packaging**
  Run: `./native/build_android.sh` (confirm 3 ABI libs present in `UnityPerfettoPackage/Plugins/Android/libs/`), `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:assembleRelease`, confirm AAR exists. Run `cd /home/plcbo/Projects/Unity/UnityPerfetto && git status`.
  Expected: libs for 3 ABIs present; AAR built; docs updated.

- [ ] **Step 5: Commit**
  `git add README.md UnityPerfettoPackage/README.md .github/workflows/package-release.yml UnityPerfettoAndroid/app UnityPerfettoPackage/Plugins && git commit -m "docs: document bindings usage and ship AAR in release"`

---

## Final Verification

- [ ] Native: `libunityperfetto.so` exists for `arm64-v8a`, `armeabi-v7a`, `x86_64` and exports `up_*` symbols.
- [ ] Unity: EditMode tests covering no-op/off-Android behavior pass (`unity test --project UnityPerfettoMono --suite editmode` or Test Runner).
- [ ] Android: `./gradlew :perfetto-bindings:assembleDebug` succeeds; instrumentation tests pass on device (`connectedAndroidTest`) or at minimum compile.
- [ ] Cross-boundary: async begin/end by same numeric ID demonstrated across Kotlin/C API boundary (and documented for C# UaaL).
- [ ] Release: workflow builds UPM zip + AAR.
- [ ] Spec traceability: every Global Constraint and Review Focus item mapped to at least one task/test.

## Notes for the Implementer
- Prefer the Perfetto SDK amalgamation `TRACE_EVENT_*`/`TRACE_COUNTER` macros for track events; confirm the exact macro signatures for the vendored version (SDK API evolves slightly across releases) and pin the version in `native/perfetto/VERSION.txt`.
- The default in-process config must enable the `track_event` data source; keep it minimal (small buffer, our categories / `"*"`). Raw-config overload passes bytes through to `perfetto::TraceConfig::ParseFromArray`.
- Do not guess NDK path; read `local.properties` / `ANDROID_NDK_HOME` / `ANDROID_HOME/ndk/*`.
- UaaL end-to-end Unity-export build is environment-heavy; the same-process cross-binding test + documented manual flow is the required proxy.
