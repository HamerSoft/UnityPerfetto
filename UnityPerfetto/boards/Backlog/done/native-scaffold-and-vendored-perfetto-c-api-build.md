---
title: Native scaffold and vendored Perfetto C API build
reporter: Ruben Hamers
priority: high
---

## Behaviour
- Vendored Perfetto C SDK amalgamation (v60.0) from the official release asset `perfetto-c-sdk-src.zip`; pinned in `native/perfetto/VERSION.txt` (version/source/files/fetch date) with upstream Apache-2.0 `native/perfetto/LICENSE`.
- Added public `extern "C"` header `native/include/unityperfetto.h` defining the `up_*` API (init/shutdown/session/slice/instant/counter/async/flow/thread/error).
- Added stub `native/src/unityperfetto.cpp` with safe status behavior (idempotent init, backend validation, monotonic `up_next_flow_id`, thread-local `up_last_error`, no-op/NOT_INITIALIZED/NOT_SUPPORTED stubs for session/event calls).
- Added `native/CMakeLists.txt` + `native/build_android.sh` to build `libunityperfetto.so` for `arm64-v8a`, `armeabi-v7a`, `x86_64` (NDK default `/usr/lib/android-sdk/ndk/26.1.10909125`, API 24, Release). Script strips debug info via NDK `llvm-strip --strip-debug` and copies outputs into `UnityPerfettoPackage/Plugins/Android/libs/<abi>/` and `UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/<abi>/`.
- Added Unity plugin `.meta` files for the Android libs folders/files.

## Verification / CI
- Host CMake build + C smoke test passed (`SMOKE_OK`).
- `bash -n native/build_android.sh` passed.
- All 3 Android ABIs built and export 17 `up_*` symbols (`nm -D ... | grep " T up_"`).
- Added `native/tests/smoke.c` and `native/verify.sh` (host build+smoke + exported-symbol check).
- Added `.github/workflows/native-build.yml` (path-filtered PR/push/manual native build + verify + artifact upload).
- Updated `.github/workflows/package-release.yml` to detect native changes on `main`, rebuild/verify native libs when changed, and attach `UnityPerfettoPackage-<version>.zip` plus `native-libs-v<version>.zip` to the GitHub release.
- Added `THIRDPARTY.md` documenting the vendored Perfetto SDK.

## Notes / Decisions
- Ruling: used the official Perfetto **C SDK** amalgamation (`perfetto_c.cc/h`) instead of the plan's literal C++ `perfetto.cc/h` because the v60 release publishes the C SDK artifact; Task 2 will implement against `Perfetto*` C SDK APIs (not C++ `TRACE_EVENT_*` macros).
- Prebuilt `.so` files are stripped of debug info to keep artifacts small; exported dynamic symbols remain intact.
