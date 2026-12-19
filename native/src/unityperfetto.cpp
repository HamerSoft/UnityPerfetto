#include "unityperfetto.h"

#include <atomic>
#include <cstdlib>
#include <mutex>
#include <string>

namespace {
std::mutex g_mutex;
std::atomic<bool> g_initialized{false};
std::atomic<int32_t> g_backend{UP_BACKEND_IN_PROCESS};
std::atomic<uint64_t> g_next_flow{1};
thread_local std::string g_last_error = "ok";

void set_error(const char* msg) {
  g_last_error = msg ? msg : "unknown error";
}

up_status fail(up_status status, const char* msg) {
  set_error(msg);
  return status;
}
}  // namespace

extern "C" {

UP_API up_status up_init(int32_t backend) {
  if (backend != UP_BACKEND_IN_PROCESS && backend != UP_BACKEND_SYSTEM) {
    return fail(UP_ERR_INVALID_ARGUMENT, "invalid backend");
  }
  std::lock_guard<std::mutex> lock(g_mutex);
  if (g_initialized.load()) {
    if (g_backend.load() == backend) {
      set_error("ok");
      return UP_OK;
    }
    return fail(UP_ERR_ALREADY_INITIALIZED, "already initialized with different backend");
  }
  g_backend.store(backend);
  g_initialized.store(true);
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_shutdown(void) {
  std::lock_guard<std::mutex> lock(g_mutex);
  g_initialized.store(false);
  set_error("ok");
  return UP_OK;
}

UP_API int32_t up_is_initialized(void) {
  return g_initialized.load() ? 1 : 0;
}

UP_API up_status up_session_start(const uint8_t* /*config*/, size_t /*len*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return fail(UP_ERR_NOT_SUPPORTED, "native core not implemented yet");
}

UP_API up_status up_session_stop(uint8_t** out_data, size_t* out_len) {
  if (out_data) *out_data = nullptr;
  if (out_len) *out_len = 0;
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return fail(UP_ERR_NO_SESSION, "no active session");
}

UP_API up_status up_session_stop_to_file(const char* /*path*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return fail(UP_ERR_NO_SESSION, "no active session");
}

UP_API void up_buffer_free(uint8_t* data) {
  free(data);
}

UP_API up_status up_slice_begin(const char* /*category*/, const char* /*name*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return UP_OK;
}

UP_API up_status up_slice_end(const char* /*category*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return UP_OK;
}

UP_API up_status up_instant(const char* /*category*/, const char* /*name*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return UP_OK;
}

UP_API up_status up_counter_int64(const char* /*category*/, const char* /*name*/, int64_t /*value*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return UP_OK;
}

UP_API up_status up_counter_double(const char* /*category*/, const char* /*name*/, double /*value*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return UP_OK;
}

UP_API up_status up_async_begin(const char* /*category*/, const char* /*name*/, uint64_t /*track_id*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return UP_OK;
}

UP_API up_status up_async_end(const char* /*category*/, uint64_t /*track_id*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return UP_OK;
}

UP_API uint64_t up_next_flow_id(void) {
  return g_next_flow.fetch_add(1, std::memory_order_relaxed);
}

UP_API up_status up_set_thread_name(const char* /*name*/) {
  if (!g_initialized.load()) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  return UP_OK;
}

UP_API const char* up_last_error(void) {
  return g_last_error.c_str();
}

}  // extern "C"
