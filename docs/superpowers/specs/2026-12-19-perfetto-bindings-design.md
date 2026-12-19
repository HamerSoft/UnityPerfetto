# UnityPerfetto Bindings Design

## Intent
Provide **bindings** (not auto-instrumentation) for the Perfetto Tracing SDK (`libperfetto`) so Android projects can emit Perfetto trace events from both Unity/C# and Android/Kotlin-Java code.

The core use case is cross-boundary tracing in Unity-as-a-Library (UaaL): the Android host starts a trace span, sends work into Unity (`SendMessage`), and Unity ends that same span. The same bindings must also work in a regular Unity-built Android APK.

## Goals
- Ship a UPM package (`com.hamersoft.unityperfetto`) with C# bindings for Android/Unity.
- Ship JNI + Kotlin/Java bindings for the Android host side.
- Support both deployment modes:
  - **Standalone Unity Android APK**: the app can initialize/control tracing and produce/read back a trace (in-process).
  - **Unity as a Library**: the Android host may control tracing/session lifecycle; Unity can still emit events into the active session.
- Support both libperfetto backends: **in-process** and **system** (`traced`).
- Expose the primitives needed for the reported use cases: session control, slice begin/end (scoped), async slice begin/end by ID (cross-thread/boundary), instant markers, counters (int/double) for values such as FPS/frame-overrun/CPU metrics emitted by code, thread naming, and flow/correlation IDs.
- Bundle the required native Perfetto libraries for Android (arm64-v8a, armeabi-v7a, x86_64).
- Provide an Android test project that exercises UaaL-style cross-boundary tracing.

## Non-goals / Anti-goals
- No automatic Unity/player instrumentation or out-of-the-box tracing hooks (may be a later layer on top of these bindings).
- No iOS/desktop/web/editor tracing backends in this iteration (API may be no-op/stubbed off-Android, but Android is the only supported target).
- No custom Perfetto data-source/proto schema beyond track events/counters/markers.
- No capture of kernel/system CPU scheduler tracks by ourselves; system CPU tracks appear when recording via the system Perfetto/`traced` workflow alongside our events (system backend/mode).

## Constraints
- Android only. Unity 2019.4+ package baseline (per `package.json`), tested against the repo's Mono/Unity 6 and CoreCLR/Unity 7 projects.
- libperfetto is a C++17 SDK; we integrate it as the vendored amalgamation (`perfetto.cc`/`perfetto.h`, pinned version) compiled into our native library.
- Perfetto track-event categories are defined statically at compile time in the C++ SDK. The binding will expose a fixed, documented set of categories (e.g. `default`, `unity`, `android`, `cpu`, `frame`) rather than arbitrary runtime category creation. (Arbitrary categories would require a different SDK layer; this is a deliberate v1 tradeoff.)
- UaaL runs in one process: cross-boundary correlation relies on a shared process-local native state and numeric IDs.
- In-process session data is readable only in in-process mode; system mode is controlled by the external tracing service.

## Approaches Considered

### 1. One native C core + thin C# and Kotlin/Java wrappers (chosen)
A single shared library `libunityperfetto.so` (C++ inside, `extern "C"` API) owns all Perfetto state. C# calls it via P/Invoke (`DllImport`); Kotlin/Java calls it via JNI. Both surfaces expose the same concepts and share the same process state, so an async ID started in Java can be ended in C#.

- **Pros:** one source of truth, identical behavior, cross-boundary works naturally, stable/ergonomic binding surface, smallest long-term maintenance.
- **Cons:** we own a small NDK/CMake native layer and must ship prebuilts.

### 2. Expose Perfetto's C/track-event surface directly
Bind more directly to Perfetto's own low-level C API.

- **Pros:** less custom wrapper code.
- **Cons:** verbose/leaky API, harder to make ergonomic in C# and Kotlin, couples our public API to Perfetto internals. Rejected.

### 3. Separate C#-side and Java-side implementations
Implement tracing independently per language.

- **Pros:** no shared native core.
- **Cons:** split state breaks cross-boundary tracing/correlation; duplicate behavior. Rejected (incompatible with the core requirement).

## Chosen Design

### Native core (`UnityPerfettoNative/`, built with NDK CMake)
- Vendored `perfetto/sdk/perfetto.cc` + `perfetto.h` (pinned version, recorded in a VERSION/README).
- `unityperfetto.cpp` compiles the C API and a small C++ layer that:
  - defines static track-event categories: `default`, `unity`, `android`, `cpu`, `frame` (extensible at compile time);
  - initializes Perfetto with selected backend (`IN_PROCESS`, `SYSTEM`);
  - manages an in-process tracing session (start with config bytes/size; stop and return trace bytes to caller / write to file path);
  - emits: instant marker, slice begin/end, scoped slice helper, async slice begin/end on a named track (id + name), counter int64/double, flow id generation, thread track naming.
- Public header `unityperfetto.h` (`extern "C"`) with opaque handles/pointers where needed and plain types (const char*, int64_t, double, uint64_t, int32_t enums). All functions return a status/error code; no exceptions cross the ABI.
- Build outputs `libunityperfetto.so` for `arm64-v8a`, `armeabi-v7a`, `x86_64`.

### C API (representative)
- `up_init(int backend)` / `up_shutdown()`
- `up_session_start(const uint8_t* config, size_t len)` / `up_session_stop(uint8_t** out, size_t* out_len)` / `up_session_free(uint8_t* buf)` (in-process). `up_session_start_file`/`up_session_stop_file(path)` convenience.
- `up_slice_begin(const char* category, const char* name)` / `up_slice_end(const char* category)`
- `up_instant(const char* category, const char* name)`
- `up_counter_int64(const char* category, const char* name, int64_t value)` / `up_counter_double(...)`
- `up_async_begin(const char* category, const char* name, uint64_t track_id)` / `up_async_end(const char* category, uint64_t track_id)` (named track / cookie-style id for cross-boundary)
- `up_flow_id()` (returns a process-unique id) / `up_set_thread_name(const char* name)`
- `up_last_error()` for diagnostics.

(Exact names finalized during implementation; shape is stable.)

### C# bindings (`UnityPerfettoPackage/Runtime/`)
- `Perfetto` static class (or small API) with P/Invoke declarations to `unityperfetto` (Android) and no-op/stub behavior on non-Android platforms / editor (guarded by `#if UNITY_ANDROID && !UNITY_EDITOR` with safe fallbacks) so calling code compiles everywhere.
- High-level helpers: `BeginSlice/EndSlice`, `ScopedSlice` (`IDisposable`), `Instant`, `SetCounter`, `BeginAsync/EndAsync`, `NextFlowId`.
- Assembly: `Hamersoft.UnityPerfetto` (existing asmdef).

### Android JNI + Kotlin/Java bindings (`UnityPerfettoAndroid/perfetto-bindings/` Android library module, produces AAR)
- JNI layer (`unityperfetto_jni.cpp`) mapping Java/Kotlin calls to the C API.
- Kotlin/Java facade `com.hamersoft.unityperfetto.Perfetto` (object/class) mirroring the C# surface: init/shutdown, session start/stop, slice begin/end, instant, counter, async begin/end, flow id.
- Depends on the same native `libunityperfetto.so` via CMake/ndk-build in the module.

### Packaging / build layout
- `UnityPerfettoNative/` (or `native/`): CMake project + vendored perfetto amalgamation + C API + JNI sources. A build script builds `.so` for the 3 ABIs and copies them into:
  - `UnityPerfettoPackage/Plugins/Android/libs/<abi>/libunityperfetto.so` (for Unity package / normal APK builds), and
  - the Android library module's jniLibs (or the module builds the same CMake directly).
- `UnityPerfettoAndroid/` becomes a small host/test app depending on `:perfetto-bindings` library module; it demonstrates starting a session/slice on host, calling into a Unity/UaaL stub (or instrumented hook), and ending the slice. (Full UaaL sample depends on a Unity export; the test app will include an integration test harness and a documented/manual UaaL path.)
- Single source of native truth; no duplicated C logic.

### Android/Kotlin-Java delivery (confirmed)
- The Android host bindings ship as the `:perfetto-bindings` Gradle library module, built as an **AAR**. The AAR is attached to the GitHub release alongside the UPM package release artifact.
- External UaaL host apps consume it by downloading the AAR and adding `implementation(files("perfetto-bindings.aar"))` (or by including the module as a source dependency). No Maven publishing in v1.
- The existing `package-release.yml` (currently packages only `UnityPerfettoPackage/`) will be extended to also build/attach the bindings AAR (implementation detail, but part of the delivery commitment).

### Cross-boundary tracing (UaaL)
- Android host calls `Perfetto.beginAsync(category, name, id)` (or begin slice) and obtains/uses an `id` from `Perfetto.nextFlowId()`.
- Host invokes Unity via `UnitySendMessage`/UaaL bridge.
- Unity C# calls `Perfetto.EndAsync(category, id)` (or ends the slice) using the same numeric id.
- Because both sides call the same `libunityperfetto.so` in one process, the id resolves to the same Perfetto track event.

### Session control semantics
- `Init(backend)`: `InProcess` or `System`. Idempotent/safe to call once per process; returns status.
- In-process: `StartSession()` works out of the box with a **sensible default config** (track events enabled for our fixed categories, reasonable buffer size) and returns/stops to produce a `.pftrace` (bytes or file). An overload accepts **raw Perfetto `TraceConfig` proto bytes** for power users who need custom config. Used by standalone APK or when host wants app-owned capture.
- System: no in-process buffer to read back; events flow to `traced` when a system trace session is active. Used when host/external tools control capture.
- This satisfies: standalone APK controls it (in-process, out of the box) and UaaL host may control it (either mode; host owns the lifecycle calls).

## Error handling & diagnostics
- Native functions return status codes; C# throws/returns `bool` with `LastError` available; Kotlin/Java throws `PerfettoException`/returns Result-style status (finalized in impl, but consistent).
- Calls before init are no-ops with an error status (never crash host).
- Double init/shutdown guarded.

## Testing / verification
- **C# EditMode/PlayMode tests** (Unity Test Runner): API compiles, no-op behavior off-Android/editor, argument validation, id generation.
- **Android unit/instrumentation tests** (`UnityPerfettoAndroid`): init in-process, start/stop session produces a non-empty trace buffer containing expected slice/marker names; async begin (Java) + end (Java) round-trip; counter/instant emission.
- **Cross-boundary smoke test**: a JNI/C#-driven test that simulates the host-start/Unity-end async span using the shared native lib (same process) to confirm a single connected event/id works across bindings.
- **Build verification**: native `.so` builds for 3 ABIs; Unity package resolves in both Mono and CoreCLR projects.
- Manual: record a system trace with `perfetto` cmdline and confirm slices appear (system mode).

## Risks / open implementation details
- Category set is fixed at compile time (v1). If runtime categories are required later, revisit with a custom data source or category registry strategy.
- Perfetto SDK version pinning/upgrades need a documented bump process.
- UaaL full end-to-end test requires a Unity-exported AAR; the repo will include the host harness + documented steps, and an automated same-process cross-binding test as the CI-friendly proxy.
- "Track CPU" is interpreted as emitting CPU/FPS/frame-overrun counters/markers via the bindings; confirm if system CPU capture expectations differ.

## Migration / rollout
- No existing users (v0.0.1 scaffold). Land as the initial functional implementation behind the documented API.
