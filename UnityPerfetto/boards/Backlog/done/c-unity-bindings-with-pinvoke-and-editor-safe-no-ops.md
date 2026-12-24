---
title: C# Unity bindings with PInvoke and editor-safe no-ops
reporter: Ruben Hamers
priority: high
---

## Behaviour
- Add `PerfettoTypes.cs` (`PerfettoBackend`, `PerfettoStatus`) and `Perfetto.cs` static API in `Hamersoft.UnityPerfetto`.
- P/Invoke to `unityperfetto` on Android runtime; safe no-op / NotSupported behavior on non-Android/editor (including NextFlowId monotonic fallback).
- Expose: Init/Shutdown/IsInitialized, StartSession(default + raw config bytes), StopSession(bytes)/StopSessionToFile, Begin/End/ScopedSlice, Instant, SetCounter int64/double, BeginAsync/EndAsync, NextFlowId, LastError.
- Replace placeholder EditMode/PlayMode tests with API/no-throw/no-op coverage.

## Open Questions
- None (confirm naming matches C API during implementation).
