# Native CI and Release Hook Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build and verify native `libunityperfetto.so` changes in CI, and attach rebuilt native libs to releases when native code changes.

**Architecture:** Add a small committed verification entrypoint (`native/verify.sh` + `native/tests/smoke.c`) that builds a host smoke test and validates exported `up_*` symbols. A new path-filtered workflow runs those checks on native PRs/pushes. The release workflow reuses the same scripts conditionally on `main` and uploads a native-libs asset alongside the UPM zip.

**Tech Stack:** GitHub Actions, Bash, CMake/NDK (r26.1.10909125), GCC host compile, `android-actions/setup-android@v3`, `nm`.

---

### Task 1: Add native verification script and smoke test

**Files:**
- Create: `native/tests/smoke.c`
- Create: `native/verify.sh`
- Modify: `.gitignore` (if needed; only if verification creates tracked artifacts)

- [ ] **Step 1: Write the failing check (script missing)**

Run: `test -x native/verify.sh && echo EXISTS || echo MISSING`
Expected: `MISSING`

- [ ] **Step 2: Add the smoke test**

Create `native/tests/smoke.c` that asserts stable API behavior only:

```c
#include "unityperfetto.h"
#include <assert.h>
#include <stdio.h>

int main(void) {
  assert(up_is_initialized() == 0);
  assert(up_init(-1) == UP_ERR_INVALID_ARGUMENT);
  assert(up_init(UP_BACKEND_IN_PROCESS) == UP_OK);
  assert(up_is_initialized() == 1);
  assert(up_init(UP_BACKEND_IN_PROCESS) == UP_OK);
  assert(up_init(UP_BACKEND_SYSTEM) == UP_ERR_ALREADY_INITIALIZED);
  uint64_t a = up_next_flow_id();
  uint64_t b = up_next_flow_id();
  assert(a > 0 && b == a + 1);
  assert(up_last_error() != NULL);
  assert(up_slice_begin("unity", "smoke") == UP_OK);
  assert(up_slice_end("unity") == UP_OK);
  assert(up_instant("unity", "smoke.instant") == UP_OK);
  assert(up_counter_int64("unity", "smoke.counter", 1) == UP_OK);
  assert(up_counter_double("unity", "smoke.counterd", 1.0) == UP_OK);
  assert(up_async_begin("unity", "smoke.async", 42) == UP_OK);
  assert(up_async_end("unity", "smoke.async", 42) == UP_OK);
  assert(up_shutdown() == UP_OK);
  assert(up_is_initialized() == 0);
  assert(up_slice_begin("unity", "smoke") == UP_ERR_NOT_INITIALIZED);
  printf("SMOKE_OK\n");
  return 0;
}
```

- [ ] **Step 3: Add `native/verify.sh`**

Create an executable script that:

- resolves repo root
- configures/builds host lib: `cmake -S native -B native/build/host -DCMAKE_BUILD_TYPE=Release && cmake --build native/build/host -j`
- compiles/runs smoke: `gcc -I native/include native/tests/smoke.c native/build/host/libunityperfetto.so -o native/build/host/up_smoke && LD_LIBRARY_PATH=native/build/host native/build/host/up_smoke`
- for each ABI in `arm64-v8a armeabi-v7a x86_64`, if `UnityPerfettoPackage/Plugins/Android/libs/$abi/libunityperfetto.so` exists, assert `nm -D` finds exactly 17 ` T up_` symbols; if missing, print a skip message

- [ ] **Step 4: Run verification**

Run: `bash native/verify.sh`
Expected: ends with `SMOKE_OK` and three `... 17 up_* symbols` lines (or explicit skips if Android libs are missing).

- [ ] **Step 5: Commit**

```bash
git add native/tests/smoke.c native/verify.sh .gitignore
git commit -m "test(native): add host smoke and symbol verification"
```

### Task 2: Add native CI workflow

**Files:**
- Create: `.github/workflows/native-build.yml`

- [ ] **Step 1: Write the workflow**

Create `.github/workflows/native-build.yml`:

```yaml
name: Native Build

on:
  push:
    branches: [main]
    paths:
      - 'native/**'
      - '.github/workflows/native-build.yml'
  pull_request:
    paths:
      - 'native/**'
      - '.github/workflows/native-build.yml'
  workflow_dispatch:

jobs:
  build-native:
    name: Build and verify native libs
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - name: Setup Android SDK
        uses: android-actions/setup-android@v3

      - name: Install Android NDK
        run: |
          sdkmanager --install "platforms;android-24" "ndk;26.1.10909125"
          echo "ANDROID_NDK_HOME=$ANDROID_SDK_ROOT/ndk/26.1.10909125" >> "$GITHUB_ENV"

      - name: Build Android native libs
        run: ./native/build_android.sh

      - name: Verify native libs
        run: ./native/verify.sh

      - name: Upload native libs
        uses: actions/upload-artifact@v4
        with:
          name: native-libs
          path: |
            UnityPerfettoPackage/Plugins/Android/libs
            UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs
          retention-days: 14
```

- [ ] **Step 2: Validate syntax**

Run: `python3 -c "import yaml, pathlib; yaml.safe_load(pathlib.Path('.github/workflows/native-build.yml').read_text()); print('ok')"`
Expected: `ok`

- [ ] **Step 3: Commit**

```bash
git add .github/workflows/native-build.yml
git commit -m "ci(native): build and verify native libs on native changes"
```

### Task 3: Hook native rebuild into release workflow

**Files:**
- Modify: `.github/workflows/package-release.yml`

- [ ] **Step 1: Add native-change detection and conditional build**

Update `package-release.yml` to:

- set `actions/checkout@v4` with `fetch-depth: 0`
- add a `Detect native changes` step that sets output `changed=true|false` using `git diff --name-only "$BEFORE" "$GITHUB_SHA" -- native/` (fallback to root commit when `BEFORE` is all zeroes)
- conditionally run Android SDK setup, NDK install, `./native/build_android.sh`, and `./native/verify.sh` when `changed == 'true'`
- always create `dist/native-libs-v<version>.zip` containing the three ABI `.so` files from `UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs`
- upload both `dist/UnityPerfettoPackage-<version>.zip` and `dist/native-libs-v<version>.zip` to the release

Use this shell shape for detection:

```bash
BEFORE="${{ github.event.before }}"
if [ -z "$BEFORE" ] || [ "$BEFORE" = "0000000000000000000000000000000000000000" ]; then
  BEFORE=$(git rev-list --max-parents=0 HEAD | tail -n1)
fi
if git diff --name-only "$BEFORE" "$GITHUB_SHA" -- native/ | grep -q .; then
  echo "changed=true" >> "$GITHUB_OUTPUT"
else
  echo "changed=false" >> "$GITHUB_OUTPUT"
fi
```

- [ ] **Step 2: Validate syntax**

Run: `python3 -c "import yaml, pathlib; yaml.safe_load(pathlib.Path('.github/workflows/package-release.yml').read_text()); print('ok')"`
Expected: `ok`

- [ ] **Step 3: Run local verification**

Run: `bash -n native/build_android.sh native/verify.sh && bash native/verify.sh`
Expected: passes, prints `SMOKE_OK` and symbol counts.

- [ ] **Step 4: Commit**

```bash
git add .github/workflows/package-release.yml
git commit -m "ci(release): rebuild and publish native libs on native changes"
```

### Task 4: Final verification

**Files:**
- Verify only

- [ ] **Step 1: Confirm workflows/scripts are clean**

Run:

```bash
bash -n native/build_android.sh native/verify.sh
python3 -c "import yaml, pathlib; [yaml.safe_load(pathlib.Path(p).read_text()) for p in ['.github/workflows/native-build.yml','.github/workflows/package-release.yml']]; print('ok')"
git status --short
```

Expected: YAML parse prints `ok`; `git status` shows only intended changes before final commit, or clean after commit.

- [ ] **Step 2: Confirm diff scope**

Run: `git diff --name-only main...HEAD`
Expected: only the design/plan (if committed), `native/tests/smoke.c`, `native/verify.sh`, `.github/workflows/native-build.yml`, `.github/workflows/package-release.yml` (and no unrelated files).

- [ ] **Step 3: Report**

Summarize what runs on PR/native push vs release, and note that AAR upload is deferred until the `:perfetto-bindings` module exists (Task 6).
