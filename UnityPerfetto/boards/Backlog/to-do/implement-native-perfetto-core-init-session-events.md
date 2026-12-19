---
title: Implement native Perfetto core (init session events)
reporter: Ruben Hamers
priority: high
---

## Behaviour
- Define fixed track-event categories: `default`, `unity`, `android`, `cpu`, `frame`.
- Implement `up_init`/`up_shutdown` for `InProcess` and `System` backends (idempotent, guarded).
- Implement in-process session control: default config when none provided; raw `TraceConfig` proto bytes overload; stop returns trace bytes / writes `.pftrace`. System mode returns clear not-supported/no-session status for readback.
- Implement events: slice begin/end, instant, int64/double counter, async begin/end by numeric `track_id`, `up_next_flow_id`, `up_set_thread_name`, thread-local `up_last_error`.
- Unknown category / invalid args return status (no crash).

## Open Questions
- Confirm exact Perfetto macro/API names for the vendored SDK version.
