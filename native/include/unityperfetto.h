#ifndef UNITY_PERFETTO_H
#define UNITY_PERFETTO_H

#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#if defined(_WIN32)
  #if defined(UNITY_PERFETTO_EXPORTS)
    #define UP_API __declspec(dllexport)
  #else
    #define UP_API __declspec(dllimport)
  #endif
#else
  #define UP_API __attribute__((visibility("default")))
#endif

typedef enum up_status {
  UP_OK = 0,
  UP_ERR_NOT_INITIALIZED = 1,
  UP_ERR_ALREADY_INITIALIZED = 2,
  UP_ERR_INVALID_ARGUMENT = 3,
  UP_ERR_NOT_SUPPORTED = 4,
  UP_ERR_INTERNAL = 5,
  UP_ERR_NO_SESSION = 6
} up_status;

typedef enum up_backend {
  UP_BACKEND_IN_PROCESS = 0,
  UP_BACKEND_SYSTEM = 1
} up_backend;

UP_API up_status up_init(int32_t backend);
UP_API up_status up_shutdown(void);
UP_API int32_t up_is_initialized(void);

/* len==0 or config==NULL => default config (track events, reasonable buffer). */
UP_API up_status up_session_start(const uint8_t* config, size_t len);
/* In-process only. Allocates with malloc; caller frees with up_buffer_free. */
UP_API up_status up_session_stop(uint8_t** out_data, size_t* out_len);
/* In-process only. Writes trace to path. */
UP_API up_status up_session_stop_to_file(const char* path);
UP_API void up_buffer_free(uint8_t* data);

UP_API up_status up_slice_begin(const char* category, const char* name);
UP_API up_status up_slice_end(const char* category);
UP_API up_status up_instant(const char* category, const char* name);
UP_API up_status up_counter_int64(const char* category, const char* name, int64_t value);
UP_API up_status up_counter_double(const char* category, const char* name, double value);
/* Async span on a named track keyed by track_id (cross-thread/boundary safe). */
UP_API up_status up_async_begin(const char* category, const char* name, uint64_t track_id);
UP_API up_status up_async_end(const char* category, uint64_t track_id);
/* Process-unique monotonic id, never 0. */
UP_API uint64_t up_next_flow_id(void);
UP_API up_status up_set_thread_name(const char* name);

/* Thread-local error message, never NULL. */
UP_API const char* up_last_error(void);

#ifdef __cplusplus
}
#endif

#endif /* UNITY_PERFETTO_H */
