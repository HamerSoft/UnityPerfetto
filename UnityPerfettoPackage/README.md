# UnityPerfettoPackage

Perfetto bindings for Unity3D

UPM package id: `com.hamersoft.unityperfetto`

This package is bound into both Unity projects in this repository through a
relative local file reference (`file:../../UnityPerfettoPackage`), so edits here are picked
up by both the CoreCLR and Mono projects.

## Layout

- `Runtime/` - runtime assembly (`UnityPerfetto`)
- `Editor/` - editor-only assembly (`UnityPerfetto.Editor`)
- `Tests/EditMode/` - EditMode tests
- `Tests/PlayMode/` - PlayMode tests
- `Samples~/` - optional samples (the trailing `~` hides them from Unity's asset database)
