# UnityPerfetto

Generated repository for developing the UPM package `com.hamersoft.unityperfetto` against two
Unity editor generations.

## Structure

| Path | Purpose |
| --- | --- |
| `README.md` | Repository overview |
| `LICENSE.md` | Copy of the package license |
| `UnityPerfettoCoreCLR/` | Unity 7+ project (editor `7000.0.0a12`), product name `UnityPerfettoCoreCLR` |
| `UnityPerfettoMono/` | pre-6.7 Mono project (editor `6000.4.11f1`), product name `UnityPerfettoMono` |
| `UnityPerfettoPackage/` | The UPM package, display name `UnityPerfettoPackage` |
| `Docs/` | Additional documentation |
| `.github/workflows/` | GameCI package test and release workflows |

## Package binding

Both projects declare the package in `Packages/manifest.json` as:

```json
"com.hamersoft.unityperfetto": "file:../../UnityPerfettoPackage"
```

The path is relative to each project directory, so the repository can be moved
or cloned anywhere without editing the manifests.

## Working on the package

1. Open `UnityPerfettoCoreCLR/` with Unity `7000.0.0a12`.
2. Open `UnityPerfettoMono/` with Unity `6000.4.11f1`.
3. Edit files under `UnityPerfettoPackage/`; both projects resolve them directly from disk.
4. Run the EditMode and PlayMode tests in either project with the Unity Test Runner.

Use `unity open <project-path>` from the new Unity CLI to open a project with
its pinned editor version.

## CI

GameCI package tests run on Unity 6000.4.11f1 only (Unity 7 is excluded until GameCI supports it).

`package-tests.yml` uses [GameCI](https://game.ci/) `unity-test-runner` in package mode and runs against the package (`UnityPerfettoPackage`) only, not the Unity projects. It runs EditMode and PlayMode tests on Unity 6000.4.11f1.

`package-release.yml` runs on pushes to `main` and creates/updates a GitHub release tagged from `UnityPerfettoPackage/package.json` version. The release archive contains only the `UnityPerfettoPackage/` folder (the Unity projects are not included).

Configure these repository secrets before running the test workflow:

- `UNITY_LICENSE`
- `UNITY_EMAIL`
- `UNITY_PASSWORD`
