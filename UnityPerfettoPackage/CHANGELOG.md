# Changelog

All notable changes to UnityPerfettoPackage are documented here.

## [Unreleased]

- Added `PerfettoBootstrap` runtime MonoBehaviour (`Perfetto/Perfetto Bootstrap`) for no-code
  Android APK tracing with configurable session lifecycle, optional IMGUI controls, and trace save.
- Added `PerfettoTrace` static helper (`GetDefaultTraceDirectory`, `MakeTracePath`,
  `StopSessionAndSave`) with default path/prefix and `StopSessionToFile` -> `StopSession(out byte[])`
  save fallback.
- Expanded README and sample docs with a 5-minute quickstart, install options (UPM git URL, local
  path/`Packages/` copy), trace pull instructions, rules/gotchas, and APK / UaaL / combined recipes.

## [0.0.1]

- Initial package scaffold generated for UnityPerfetto.
