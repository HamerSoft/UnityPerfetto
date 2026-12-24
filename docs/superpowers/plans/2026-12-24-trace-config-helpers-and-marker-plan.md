# TraceConfig Helper Loaders & Default Tracking Helpers Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add no-throw `TraceConfig` loaders (disk, `Resources`, http/https via coroutine and Task) plus a `ProfilerMarker`-style default-category tracking helper to `UnityPerfettoPackage`.

**Architecture:** Two new runtime files under `UnityPerfettoPackage/Runtime/` plus one additive change in `Perfetto.cs`; `PerfettoTraceConfig` shares validation and `UnityWebRequest` response-reading internals across status, coroutine, and Task APIs, and `PerfettoMarker` wraps the existing `BeginSlice`/`EndSlice` path.

**Tech Stack:** Unity 2019.4+ / C# 7.3, `UnityEngine` (`Resources`, `TextAsset`, `UnityWebRequest`, `IEnumerator`), `System.Threading.Tasks`, NUnit EditMode/PlayMode tests.

**Spec:** `docs/superpowers/specs/2026-12-24-trace-config-helpers-and-marker-design.md`

## Global Constraints
- Unity 2019.4+ baseline, C# 7.3: no C# 8+ syntax, no `UnityWebRequest.Result` (use `isNetworkError`/`isHttpError` and HTTP status).
- Fixed native categories: `default`, `unity`, `android`, `cpu`, `frame`; default helper category is `"unity"` (`PerfettoMarker.DefaultCategory`).
- `MaxConfigBytes = 1024 * 1024`; `DefaultTimeoutSeconds = 10f`; URIs restricted to absolute `http`/`https`.
- `async Task` must work on Unity 2019.4: drive `UnityWebRequest.SendWebRequest()` via its `completed` event + `TaskCompletionSource`, never `await` on `AsyncOperation`.
- Every new `.cs` file needs a matching Unity `.meta` file in the existing `MonoImporter` format with a unique 32-hex-char GUID.
- No method throws; failures return `PerfettoStatus` / status result and publish the message through `Perfetto.SetLastError`.
- No breaking changes to existing `Hamersoft.UnityPerfetto.Perfetto` signatures.
- The working tree already has the user's board card moves; stage only files belonging to each task, never `git add -A`.
- Local test harness (package mode, mirrors GameCI `packageMode: true`): the scratch project at `/home/plcbo/Projects/Unity/opencode-pkgtest` contains a copy of `UnityPerfettoPackage` in `Packages/com.hamersoft.unityperfetto`. Before each test run, sync the runtime+tests into that copy, then run from the repo root:
  `unity test ../opencode-pkgtest --mode EditMode --output /tmp/opencode/<name>.xml`
  and `unity test ../opencode-pkgtest --mode PlayMode --output /tmp/opencode/<name>.xml`.
  Check the `<test-run ... total="N" passed="N" failed="0">` attributes in the XML.

## Review Focus
- **Oversized or empty `TraceConfig` bytes from a remote URI** (could exhaust memory or send an invalid config to native): `ValidateConfigBytes_RejectsNullOrEmptyOrOversized` and `LoadFromUriAsync_InvalidUri_ReturnsFailedResult` + `MaxConfigBytes` check in shared `ReadWebRequestResult`.
- **Non-http URI schemes / relative paths** (e.g. `file://`, `../config.binpb`) silently accepted: `ValidateHttpUri_RejectsInvalid` and `LoadFromUri_InvalidUri_InvokesCallbackOnceWithInvalidArgument`.
- **Resources asset with `.txt` textproto instead of binary `.bytes`** producing confusing native errors: README documents `.bytes` + binary `.binpb` format; `TryLoadFromResources_MissingResource_ReturnsInvalidArgument` pins missing-asset behavior.
- **Nested or double-disposed marker scopes** emitting unbalanced `EndSlice` calls: `Marker_Auto_BeginsAndEndsSliceWithoutThrow` (double dispose) and `ScopedSlice_NameOverload_NoThrow`.
- **Web failures (4xx/5xx, network error, disposed request)** reaching the callback/Task without throwing or leaking `UnityWebRequest`: `LoadFromUriAsync_InvalidUri_ReturnsFailedResult` pins the no-throw failure path; shared `ReadWebRequestResult` + `finally { request.Dispose(); }` in both coroutine and Task paths; manual device check with a real URI in Task 4.

---

### Task 1: Default tracking helpers (`PerfettoMarker`, `ScopedSlice(name)`)

**Files:**
- Create: `UnityPerfettoPackage/Runtime/PerfettoMarker.cs`, `UnityPerfettoPackage/Runtime/PerfettoMarker.cs.meta`
- Create: `UnityPerfettoPackage/Tests/EditMode/PerfettoMarkerEditModeTests.cs`, `UnityPerfettoPackage/Tests/EditMode/PerfettoMarkerEditModeTests.cs.meta`
- Modify: `UnityPerfettoPackage/Runtime/Perfetto.cs` (`ScopedSlice` overload + `internal static void SetLastError`)

**Interfaces:**
- Consumes: `Perfetto.BeginSlice(string, string)`, `Perfetto.EndSlice(string)`, `Perfetto.ScopedSlice(string, string)`.
- Produces:
  - `public const string PerfettoMarker.DefaultCategory = "unity";`
  - `public sealed class PerfettoMarker` with `public PerfettoMarker(string name, string category = PerfettoMarker.DefaultCategory)`, `public string Name { get; }`, `public string Category { get; }`, `public IDisposable Auto()`, `public void Begin()`, `public void End()`.
  - `public static IDisposable Perfetto.ScopedSlice(string name)` → `ScopedSlice(PerfettoMarker.DefaultCategory, name)`.
  - `internal static void Perfetto.SetLastError(string error)` (sets `_lastError`).
- `Auto()` calls `BeginSlice(Category, Name)` and returns one cached private `IDisposable` whose `Dispose()` calls `EndSlice(Category)` once per `Auto()` call (idempotent per scope, like Unity's `ProfilerMarker`). Constructor normalizes null/empty `category` to `DefaultCategory` and null/empty `name` to `"unnamed"`.

- [ ] **Step 1: Write the failing tests** in `UnityPerfettoPackage/Tests/EditMode/PerfettoMarkerEditModeTests.cs`:
  - `Marker_Auto_BeginsAndEndsSliceWithoutThrow`: `Assert.DoesNotThrow` around `using (marker.Auto()) { }` and around an explicit `var scope = marker.Auto(); scope.Dispose(); scope.Dispose();`.
  - `Marker_BeginEnd_DoNotThrow`: `Assert.DoesNotThrow(() => { marker.Begin(); marker.End(); });`.
  - `Marker_DefaultsAndNormalization`: `new PerfettoMarker("Work").Category == "unity"` and `.Name == "Work"`; `new PerfettoMarker(null, null).Category == "unity"` and `.Name == "unnamed"`; `new PerfettoMarker("Work", "frame").Category == "frame"`.
  - `ScopedSlice_NameOverload_DoesNotThrow`: `Assert.DoesNotThrow` around `using (Perfetto.ScopedSlice("Work")) { }` and double dispose.

- [ ] **Step 2: Run tests to verify they fail**

Run: sync package to scratch project, then `unity test ../opencode-pkgtest --mode EditMode --output /tmp/opencode/task1-red.xml`
Expected: FAIL — compile errors for missing `PerfettoMarker` and `ScopedSlice(string)`.

- [ ] **Step 3: Implement the helper**

Write `PerfettoMarker.cs` + `.meta` (fresh GUID), add the `ScopedSlice(string name)` overload and `SetLastError` in `Perfetto.cs` (no changes to existing method bodies).

- [ ] **Step 4: Run tests to verify they pass**

Run: sync + `unity test ../opencode-pkgtest --mode EditMode --output /tmp/opencode/task1-green.xml`
Expected: PASS, all EditMode tests green (`failed="0"`).

- [ ] **Step 5: Commit**

```bash
git add UnityPerfettoPackage/Runtime/PerfettoMarker.cs UnityPerfettoPackage/Runtime/PerfettoMarker.cs.meta UnityPerfettoPackage/Runtime/Perfetto.cs UnityPerfettoPackage/Tests/EditMode/PerfettoMarkerEditModeTests.cs UnityPerfettoPackage/Tests/EditMode/PerfettoMarkerEditModeTests.cs.meta
git commit -m "feat(unity): add ProfilerMarker-style default tracking scope"
```

---

### Task 2: `PerfettoTraceConfig` validation and sync status loaders

**Files:**
- Create: `UnityPerfettoPackage/Runtime/PerfettoTraceConfig.cs`, `UnityPerfettoPackage/Runtime/PerfettoTraceConfig.cs.meta`
- Create: `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigEditModeTests.cs`, `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigEditModeTests.cs.meta`

**Interfaces:**
- Consumes: `Perfetto.StartSession(byte[])`, `Perfetto.SetLastError(string)`.
- Produces (all `public static` in `PerfettoTraceConfig`):
  - `public const int MaxConfigBytes = 1024 * 1024;`
  - `public const float DefaultTimeoutSeconds = 10f;`
  - `public static PerfettoStatus ValidateConfigBytes(byte[] config, out string error)`
  - `public static PerfettoStatus ValidateHttpUri(string uri, out string error)`
  - `public static PerfettoStatus TryLoadFromFile(string path, out byte[] config, out string error)` and overload without `error`
  - `public static PerfettoStatus TryLoadFromResources(string resourcePath, out byte[] config, out string error)` and overload without `error`
  - `public static PerfettoStatus StartSessionFromFile(string path, out string error)` and `StartSessionFromResources(string resourcePath, out string error)`
- `out byte[] config` is `null` on any failure; `error` is null/empty on `Ok` and a descriptive message otherwise. Loaders publish `error` via `Perfetto.SetLastError` on failure. `TryLoadFromResources` uses `Resources.Load<TextAsset>(resourcePath)` and `textAsset.bytes`. Catch all expected IO/Unity exceptions; never throw.

- [ ] **Step 1: Write the failing tests** in `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigEditModeTests.cs`:
  - `ValidateConfigBytes_AcceptsSmallNonEmptyBuffer`: `new byte[] { 0x0a, 0x01 }` → `Ok`, error null/empty.
  - `ValidateConfigBytes_RejectsNullOrEmptyOrOversized`: `null`, `Array.Empty<byte>()`, `new byte[PerfettoTraceConfig.MaxConfigBytes + 1]` → `InvalidArgument`, non-empty error.
  - `ValidateHttpUri_AcceptsHttpAndHttps`: `"http://example.com/cfg.binpb"` and `"https://example.com/cfg.binpb"` → `Ok`.
  - `ValidateHttpUri_RejectsInvalid`: `null`, `""`, `"   "`, `"cfg.binpb"`, `"/tmp/cfg.binpb"`, `"file:///tmp/cfg.binpb"`, `"ftp://example.com/cfg.binpb"` → `InvalidArgument`, non-empty error.
  - `TryLoadFromFile_LoadsTempFile`: create temp `.binpb` file with `{ 0x0a, 0x02, 0x12, 0x03 }`, assert `Ok`, `config` equals written bytes, error empty; delete file in `finally`.
  - `TryLoadFromFile_RejectsNullEmptyMissingAndEmptyFile`: `null`, `"  "`, nonexistent path, zero-byte temp file → `InvalidArgument`, `config == null`, non-empty error.
  - `TryLoadFromResources_MissingResource_ReturnsInvalidArgument`: `"definitely_missing_perfetto_config"` → `InvalidArgument`, `config == null`, non-empty error.
  - `StartSessionFromFile_MissingPath_ReturnsInvalidArgument`, `StartSessionFromFile_ValidBytes_OffAndroidReturnsNotSupported` (accept `NotSupported` or `Ok` so Android runtime also passes).

- [ ] **Step 2: Run tests to verify they fail**

Run: sync + `unity test ../opencode-pkgtest --mode EditMode --output /tmp/opencode/task2-red.xml`
Expected: FAIL — compile errors for missing `PerfettoTraceConfig`.

- [ ] **Step 3: Implement `PerfettoTraceConfig` validation, sync loaders, and session conveniences**

Implement only the Task 2 surface (web coroutine/Task methods come in Task 3), using `System.IO`, `System`, `UnityEngine`. Keep `CreateWebRequest` / `ReadWebRequestResult` internal for Task 3.

- [ ] **Step 4: Run tests to verify they pass**

Run: sync + `unity test ../opencode-pkgtest --mode EditMode --output /tmp/opencode/task2-green.xml`
Expected: PASS, all EditMode tests green.

- [ ] **Step 5: Commit**

```bash
git add UnityPerfettoPackage/Runtime/PerfettoTraceConfig.cs UnityPerfettoPackage/Runtime/PerfettoTraceConfig.cs.meta UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigEditModeTests.cs UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigEditModeTests.cs.meta
git commit -m "feat(unity): add TraceConfig validation and sync loaders"
```

---

### Task 3: Coroutine and Task web loaders

**Files:**
- Modify: `UnityPerfettoPackage/Runtime/PerfettoTraceConfig.cs`
- Create: `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigWebEditModeTests.cs`, `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigWebEditModeTests.cs.meta`

**Interfaces:**
- Consumes: Task 2's `ValidateHttpUri`, `DefaultTimeoutSeconds`, `MaxConfigBytes`, `Perfetto.SetLastError`, `Perfetto.StartSession`.
- Produces (all `public static` in `PerfettoTraceConfig`):
  - `public readonly struct PerfettoTraceConfigLoadResult` with `public readonly PerfettoStatus Status; public readonly byte[] Config; public readonly string Error; public bool IsOk => Status == PerfettoStatus.Ok;` and constructor `(PerfettoStatus status, byte[] config, string error)`.
  - `public static IEnumerator LoadFromUri(string uri, Action<byte[], PerfettoStatus, string> onComplete)` — invokes callback exactly once, with `config == null` on failure.
  - `public static IEnumerator StartSessionFromUri(string uri, Action<PerfettoStatus, string> onComplete)` — downloads then calls `Perfetto.StartSession(config)`.
  - `public static Task<PerfettoTraceConfigLoadResult> LoadFromUriAsync(string uri)`
  - `public static Task<PerfettoStatus> StartSessionFromUriAsync(string uri)` — publishes error via `Perfetto.SetLastError`.
- Shared internals: `CreateWebRequest(string uri, out PerfettoStatus status, out string error)` (validates URI, `UnityWebRequest.Get(uri)` with `DownloadHandlerBuffer` and `timeout = DefaultTimeoutSeconds`) and `ReadWebRequestResult(UnityWebRequest request, out byte[] config, out PerfettoStatus status, out string error)` (checks `isNetworkError`, `isHttpError`, 2xx HTTP status, then `ValidateConfigBytes`). Both paths dispose `UnityWebRequest` in `finally` and call `Perfetto.SetLastError(error)` on failure. Invalid URI short-circuits before creating a request.

- [ ] **Step 1: Write the failing tests** in `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigWebEditModeTests.cs` (drive coroutines by manually iterating `IEnumerator` with `while (e.MoveNext()) { }`; no live network needed):
  - `LoadFromUri_InvalidUri_InvokesCallbackOnceWithInvalidArgument`: uri `"file:///tmp/cfg.binpb"`; assert call count 1, status `InvalidArgument`, config null, error non-empty.
  - `LoadFromUri_NullCallback_DoesNotThrow` for invalid URI.
  - `StartSessionFromUri_InvalidUri_InvokesCallbackWithInvalidArgument`.
  - `LoadFromUriAsync_InvalidUri_ReturnsFailedResult`: `.GetAwaiter().GetResult()` → `Status == InvalidArgument`, `Config == null`, `Error` non-empty, `IsOk == false`, and `Perfetto.LastError` non-empty.
  - `LoadFromUriAsync_NullUri_ReturnsInvalidArgument`.
  - `StartSessionFromUriAsync_InvalidUri_ReturnsInvalidArgument`.

- [ ] **Step 2: Run tests to verify they fail**

Run: sync + `unity test ../opencode-pkgtest --mode EditMode --output /tmp/opencode/task3-red.xml`
Expected: FAIL — compile errors for missing web methods / `PerfettoTraceConfigLoadResult`.

- [ ] **Step 3: Implement coroutine and Task web loaders**

Use `request.SendWebRequest()` with `yield return` in the coroutine path and `.completed +=` with `TaskCompletionSource<PerfettoTraceConfigLoadResult>` in the Task path; invoke callbacks/TCS results outside `finally` after disposing the request.

- [ ] **Step 4: Run tests to verify they pass**

Run: sync + `unity test ../opencode-pkgtest --mode EditMode --output /tmp/opencode/task3-green.xml`
Expected: PASS, all EditMode tests green.

- [ ] **Step 5: Commit**

```bash
git add UnityPerfettoPackage/Runtime/PerfettoTraceConfig.cs UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigWebEditModeTests.cs UnityPerfettoPackage/Tests/EditMode/PerfettoTraceConfigWebEditModeTests.cs.meta
git commit -m "feat(unity): add coroutine and Task TraceConfig web loaders"
```

---

### Task 4: README examples and full verification

**Files:**
- Modify: `UnityPerfettoPackage/README.md`

- [ ] **Step 1: Document the new helpers in `UnityPerfettoPackage/README.md`**

Add two sections (after "Custom session config"):
- "Default tracking helpers": `PerfettoMarker` (`Auto()`/`Begin()`/`End()`, default `"unity"` category) and `Perfetto.ScopedSlice(name)`, with copy-paste C# snippets.
- "Loading a TraceConfig": examples for `TryLoadFromFile`, `TryLoadFromResources` (`.bytes` asset under `Assets/Resources/`), coroutine `LoadFromUri` / `StartSessionFromUri`, `async Task` `LoadFromUriAsync` / `StartSessionFromUriAsync`, plus notes on `ValidateConfigBytes`/`ValidateHttpUri`, 1 MiB cap, 10 s timeout, `Perfetto.LastError`, and binary `.binpb`/`.pb` vs textproto.

- [ ] **Step 2: Run full EditMode and PlayMode verification**

Run: sync + `unity test ../opencode-pkgtest --mode EditMode --output /tmp/opencode/final-editmode.xml` and `unity test ../opencode-pkgtest --mode PlayMode --output /tmp/opencode/final-playmode.xml`
Expected: both `failed="0"` with all existing + new tests discovered (EditMode count greater than the original 8).

- [ ] **Step 3: Check Unity asset metadata and diff hygiene**

Verify every new `.cs` has a `.meta` with a unique GUID, `git status` shows only intended files, and no binary/LFS changes were made.

- [ ] **Step 4: Commit**

```bash
git add UnityPerfettoPackage/README.md
git commit -m "docs(unity): document TraceConfig loaders and default tracking helpers"
```
