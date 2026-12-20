#include "unityperfetto.h"

#include <assert.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>

// TraceConfig with one 32 KiB buffer, the track_event source and all five
// UnityPerfetto categories explicitly enabled.
static const uint8_t kRawConfig[] = {
    0x0a, 0x02, 0x08, 0x20,
    0x12, 0x37, 0x0a, 0x35, 0x0a, 0x0b, 't', 'r', 'a', 'c', 'k', '_', 'e', 'v', 'e', 'n', 't',
    0x8a, 0x07, 0x25,
    0x12, 0x07, 'd', 'e', 'f', 'a', 'u', 'l', 't',
    0x12, 0x05, 'u', 'n', 'i', 't', 'y',
    0x12, 0x07, 'a', 'n', 'd', 'r', 'o', 'i', 'd',
    0x12, 0x03, 'c', 'p', 'u',
    0x12, 0x05, 'f', 'r', 'a', 'm', 'e'};

static int contains_bytes(const uint8_t* haystack, size_t len, const char* needle) {
  size_t needle_len = strlen(needle);
  if (needle_len == 0 || needle_len > len) return 0;
  for (size_t i = 0; i + needle_len <= len; ++i) {
    if (memcmp(haystack + i, needle, needle_len) == 0) return 1;
  }
  return 0;
}

static uint8_t* read_file(const char* path, size_t* out_len) {
  FILE* f = fopen(path, "rb");
  if (!f) return NULL;
  if (fseek(f, 0, SEEK_END) != 0) {
    fclose(f);
    return NULL;
  }
  long size = ftell(f);
  if (size < 0 || fseek(f, 0, SEEK_SET) != 0) {
    fclose(f);
    return NULL;
  }
  uint8_t* data = (uint8_t*)malloc((size_t)size);
  if (!data) {
    fclose(f);
    return NULL;
  }
  size_t read = fread(data, 1, (size_t)size, f);
  fclose(f);
  if (read != (size_t)size) {
    free(data);
    return NULL;
  }
  *out_len = read;
  return data;
}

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

  assert(up_slice_begin("unity", NULL) == UP_ERR_INVALID_ARGUMENT);
  assert(up_slice_begin("bogus", "smoke") == UP_ERR_INVALID_ARGUMENT);
  assert(up_instant("unity", NULL) == UP_ERR_INVALID_ARGUMENT);
  assert(up_async_begin("unity", "smoke.async", 0) == UP_ERR_INVALID_ARGUMENT);
  assert(up_set_thread_name(NULL) == UP_ERR_INVALID_ARGUMENT);

  assert(up_session_start(NULL, 0) == UP_OK);
  assert(up_session_start(NULL, 0) == UP_ERR_INVALID_ARGUMENT);

  assert(up_slice_begin("unity", "smoke.slice") == UP_OK);
  assert(up_slice_end("unity") == UP_OK);
  assert(up_instant("frame", "smoke.instant") == UP_OK);
  assert(up_counter_int64("cpu", "smoke.counter.i64", 1) == UP_OK);
  assert(up_counter_double("default", "smoke.counter.double", 1.0) == UP_OK);
  assert(up_async_begin("android", "smoke.async", 42) == UP_OK);
  assert(up_async_end("android", 42) == UP_OK);
  assert(up_set_thread_name("smoke.thread") == UP_OK);

  uint8_t* trace = NULL;
  size_t trace_len = 0;
  assert(up_session_stop(&trace, &trace_len) == UP_OK);
  assert(trace_len > 0);
  assert(contains_bytes(trace, trace_len, "smoke.slice"));
  assert(contains_bytes(trace, trace_len, "smoke.instant"));
  assert(contains_bytes(trace, trace_len, "smoke.counter.i64"));
  assert(contains_bytes(trace, trace_len, "smoke.async"));
  assert(contains_bytes(trace, trace_len, "smoke.thread"));
  up_buffer_free(trace);
  assert(up_session_stop(&trace, &trace_len) == UP_ERR_NO_SESSION);
  assert(trace == NULL && trace_len == 0);

  assert(up_session_start(kRawConfig, sizeof(kRawConfig)) == UP_OK);
  assert(up_instant("unity", "smoke.raw.instant") == UP_OK);
  const char* path = "/tmp/unityperfetto_smoke.pftrace";
  assert(up_session_stop_to_file(path) == UP_OK);
  struct stat st;
  assert(stat(path, &st) == 0 && st.st_size > 0);
  size_t file_len = 0;
  uint8_t* file_data = read_file(path, &file_len);
  assert(file_data != NULL && file_len > 0);
  assert(contains_bytes(file_data, file_len, "smoke.raw.instant"));
  free(file_data);

  assert(up_shutdown() == UP_OK);
  assert(up_is_initialized() == 0);
  assert(up_slice_begin("unity", "smoke") == UP_ERR_NOT_INITIALIZED);
  assert(up_shutdown() == UP_OK);

  assert(up_init(UP_BACKEND_SYSTEM) == UP_OK);
  assert(up_is_initialized() == 1);
  uint8_t* stale = (uint8_t*)0x1;
  size_t stale_len = 123;
  assert(up_session_start(NULL, 0) == UP_ERR_NOT_SUPPORTED);
  assert(up_session_stop(&stale, &stale_len) == UP_ERR_NOT_SUPPORTED);
  assert(stale == NULL && stale_len == 0);
  assert(up_session_stop_to_file(path) == UP_ERR_NOT_SUPPORTED);
  assert(up_shutdown() == UP_OK);
  assert(up_is_initialized() == 0);

  printf("SMOKE_OK\n");
  return 0;
}
