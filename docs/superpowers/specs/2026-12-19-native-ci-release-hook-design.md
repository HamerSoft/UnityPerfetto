# Native CI and release hook design

## Intent

Native changes must be compiled and validated before they merge, and the rebuilt `libunityperfetto.so` binaries must be included in the GitHub release. Unrelated package/UI changes should not pay the native build cost.

## Goals

- Run an Android native build on PRs and pushes that touch `native/**`.
- Verify that all three ABIs export the expected `up_*` C API symbols.
- On `main`, rebuild native libs only when `native/**` changed since the previous commit.
- Include rebuilt libs in the UPM package zip and attach a `native-libs-vX.zip` release asset.
- Leave Unity edit/play tests and the existing `native/build_android.sh` behavior unchanged.

## Non-goals

- No AAR module or Maven publishing yet; that remains Task 6.
- No package version bump or tag creation logic changes.
- No auto-tracing or native API behavior changes.

## Constraints

- GitHub-hosted `ubuntu-latest`; Android SDK installed with `android-actions/setup-android@v3`.
- NDK pinned to `26.1.10909125`, matching local builds.
- Release workflow uses `github.event.before`, so checkout needs `fetch-depth: 0`.
- `native/build_android.sh` already strips and copies outputs into both:
  - `UnityPerfettoPackage/Plugins/Android/libs/<abi>/`
  - `UnityPerfettoAndroid/perfetto-bindings/src/main/jniLibs/<abi>/`

## Approaches

1. **Release-only hook** — detect native changes in `package-release.yml` and rebuild there. Smallest change, but no pre-merge validation.
2. **Native CI workflow + release hook** — add a path-filtered native build workflow, plus conditional rebuild in the release workflow. Catches breakage before merge; costs one extra workflow and duplicated setup steps.
3. **Always rebuild on release** — simplest logic, but several extra minutes on every `main` push.

Chosen: **option 2**. The duplicated setup is deliberate: the release rebuild is self-contained and does not depend on cross-workflow artifact plumbing.

## Design

### 1. New workflow: `.github/workflows/native-build.yml`

Triggers:

- `push` to `main` with paths: `native/**`, `.github/workflows/native-build.yml`
- `pull_request` with the same paths
- `workflow_dispatch` for manual runs

Job `build-native` on `ubuntu-latest`:

1. `actions/checkout@v4`
2. `android-actions/setup-android@v3`
3. `sdkmanager "platforms;android-24" "ndk;26.1.10909125"`
4. Export `ANDROID_NDK_HOME` from `$ANDROID_SDK_ROOT/ndk/26.1.10909125`
5. Run `native/build_android.sh`
6. Run `native/verify.sh`
7. `actions/upload-artifact@v4` named `native-libs`, containing both plugin and jniLibs directories

### 2. Committed verification script and smoke test

Add `native/tests/smoke.c` and `native/verify.sh`.

`verify.sh`:

- Configures and builds a host `libunityperfetto.so` into `native/build/host`.
- Compiles and runs `native/tests/smoke.c` against it.
- Checks that each existing Android `.so` exports exactly 17 `up_*` symbols.
- Skips the Android symbol check when the `.so` files are absent, so it is safe locally.

The smoke test asserts only stable API behavior: init idempotency, invalid-backend rejection, initialized state, monotonic flow IDs, non-null error string, event calls after init, and `UP_ERR_NOT_INITIALIZED` after shutdown. It deliberately does not assert session-start/stop behavior, which will change in Task 2.

### 3. Modify `.github/workflows/package-release.yml`

- Checkout with `fetch-depth: 0`.
- Add step `Detect native changes`:
  - Use `github.event.before`; fall back to the root commit when it is all zeroes.
  - Set `changed=true` if `git diff --name-only "$BEFORE" "$GITHUB_SHA" -- native/` is non-empty.
- Guard NDK setup and `native/build_android.sh` + `native/verify.sh` behind `changed == 'true'`.
- Always zip `UnityPerfettoPackage` (now containing rebuilt libs when applicable).
- Always create `dist/native-libs-v<version>.zip` from the three `jniLibs/<abi>/libunityperfetto.so` files.
- Upload both the UPM zip and native-libs zip to the existing release with `--clobber`.

## Verification

- `bash -n` on all changed shell scripts and YAML syntax validation for both workflows.
- Run `native/verify.sh` locally after a native build.
- Confirm the release workflow uploads two assets on a tagged `main` push.
- Confirm a PR touching only docs does not trigger the native workflow.
