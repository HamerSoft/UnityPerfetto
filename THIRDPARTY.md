# Third-Party Notices

This project vendors third-party software.

## Perfetto

- **Project:** Perfetto
- **Component:** Perfetto C SDK amalgamation (`perfetto_c.h`, `perfetto_c.cc`)
- **Version:** v60.0
- **Source:** https://github.com/google/perfetto/releases/download/v60.0/perfetto-c-sdk-src.zip
- **Upstream:** https://perfetto.dev/ (https://github.com/google/perfetto)
- **Vendored location:** `native/perfetto/`
- **Usage:** Compiled into the native `libunityperfetto.so` binding used by the Unity/Android Perfetto bindings.
- **License:** Apache License 2.0 (see `native/perfetto/LICENSE`)

The vendored Perfetto source files retain their original copyright and license notices.
