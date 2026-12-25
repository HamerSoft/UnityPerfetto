---
title: TraceConfig helper loaders (disk, web URI, Resources)
description: We can also replicate the Unity3D ProfilerMarker with a using scope where we track the start and stop of a trace.
reporter: Ruben Hamers
priority: medium
---

## Behaviour
- Add helper APIs to load a Perfetto `TraceConfig` for `StartSession(byte[])` from common Unity sources:
  - Disk/file path (e.g. `Application.persistentDataPath` / arbitrary path) returning bytes / a ready-to-use config.
  - Web URI (http/https, e.g. remote config) with async download and clear error handling.
  - Unity `Resources` (TextAsset/bytes asset) for bundled configs.
- Keep runtime-safe (no-throw), validate null/empty/invalid input, and document expected format (binary serialized `TraceConfig` `.binpb`/`.pb`, not textproto).
- Provide small usage examples in README and a basic EditMode test for the pure parsing/validation helpers.

## Open Questions
- API shape: `PerfettoTraceConfig.LoadFromFile/LoadFromResources` returning `byte[]` vs a `TryLoad...` pattern with `PerfettoStatus`.
- Web loading: coroutine/IEnumerator vs `async Task`/`UnityWebRequest` wrapper, and whether to include a `StartSessionFromUri` convenience.
