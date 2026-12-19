---
title: Native scaffold and vendored Perfetto C API build
reporter: Ruben Hamers
priority: high
---

## Behaviour
- Vendor Perfetto SDK amalgamation (`perfetto.cc/h`) pinned in `native/perfetto/VERSION.txt`.
- Add public `extern "C"` header `native/include/unityperfetto.h` (init/shutdown/session/slice/instant/counter/async/flow/thread/error API).
- Add stub `native/src/unityperfetto.cpp` implementing safe status/no-op behavior and ABI shape.
- Add `native/CMakeLists.txt` + `native/build_android.sh` to build `libunityperfetto.so` for `arm64-v8a`, `armeabi-v7a`, `x86_64` and copy into Unity/Android plugin locations.
- Verify exported `up_*` symbols.

## Open Questions
- Confirm pinned Perfetto SDK version/tag to vendor.
