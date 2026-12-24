---
title: UaaL Unity Gradle instrumentation tests for Perfetto bindings
reporter: Ruben Hamers
priority: medium
---

## Behaviour
- Add instrumentation tests that exercise Perfetto bindings inside a Unity-as-a-Library exported Gradle project context.
- Cover JNI/Kotlin binding behavior when running from a UaaL-generated app/module (not just `:perfetto-bindings` library tests).
- Document/setup the exported Unity Gradle libs/dependencies needed to run these tests.
- Keep tests runnable/compile-checkable in CI where possible; document any device/emulator requirements.

## Open Questions
- Confirm the minimal UaaL export shape to vendor/fixture for CI (full export vs trimmed template).
- Decide whether to assert trace content via string contains or protobuf parsing in this context.
