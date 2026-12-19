---
title: Cross-boundary smoke UaaL docs and AAR release wiring
reporter: Ruben Hamers
priority: medium
---

## Behaviour
- Add same-process cross-binding smoke (Java/Kotlin begin async, C#/native end by same id) as CI-friendly UaaL proxy; document real UaaL host→Unity SendMessage flow.
- Update `UnityPerfettoPackage/README.md` and root `README.md` with C#/Kotlin usage, backend/session semantics, and AAR consumption (`implementation(files("perfetto-bindings.aar"))`).
- Extend `.github/workflows/package-release.yml` to build and attach `PerfettoBindings-<version>.aar` alongside UPM package zip.
- Verify 3-ABI libs packaged and AAR builds.

## Open Questions
- Manual UaaL Unity-export end-to-end test remains documented (not fully automated in CI).
