---
title: Setup Project
subtitle: We need to scope the project and setup the targets.
description: 'UnityPerfetto a project that provides out of the box bindings for perfetto in Unity3D. We will only support android. We will support regular Unity Android project builds and Unity as a Library builds. The Perfetto bindings should also be available from an Android host if we build our project as UaaL. For example: when I do a call in Android I want to start a perfetto trace, then I want to end that trace in Unity. Traces support ''cookies'' for identification and thus we should be able to do that. We can include perfetto native libraries in our project and write some bindings on top of that. Android bindings will use JNI. We will also add an Android test project where we can test the Unity as a library bindings and tracing options.'
---

## Behaviour
- Scope confirmed: Android-only Perfetto bindings for Unity (standalone APK + UaaL), one native core with C# P/Invoke and Android JNI/Kotlin wrappers; no auto-tracing.
- Approved design/plan recorded in `docs/superpowers/specs/2026-12-19-perfetto-bindings-design.md` and `docs/superpowers/plans/2026-12-19-perfetto-bindings-plan.md`.

## Progress
- Native scaffold completed (card done): vendored Perfetto C SDK v60.0 amalgamation, public `up_*` C API + stub, CMake/NDK build script, 3-ABI `libunityperfetto.so` outputs copied to Unity/Android plugin locations, symbol smoke verification.
- Added `native/verify.sh` + `native/tests/smoke.c`; added native CI workflow and release hook to rebuild/attach native libs on native changes.
- Added `THIRDPARTY.md` for vendored Perfetto.
- PR opened: https://github.com/HamerSoft/UnityPerfetto/pull/1.

## Open Questions
- Complete remaining cards: native core implementation, C# bindings/no-ops, JNI/Kotlin AAR module, instrumentation tests, UaaL smoke/docs/AAR release wiring.
