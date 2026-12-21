---
title: Android JNI Kotlin AAR bindings module
reporter: Ruben Hamers
priority: high
---

## Behaviour
- Add `:perfetto-bindings` Android library module (AAR) in `UnityPerfettoAndroid/`.
- JNI bridge (`unityperfetto_jni.cpp`) maps Kotlin external functions to `up_*` C API.
- Kotlin facade `com.hamersoft.unityperfetto.Perfetto` mirrors C# surface (init/session/slice/instant/counter/async/flow/error).
- Module CMake builds/links shared native lib for `arm64-v8a`, `armeabi-v7a`, `x86_64`.
- Wire `settings.gradle.kts` and app dependency; `:perfetto-bindings:assembleDebug` builds.

## Open Questions
- Decide whether module compiles native sources directly or consumes prebuilts (prefer single-source CMake).
