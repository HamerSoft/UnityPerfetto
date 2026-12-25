# UnityPerfetto Package Adoption Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make `com.hamersoft.unityperfetto` easy to adopt in an external Unity Android project by adding a drop-in runtime bootstrap, a small stop-and-save helper, and a 5-minute README/samples recipe for APK, UaaL, and both.

**Architecture:** Add two additive runtime classes in `UnityPerfettoPackage/Runtime/` (`PerfettoTrace` static helper, `PerfettoBootstrap` MonoBehaviour) that compose the existing static `Perfetto` API; no native changes, no defines, no behavior changes to existing API. Document install/recipes in package README and example sample docs.

**Tech Stack:** Unity C# package (`com.hamersoft.unityperfetto`, Unity 2019.4+), NUnit EditMode/PlayMode tests, Unity 6000.4.11f1 for test runs.

**Spec:** `docs/superpowers/specs/2026-12-25-unityperfetto-package-adoption-design.md`

## Global Constraints

- Keep public C# API backwards compatible; existing `Hamersoft.UnityPerfetto.Perfetto` behavior unchanged.
- No scripting defines, ProjectSettings changes, or editor/build hooks required for consumers.
- Android runtime only; Editor/non-Android paths remain safe no-op / return `NotSupported` and never throw.
- Fixed categories remain `default`, `unity`, `android`, `cpu`, `frame`; process-global native singleton (one Init/StartSession owner).
- `InProcess` supports session stop/readback; `System` backend does not.
- New Unity package files under `Runtime/`/`Tests/` need matching `.meta` files.

## Review Focus

- `StopSessionAndSave` must not leak/lose trace bytes on fallback: if `StopSessionToFile` fails but `StopSession(out bytes)` succeeds, it writes bytes and returns `Ok` with a valid `savedPath`.
- Invalid save inputs (`null`/bad directory situations) must return a non-throwing failure status and set `error`/`Perfetto.LastError` (never throw).
- `PerfettoBootstrap` must not claim a session it did not start: if `StartSession` fails, `SessionActive` stays false and status/error are surfaced.
- `showOnScreenControls` default is on for easy adoption but must be disableable (no forced IMGUI).
- UaaL recipe must state session ownership coordination (host or Unity owns Init/StartSession, not both blindly) and the `category|trackId` cookie / `PerfettoCrossBoundary` GameObject name.

---

### Task 1: Add `PerfettoTrace` stop-and-save helper

**Files:**
- Create: `UnityPerfettoPackage/Runtime/PerfettoTrace.cs`
- Create: `UnityPerfettoPackage/Runtime/PerfettoTrace.cs.meta`
- Create: `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceEditModeTests.cs`
- Create: `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceEditModeTests.cs.meta`

**Interfaces:**
- Consumes: `Perfetto.StopSessionToFile(string)`, `Perfetto.StopSession(out byte[])`, `Perfetto.LastError`, `PerfettoStatus`.
- Produces: `Hamersoft.UnityPerfetto.PerfettoTrace` with:
  - `public static string GetDefaultTraceDirectory()` (returns `Application.persistentDataPath`)
  - `public static string MakeTracePath(string directory = null, string filePrefix = "unityperfetto")` (returns full `*.pftrace` path; uses default dir when null/empty; sanitizes empty prefix to `"unityperfetto"`)
  - `public static PerfettoStatus StopSessionAndSave(out string savedPath, out string error, string directory = null, string filePrefix = "unityperfetto")`

- [ ] **Step 1: Write the failing tests**

```csharp
using System;
using System.IO;
using NUnit.Framework;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class PerfettoTraceEditModeTests
    {
        [Test]
        public void MakeTracePath_UsesDefaultDirectoryAndPrefix()
        {
            var path = PerfettoTrace.MakeTracePath();
            StringAssert.StartsWith(PerfettoTrace.GetDefaultTraceDirectory(), path);
            StringAssert.Contains("unityperfetto-", Path.GetFileName(path));
            StringAssert.EndsWith(".pftrace", path);
        }

        [Test]
        public void MakeTracePath_UsesProvidedDirectoryAndSanitizesPrefix()
        {
            var dir = Path.Combine(Path.GetTempPath(), "up-trace-" + Guid.NewGuid().ToString("N"));
            var path = PerfettoTrace.MakeTracePath(dir, "  ");
            StringAssert.StartsWith(dir, path);
            StringAssert.Contains("unityperfetto-", Path.GetFileName(path));
            StringAssert.EndsWith(".pftrace", path);
        }

        [Test]
        public void StopSessionAndSave_NoSession_ReturnsNonOkAndSetsError()
        {
            var dir = Path.Combine(Path.GetTempPath(), "up-trace-" + Guid.NewGuid().ToString("N"));
            var status = PerfettoTrace.StopSessionAndSave(out var savedPath, out var error, dir, "testtrace");
            Assert.That(status, Is.Not.EqualTo(PerfettoStatus.Ok));
            Assert.That(savedPath, Is.Null.Or.Empty);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
            Assert.That(Perfetto.LastError, Is.Not.Null.And.Not.Empty);
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `/home/plcbo/Unity/Hub/Editor/6000.4.11f1/Editor/Unity -batchmode -nographics -projectPath UnityPerfettoMono -runTests -testPlatform EditMode -testFilter Hamersoft.UnityPerfetto.Tests.PerfettoTraceEditModeTests -testResults /tmp/opencode/perfetto-trace-editmode.xml -logFile /tmp/opencode/perfetto-trace-editmode.log`
Expected: FAIL because `PerfettoTrace` does not exist.

- [ ] **Step 3: Implement `PerfettoTrace`**

Create `UnityPerfettoPackage/Runtime/PerfettoTrace.cs`:

```csharp
using System;
using System.IO;
using UnityEngine;

namespace Hamersoft.UnityPerfetto
{
    public static class PerfettoTrace
    {
        public static string GetDefaultTraceDirectory()
        {
            return Application.persistentDataPath;
        }

        public static string MakeTracePath(string directory = null, string filePrefix = "unityperfetto")
        {
            var dir = string.IsNullOrWhiteSpace(directory) ? GetDefaultTraceDirectory() : directory;
            var prefix = string.IsNullOrWhiteSpace(filePrefix) ? "unityperfetto" : filePrefix.Trim();
            var name = prefix + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".pftrace";
            return Path.Combine(dir, name);
        }

        public static PerfettoStatus StopSessionAndSave(out string savedPath, out string error, string directory = null, string filePrefix = "unityperfetto")
        {
            savedPath = null;
            error = null;
            try
            {
                var dir = string.IsNullOrWhiteSpace(directory) ? GetDefaultTraceDirectory() : directory;
                if (string.IsNullOrWhiteSpace(dir))
                {
                    error = "Trace directory is required.";
                    Perfetto.SetLastError(error);
                    return PerfettoStatus.InvalidArgument;
                }

                Directory.CreateDirectory(dir);
                var path = MakeTracePath(dir, filePrefix);

                var status = Perfetto.StopSessionToFile(path);
                if (status == PerfettoStatus.Ok)
                {
                    savedPath = path;
                    return PerfettoStatus.Ok;
                }

                var bytesStatus = Perfetto.StopSession(out var bytes);
                if (bytesStatus == PerfettoStatus.Ok && bytes != null && bytes.Length > 0)
                {
                    File.WriteAllBytes(path, bytes);
                    savedPath = path;
                    return PerfettoStatus.Ok;
                }

                error = "StopSessionToFile failed: " + status + "; StopSession failed: " + bytesStatus + " (" + Perfetto.LastError + ")";
                Perfetto.SetLastError(error);
                return status != PerfettoStatus.Ok ? status : bytesStatus;
            }
            catch (Exception e)
            {
                error = "Failed to save Perfetto trace: " + e.Message;
                Perfetto.SetLastError(error);
                return PerfettoStatus.Internal;
            }
        }
    }
}
```

Create matching `.meta` files with unique GUIDs (`UnityPerfettoPackage/Runtime/PerfettoTrace.cs.meta`, `UnityPerfettoPackage/Tests/EditMode/PerfettoTraceEditModeTests.cs.meta`) using standard Unity MonoImporter format.

- [ ] **Step 4: Run test to verify it passes**

Run: `/home/plcbo/Unity/Hub/Editor/6000.4.11f1/Editor/Unity -batchmode -nographics -projectPath UnityPerfettoMono -runTests -testPlatform EditMode -testFilter Hamersoft.UnityPerfetto.Tests.PerfettoTraceEditModeTests -testResults /tmp/opencode/perfetto-trace-editmode.xml -logFile /tmp/opencode/perfetto-trace-editmode.log`
Expected: PASS (3 tests).

- [ ] **Step 5: Commit**

```bash
git add UnityPerfettoPackage/Runtime/PerfettoTrace.cs UnityPerfettoPackage/Runtime/PerfettoTrace.cs.meta UnityPerfettoPackage/Tests/EditMode/PerfettoTraceEditModeTests.cs UnityPerfettoPackage/Tests/EditMode/PerfettoTraceEditModeTests.cs.meta
git commit -m "feat(unity): add PerfettoTrace stop-and-save helper"
```

### Task 2: Add `PerfettoBootstrap` runtime component

**Files:**
- Create: `UnityPerfettoPackage/Runtime/PerfettoBootstrap.cs`
- Create: `UnityPerfettoPackage/Runtime/PerfettoBootstrap.cs.meta`
- Create: `UnityPerfettoPackage/Tests/EditMode/PerfettoBootstrapEditModeTests.cs`
- Create: `UnityPerfettoPackage/Tests/EditMode/PerfettoBootstrapEditModeTests.cs.meta`

**Interfaces:**
- Consumes: `Perfetto.Init/StartSession/Shutdown/LastError/IsInitialized`, `PerfettoTrace.StopSessionAndSave`.
- Produces: `Hamersoft.UnityPerfetto.PerfettoBootstrap : MonoBehaviour` with serialized fields:
  - `backend` default `PerfettoBackend.InProcess`
  - `autoStartSession` default `true`
  - `startOnEnable` default `true`
  - `stopAndSaveOnDisable` default `true`
  - `traceFilePrefix` default `"unityperfetto"`
  - `showOnScreenControls` default `true`
  - `logToConsole` default `true`
  Public members: `bool SessionActive { get; }`, `string LastTracePath { get; }`, `PerfettoStatus LastStatus { get; }`, `string LastErrorMessage { get; }`, `PerfettoStatus StartTracing()`, `PerfettoStatus StopAndSaveTrace()`, `void StopTracing()`, `void ShutdownTracing()`.

- [ ] **Step 1: Write the failing tests**

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class PerfettoBootstrapEditModeTests
    {
        [Test]
        public void Defaults_AreAdoptionFriendly()
        {
            var go = new GameObject("PerfettoBootstrapTest");
            try
            {
                var bootstrap = go.AddComponent<PerfettoBootstrap>();
                Assert.That(bootstrap.backend, Is.EqualTo(PerfettoBackend.InProcess));
                Assert.That(bootstrap.autoStartSession, Is.True);
                Assert.That(bootstrap.startOnEnable, Is.True);
                Assert.That(bootstrap.stopAndSaveOnDisable, Is.True);
                Assert.That(bootstrap.traceFilePrefix, Is.EqualTo("unityperfetto"));
                Assert.That(bootstrap.showOnScreenControls, Is.True);
                Assert.That(bootstrap.logToConsole, Is.True);
                Assert.That(bootstrap.SessionActive, Is.False);
                Assert.That(bootstrap.LastTracePath, Is.Null.Or.Empty);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `/home/plcbo/Unity/Hub/Editor/6000.4.11f1/Editor/Unity -batchmode -nographics -projectPath UnityPerfettoMono -runTests -testPlatform EditMode -testFilter Hamersoft.UnityPerfetto.Tests.PerfettoBootstrapEditModeTests -testResults /tmp/opencode/perfetto-bootstrap-editmode.xml -logFile /tmp/opencode/perfetto-bootstrap-editmode.log`
Expected: FAIL because `PerfettoBootstrap` does not exist.

- [ ] **Step 3: Implement `PerfettoBootstrap`**

Create `UnityPerfettoPackage/Runtime/PerfettoBootstrap.cs`. Implementation rules:
- `[AddComponentMenu("Perfetto/Perfetto Bootstrap")]`, `[DisallowMultipleComponent]`.
- Serialized fields with defaults listed above.
- `StartTracing()`: call `Perfetto.Init(backend)`; if `autoStartSession` call `Perfetto.StartSession()` and set `SessionActive = (start == PerfettoStatus.Ok)`; do **not** mark active on failure. Capture `LastStatus`/`LastErrorMessage = Perfetto.LastError`; `Debug.Log` when `logToConsole`.
- `StopAndSaveTrace()`: if not active return `PerfettoStatus.NoSession` with error; call `PerfettoTrace.StopSessionAndSave(out path, out err, null, traceFilePrefix)`; clear `SessionActive` on Ok or when session is no longer valid; store `LastTracePath/LastStatus/LastErrorMessage`.
- `StopTracing()`: discard path by calling `Perfetto.StopSession(out _)` only when active; clear active; record status.
- `ShutdownTracing()`: stop/discard if active when configured? (keep simple: if active call `StopAndSaveTrace()` only when `stopAndSaveOnDisable` is true, else `StopTracing()`), then `Perfetto.Shutdown()`.
- Lifecycle: `OnEnable()` starts when `startOnEnable`; `OnDisable()` saves/discards when `stopAndSaveOnDisable` (and only if active) then does not auto-shutdown the global singleton unless explicitly requested (avoid fighting host ownership); `OnDestroy()` calls `ShutdownTracing()` only when this component started tracing. Keep ownership conservative.
- `OnGUI()`: only when `showOnScreenControls`; minimal IMGUI box with status, last trace path, `Start Tracing` / `Stop & Save Trace` button (toggles by `SessionActive`). No layout assumptions beyond a small screen-safe area.
- Never throw; catch `Exception` and surface via `LastErrorMessage`/log.

Create matching `.meta`.

- [ ] **Step 4: Run test to verify it passes**

Run: `/home/plcbo/Unity/Hub/Editor/6000.4.11f1/Editor/Unity -batchmode -nographics -projectPath UnityPerfettoMono -runTests -testPlatform EditMode -testFilter Hamersoft.UnityPerfetto.Tests.PerfettoBootstrapEditModeTests -testResults /tmp/opencode/perfetto-bootstrap-editmode.xml -logFile /tmp/opencode/perfetto-bootstrap-editmode.log`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add UnityPerfettoPackage/Runtime/PerfettoBootstrap.cs UnityPerfettoPackage/Runtime/PerfettoBootstrap.cs.meta UnityPerfettoPackage/Tests/EditMode/PerfettoBootstrapEditModeTests.cs UnityPerfettoPackage/Tests/EditMode/PerfettoBootstrapEditModeTests.cs.meta
git commit -m "feat(unity): add PerfettoBootstrap runtime component"
```

### Task 3: Docs, sample wiring, and verification

**Files:**
- Modify: `UnityPerfettoPackage/README.md`
- Modify: `UnityPerfettoPackage/Samples~/Example/README.md`
- Modify: `UnityPerfettoPackage/CHANGELOG.md`
- (No code changes required) `UnityPerfettoPackage/Samples~/Example/PerfettoCrossBoundaryReceiver.cs` stays as the ready-to-copy UaaL receiver.

**Interfaces:**
- Produces: user-facing quickstart/recipes aligned with `Perfetto`, `PerfettoTrace`, `PerfettoBootstrap`, and existing UaaL flow.

- [ ] **Step 1: Update `UnityPerfettoPackage/README.md`**

Add/reshape sections (keep existing detailed API sections, but put quickstart first):
- `## Getting started in 5 minutes` with install options: UPM git URL (`https://github.com/HamerSoft/UnityPerfetto.git?path=UnityPerfettoPackage#<tag>` / `main`), local path/package copy (`Packages/com.hamersoft.unityperfetto` or add local package), and “what ships” (Runtime API, `PerfettoBootstrap`, 3-ABI Android libs, `Samples~/Example`).
- Minimal copy-paste C# example using static API (`Init(InProcess)` -> `StartSession()` -> slice/instant/counter/async -> `PerfettoTrace.StopSessionAndSave(...)` or `StopSession(out byte[])` -> `Shutdown`) and mention `PerfettoBootstrap` as no-code drop-in.
- “Pull and open trace” with `adb shell run-as <app-id> ls files` / `adb exec-out run-as <app-id> cat ... > trace.pftrace` (note: app-readable persistentDataPath) and open in `https://ui.perfetto.dev`.
- “Rules / gotchas”: Android runtime only (Editor/desktop safe no-op), fixed categories, default vs custom binary `TraceConfig` bytes, `InProcess` vs `System`, process-global native singleton (one owner of Init/StartSession), `LastError`.
- Recipes:
  1. **Regular Android APK**: install package -> add `PerfettoBootstrap` component (or call static API) -> build APK normally -> pull trace.
  2. **UaaL (Android host + Unity)**: install `PerfettoBindings-<version>.aar` in host (`implementation(files("libs/PerfettoBindings-<version>.aar"))` or module), copy `PerfettoCrossBoundaryReceiver.cs` onto a GameObject named `PerfettoCrossBoundary`, Kotlin `Perfetto.init`/`startSession` + `val cookie = Perfetto.beginAsync("android","host_to_unity")` + `UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)`, coordinate ownership (host owns session OR Unity owns session; do not double-start/stop), pull trace.
  3. **Both**: use same Unity-side `PerfettoBootstrap`/API for standalone APK; in UaaL build the host adds AAR + cross-boundary messages and owns session start/stop (disable Unity auto-start or gate it) so one owner controls the session.

- [ ] **Step 2: Update `UnityPerfettoPackage/Samples~/Example/README.md`**

State: for regular APK tracing prefer the runtime `PerfettoBootstrap` (no code). Keep the existing cross-boundary UaaL section/receiver instructions and cookie format notes.

- [ ] **Step 3: Update `UnityPerfettoPackage/CHANGELOG.md`**

Add an `Unreleased`/next entry noting: added `PerfettoBootstrap` runtime component and `PerfettoTrace.StopSessionAndSave` helper; expanded adoption quickstart/recipes.

- [ ] **Step 4: Run package tests**

Run:
- `/home/plcbo/Unity/Hub/Editor/6000.4.11f1/Editor/Unity -batchmode -nographics -projectPath UnityPerfettoMono -runTests -testPlatform EditMode -testResults /tmp/opencode/unityperfetto-editmode.xml -logFile /tmp/opencode/unityperfetto-editmode.log`
- `/home/plcbo/Unity/Hub/Editor/6000.4.11f1/Editor/Unity -batchmode -nographics -projectPath UnityPerfettoMono -runTests -testPlatform PlayMode -testResults /tmp/opencode/unityperfetto-playmode.xml -logFile /tmp/opencode/unityperfetto-playmode.log`

Expected: PASS. (If PlayMode is unsupported in this environment, record the actual blocker in the final report; do not claim it passed.)

- [ ] **Step 5: Manual smoke recipe (documented, device-dependent)**

Document/run as available:
- Fresh Unity project references package (`Packages/manifest.json` local path or git URL), add `PerfettoBootstrap` to scene, build Android APK, tap Stop & Save, pull trace:
  - `adb shell run-as <app-id> ls files`
  - `adb exec-out run-as <app-id> cat files/<trace>.pftrace > /tmp/<trace>.pftrace`
- UaaL: follow README recipe against existing `UnityPerfettoAndroid` host + `UnityPerfettoMono` export flow.

- [ ] **Step 6: Commit**

```bash
git add UnityPerfettoPackage/README.md UnityPerfettoPackage/Samples~/Example/README.md UnityPerfettoPackage/CHANGELOG.md
git commit -m "docs(unity): add package quickstart and adoption recipes"
```

## Self-Review

- Spec coverage: install options/quickstart/adb pull/gotchas = Task 3 README. Runtime bootstrap = Task 2. Convenience helper = Task 1. APK/UaaL/both recipes = Task 3. Back-compat/no defines = all tasks + constraints. Verification = Task 1/2/3.
- Step scan: each step has a concrete action/command or named code surface; no TBDs. Code bodies given only where signature+tests leave behavior ambiguous (save fallback/ownership).
- Type consistency: `PerfettoTrace.StopSessionAndSave(out string savedPath, out string error, string directory = null, string filePrefix = "unityperfetto")` used consistently; bootstrap fields/methods named once.
- Review focus: fallback bytes-save covered by implementation rule + manual smoke; invalid inputs/error surfacing covered by test 3; session-not-started covered by bootstrap rule; IMGUI disableable by serialized default/field; UaaL ownership/cookie/name in README recipe.
- Proportion: small, 3 tasks.
