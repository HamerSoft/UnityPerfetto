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

## Progress
- Partial (native CI/release groundwork, not AAR): `package-release.yml` now detects native changes on `main`, rebuilds/verifies `libunityperfetto.so` when `native/**` changed, and attaches `native-libs-v<version>.zip` alongside the UPM package zip. Native CI workflow also added (`.github/workflows/native-build.yml`).

## Open Questions
- Manual UaaL Unity-export end-to-end test remains documented (not fully automated in CI).
- AAR build/attach remains pending until the `:perfetto-bindings` Gradle module exists (Task 4/6).
