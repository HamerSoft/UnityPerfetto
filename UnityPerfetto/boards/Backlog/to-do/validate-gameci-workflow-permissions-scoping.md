---
title: Validate GameCI workflow permissions scoping (PR #10)
reporter: Ruben Hamers
priority: high
---

## Behaviour
- PR #10 (`chore/public-release-prep`) pins `GITHUB_TOKEN` permissions on `native-build.yml` (`contents: read`) and `package-tests.yml` (`contents: read`, `checks: write`) ahead of making the repo public, since both trigger on `pull_request` and would otherwise fall back to the repo's default (often read/write) token scope for fork PRs.
- Confirm on a real CI run (the PR itself, or a follow-up push) that:
  - `native-build.yml` still succeeds end-to-end with `contents: read` only (checkout, NDK install/build, `:perfetto-bindings:assembleRelease`, artifact upload).
  - `package-tests.yml`'s `checks: write` scope is actually sufficient for `game-ci/unity-test-runner`'s `githubToken`/`checkName` check-run reporting, for both the `editmode` and `playmode` matrix legs.
  - If GameCI needs a broader scope than `checks: write` (e.g. `pull-requests: write` for PR annotations), add exactly that and nothing more.
- Once confirmed, sanity-check `package-release.yml`'s existing `permissions: contents: write` is still correct/minimal for its release-creation step (it was not changed in PR #10).

## Open Questions
- Does `game-ci/unity-test-runner`'s check-run/annotation reporting require any permission beyond `checks: write` that isn't covered yet?
- Should the repo-level default "Workflow permissions" setting (Settings -> Actions -> General) also be switched to read-only as defense in depth, on top of the per-workflow `permissions:` blocks?
