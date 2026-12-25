# TraceConfig Helper Loaders & Default Tracking Helpers Design

## Intent

Make `com.hamersoft.unityperfetto` easier to adopt from Unity code (board card
`trace-config-helper-loaders`, plus the new description about a `ProfilerMarker`-like
`using` scope): provide no-throw helpers to load a binary Perfetto `TraceConfig`
from disk, `Resources`, or an http/https URI, and a reusable default-category
tracking marker built on the existing slice API.

## Goals
- Load `TraceConfig` bytes for `Perfetto.StartSession(byte[])` from:
  - a filesystem path (e.g. `Application.persistentDataPath`),
  - a Unity `Resources` `TextAsset` (`.bytes`),
  - an http/https URI, both as a coroutine and as an `async Task`.
- Offer status-returning (`PerfettoStatus`), coroutine, and Task variants so callers
  can pick the style that fits their code without duplicating validation or download logic.
- Add `PerfettoMarker` (Unity `ProfilerMarker`-style `Auto()` / `Begin()` / `End()`)
  with default category `"unity"`, plus a `Perfetto.ScopedSlice(name)` default-category overload.
- Keep everything runtime-safe (no-throw), validate null/empty/malformed input,
  document the binary `.binpb`/`.pb` format, and add EditMode tests + README examples.

## Non-goals / Anti-goals
- No protobuf parsing/serialization in C# (no new dependency): validation checks
  path/URI/byte constraints only; structural protobuf validity is decided by native `StartSession`.
- No automatic Unity instrumentation or new native C API.
- No textproto support (only binary serialized `TraceConfig` bytes).
- No breaking changes to `Hamersoft.UnityPerfetto.Perfetto`.

## Constraints
- Unity 2019.4+ baseline, C# 7.3 (no C# 8+ syntax, no `UnityWebRequest.Result`).
- Fixed native categories: `default`, `unity`, `android`, `cpu`, `frame`;
  default helper category is `"unity"`.
- `async Task` must work on Unity 2019.4: use `UnityWebRequest.SendWebRequest()`
  with `completed` + `TaskCompletionSource` (not `await` on `AsyncOperation`).
- Every new runtime `.cs` needs a matching `.meta` file (existing MonoImporter format).

## Approaches Considered
1. **Status sync + coroutine + Task variants sharing one core (chosen).** Sync
   `TryLoad...` return `PerfettoStatus`; web loading exposes both `IEnumerator` and
   `Task<PerfettoTraceConfigLoadResult>` built on a shared `UnityWebRequest` setup
   and shared response validation. Matches the existing status-based API and gives
   every caller a native style without code duplication.
2. **Nullable `byte[]` loaders only.** Smaller surface but loses structured errors
   and cannot provide distinct status/coroutine/Task variants. Rejected.
3. **Task-only web loader.** Clean async code but awkward for `MonoBehaviour`
   callers on Unity 2019.4 without extra plumbing. Rejected.

## Chosen Design

### `Runtime/PerfettoTraceConfig.cs` — `public static class PerfettoTraceConfig`
- Constants: `public const int MaxConfigBytes = 1024 * 1024;` and
  `public const float DefaultTimeoutSeconds = 10f;`.
- Pure validation helpers (no UnityEngine dependency beyond the file itself):
  - `public static PerfettoStatus ValidateConfigBytes(byte[] config, out string error)`:
    `Ok` for non-null, non-empty, `<= MaxConfigBytes`; `InvalidArgument` otherwise.
  - `public static PerfettoStatus ValidateHttpUri(string uri, out string error)`:
    `Ok` for absolute `http`/`https` URIs; `InvalidArgument` for null, whitespace,
    relative paths, or other schemes.
- `public readonly struct PerfettoTraceConfigLoadResult` with
  `PerfettoStatus Status`, `byte[] Config`, `string Error`, and `bool IsOk`.
  Used by the Task API since async methods cannot have `out` parameters.
- Sync status loaders (also work in Editor / non-Android, so they are EditMode-testable):
  - `public static PerfettoStatus TryLoadFromFile(string path, out byte[] config, out string error)`
    and `TryLoadFromFile(string path, out byte[] config)`.
  - `public static PerfettoStatus TryLoadFromResources(string resourcePath, out byte[] config, out string error)`
    and `TryLoadFromResources(string resourcePath, out byte[] config)`.
  - `public static PerfettoStatus StartSessionFromFile(string path, out string error)`
    and `StartSessionFromResources(string resourcePath, out string error)`
    (load, then call `Perfetto.StartSession(config)`).
- Coroutine web API:
  - `public static IEnumerator LoadFromUri(string uri, Action<byte[], PerfettoStatus, string> onComplete)`
    (`onComplete` always invoked once, with `config == null` on failure).
  - `public static IEnumerator StartSessionFromUri(string uri, Action<PerfettoStatus, string> onComplete)`.
- Task web API:
  - `public static Task<PerfettoTraceConfigLoadResult> LoadFromUriAsync(string uri)`.
  - `public static Task<PerfettoStatus> StartSessionFromUriAsync(string uri)`
    (error available via `Perfetto.LastError`).
- Shared internals: `CreateWebRequest(string uri, out PerfettoStatus status, out string error)`
  (validates URI, creates `UnityWebRequest.Get(uri)` with `DownloadHandlerBuffer`
  and `timeout`) and `ReadWebRequestResult(UnityWebRequest request,
  out byte[] config, out PerfettoStatus status, out string error)`
  (checks `isNetworkError`, `isHttpError`, HTTP 2xx, then `ValidateConfigBytes`).
  Both coroutine and Task paths dispose the request in `finally` and call
  `Perfetto.SetLastError(error)` on failure so `Perfetto.LastError` stays useful.
- Error statuses: `InvalidArgument` for null/empty/oversized input, bad URI,
  missing file/resource, or non-2xx/invalid payload; `Internal` for caught IO
  or web exceptions. No method throws.

### `Runtime/PerfettoMarker.cs` — `public sealed class PerfettoMarker`
- `public const string DefaultCategory = "unity";`
- `public PerfettoMarker(string name, string category = DefaultCategory)`:
  normalizes null/empty `category` to `DefaultCategory` and null/empty `name` to `"unnamed"`.
- `public IDisposable Auto()`: calls `Perfetto.BeginSlice(Category, Name)` and returns
  a cached private `IDisposable` scope whose `Dispose` calls `Perfetto.EndSlice(Category)`
  (single-use per `Auto()` call, idempotent, like Unity's `ProfilerMarker`).
- `public void Begin()` / `public void End()` for explicit start/stop.
- `public string Name { get; }`, `public string Category { get; }`.

### `Runtime/Perfetto.cs` — small additive change
- `public static IDisposable ScopedSlice(string name)` → `ScopedSlice(PerfettoMarker.DefaultCategory, name)`.
- `internal static void SetLastError(string error)` for loaders to publish diagnostics.

### Docs & tests
- `UnityPerfettoPackage/README.md`: "Default tracking helpers" (`PerfettoMarker`,
  `ScopedSlice(name)`) and "Loading a TraceConfig" sections with file, Resources,
  coroutine, and Task examples, validation rules, and `.bytes`/binary `.binpb` notes.
- `UnityPerfettoPackage/Tests/EditMode/`: tests for `ValidateConfigBytes`,
  `ValidateHttpUri`, file loader (temp file success / missing / empty / oversized),
  missing Resources, invalid URI via coroutine and Task (no network needed),
  `StartSessionFromFile` status, and `PerfettoMarker` `Auto()`/`Begin()`/`End()`/double-dispose.

## Verification
- EditMode + PlayMode tests via Unity Test Runner (`UnityPerfettoMono` / `UnityPerfettoCoreCLR`).
- Confirm new `.cs` files have `.meta` files so Unity import is stable.
- Manual (Android device, optional): drop `.bytes` config in `Resources` or point
  URI at a local test server, start session with loaded config, emit a marker slice,
  pull `.pftrace` and open in https://ui.perfetto.dev.
