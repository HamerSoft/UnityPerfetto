---
title: Android instrumentation tests for perfetto bindings
reporter: Ruben Hamers
priority: medium
---

## Behaviour
- Add instrumentation tests for in-process default session: emits slice/instant/counter, stop returns non-empty trace containing expected names.
- Add async begin/end by numeric id test (same-process) and no-session stop safety test.
- Verify system-mode readback returns clear error/not-supported (no crash).
- Make tests runnable via `:perfetto-bindings:connectedAndroidTest` (or compile-check when no device).

## Open Questions
- Confirm trace-content assertion strategy (string contains event names vs protobuf parse).
