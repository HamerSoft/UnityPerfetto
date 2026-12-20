#include "unityperfetto.h"

#include "perfetto_c.h"

#include <atomic>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <mutex>
#include <string>
#include <vector>

#if defined(_WIN32)
#include <process.h>
#define UP_GETPID() _getpid()
#else
#include <unistd.h>
#define UP_GETPID() getpid()
#endif

// The amalgamated C SDK exposes only a forward declaration for
// ThreadDescriptor. Define the fields used here so up_set_thread_name() can
// emit a real thread descriptor rather than just naming the track.
PERFETTO_PB_MSG(perfetto_protos_ThreadDescriptor);
PERFETTO_PB_FIELD(perfetto_protos_ThreadDescriptor,
                  VARINT,
                  int32_t,
                  pid,
                  1);
PERFETTO_PB_FIELD(perfetto_protos_ThreadDescriptor,
                  VARINT,
                  int64_t,
                  tid,
                  2);
PERFETTO_PB_FIELD(perfetto_protos_ThreadDescriptor,
                  STRING,
                  const char*,
                  thread_name,
                  5);

namespace {
std::mutex g_mutex;
std::atomic<bool> g_initialized{false};
std::atomic<int32_t> g_backend{UP_BACKEND_IN_PROCESS};
std::atomic<uint64_t> g_next_flow{1};
thread_local std::string g_last_error = "ok";

struct PerfettoTracingSessionImpl* g_session = nullptr;

bool g_categories_registered = false;

struct PerfettoTeCategory g_cat_default = {&perfetto_atomic_false, PERFETTO_NULL, {"default", "Default category", PERFETTO_NULL, 0}, 0};
struct PerfettoTeCategory g_cat_unity = {&perfetto_atomic_false, PERFETTO_NULL, {"unity", "Unity category", PERFETTO_NULL, 0}, 0};
struct PerfettoTeCategory g_cat_android = {&perfetto_atomic_false, PERFETTO_NULL, {"android", "Android category", PERFETTO_NULL, 0}, 0};
struct PerfettoTeCategory g_cat_cpu = {&perfetto_atomic_false, PERFETTO_NULL, {"cpu", "CPU category", PERFETTO_NULL, 0}, 0};
struct PerfettoTeCategory g_cat_frame = {&perfetto_atomic_false, PERFETTO_NULL, {"frame", "Frame category", PERFETTO_NULL, 0}, 0};

void set_error(const char* msg) {
  g_last_error = msg ? msg : "unknown error";
}

up_status fail(up_status status, const char* msg) {
  set_error(msg);
  return status;
}

PerfettoTeCategory* find_category(const char* category) {
  if (!category) return nullptr;
  if (std::strcmp(category, "default") == 0) return &g_cat_default;
  if (std::strcmp(category, "unity") == 0) return &g_cat_unity;
  if (std::strcmp(category, "android") == 0) return &g_cat_android;
  if (std::strcmp(category, "cpu") == 0) return &g_cat_cpu;
  if (std::strcmp(category, "frame") == 0) return &g_cat_frame;
  return nullptr;
}

void ensure_categories_registered_locked() {
  if (g_categories_registered) return;
  struct PerfettoTeCategory* cats[] = {&g_cat_default, &g_cat_unity, &g_cat_android, &g_cat_cpu, &g_cat_frame};
  PerfettoTeRegisterCategories(cats, 5);
  PerfettoTePublishCategories();
  g_categories_registered = true;
}

std::vector<uint8_t> build_default_config() {
  struct PerfettoPbMsgWriter writer;
  struct PerfettoHeapBuffer* hb = PerfettoHeapBufferCreate(&writer);
  struct perfetto_protos_TraceConfig cfg;
  PerfettoPbMsgInit(&cfg.msg, &writer);

  {
    struct perfetto_protos_TraceConfig_BufferConfig buf;
    perfetto_protos_TraceConfig_begin_buffers(&cfg, &buf);
    perfetto_protos_TraceConfig_BufferConfig_set_size_kb(&buf, 64);
    perfetto_protos_TraceConfig_end_buffers(&cfg, &buf);
  }
  {
    struct perfetto_protos_TraceConfig_DataSource ds;
    perfetto_protos_TraceConfig_begin_data_sources(&cfg, &ds);
    {
      struct perfetto_protos_DataSourceConfig dsc;
      perfetto_protos_TraceConfig_DataSource_begin_config(&ds, &dsc);
      perfetto_protos_DataSourceConfig_set_cstr_name(&dsc, "track_event");
      {
        struct perfetto_protos_TrackEventConfig te;
        perfetto_protos_DataSourceConfig_begin_track_event_config(&dsc, &te);
        // enabled_categories is repeated in TraceEventConfig. The C proto
        // helper appends one entry per call.
        perfetto_protos_TrackEventConfig_set_cstr_enabled_categories(&te, "default");
        perfetto_protos_TrackEventConfig_set_cstr_enabled_categories(&te, "unity");
        perfetto_protos_TrackEventConfig_set_cstr_enabled_categories(&te, "android");
        perfetto_protos_TrackEventConfig_set_cstr_enabled_categories(&te, "cpu");
        perfetto_protos_TrackEventConfig_set_cstr_enabled_categories(&te, "frame");
        perfetto_protos_DataSourceConfig_end_track_event_config(&dsc, &te);
      }
      perfetto_protos_TraceConfig_DataSource_end_config(&ds, &dsc);
    }
    perfetto_protos_TraceConfig_end_data_sources(&cfg, &ds);
  }

  size_t size = PerfettoPbMsgWriterGetWrittenSize(&writer);
  std::vector<uint8_t> out(size);
  PerfettoHeapBufferCopyInto(hb, &writer, out.data(), size);
  PerfettoHeapBufferDestroy(hb, &writer);
  return out;
}

struct ReadCtx {
  std::vector<uint8_t> data;
};

void read_trace_cb(struct PerfettoTracingSessionImpl*, const void* data, size_t size, bool /*has_more*/, void* user_arg) {
  ReadCtx* ctx = static_cast<ReadCtx*>(user_arg);
  if (!ctx || !data || size == 0) return;
  const uint8_t* bytes = static_cast<const uint8_t*>(data);
  ctx->data.insert(ctx->data.end(), bytes, bytes + size);
}

up_status require_initialized() {
  if (!g_initialized.load(std::memory_order_acquire)) {
    return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  }
  return UP_OK;
}

up_status require_category(const char* category, PerfettoTeCategory*& out) {
  out = find_category(category);
  if (!out) return fail(UP_ERR_INVALID_ARGUMENT, "unknown category");
  return UP_OK;
}

// Caller must hold g_mutex and have validated backend/initialization state.
up_status session_stop_locked(uint8_t** out_data, size_t* out_len) {
  if (!g_session) return fail(UP_ERR_NO_SESSION, "no active session");
  if (!out_data || !out_len) {
    return fail(UP_ERR_INVALID_ARGUMENT, "out_data/out_len required");
  }
  *out_data = nullptr;
  *out_len = 0;

  PerfettoTracingSessionStopBlocking(g_session);
  ReadCtx ctx;
  PerfettoTracingSessionReadTraceBlocking(g_session, read_trace_cb, &ctx);
  PerfettoTracingSessionDestroy(g_session);
  g_session = nullptr;

  uint8_t* buf = static_cast<uint8_t*>(std::malloc(ctx.data.size()));
  if (!buf && !ctx.data.empty()) {
    return fail(UP_ERR_INTERNAL, "failed to allocate trace buffer");
  }
  if (!ctx.data.empty()) {
    std::memcpy(buf, ctx.data.data(), ctx.data.size());
  }
  *out_data = buf;
  *out_len = ctx.data.size();
  set_error("ok");
  return UP_OK;
}

}  // namespace

extern "C" {

UP_API up_status up_init(int32_t backend) {
  if (backend != UP_BACKEND_IN_PROCESS && backend != UP_BACKEND_SYSTEM) {
    return fail(UP_ERR_INVALID_ARGUMENT, "invalid backend");
  }
  std::lock_guard<std::mutex> lock(g_mutex);
  if (g_initialized.load(std::memory_order_acquire)) {
    if (g_backend.load(std::memory_order_relaxed) == backend) {
      set_error("ok");
      return UP_OK;
    }
    return fail(UP_ERR_ALREADY_INITIALIZED, "already initialized with different backend");
  }

  struct PerfettoProducerInitArgs args = PERFETTO_PRODUCER_INIT_ARGS_INIT();
  args.backends = (backend == UP_BACKEND_IN_PROCESS) ? PERFETTO_BACKEND_IN_PROCESS : PERFETTO_BACKEND_SYSTEM;
  PerfettoProducerInit(args);
  PerfettoTeInit();
  ensure_categories_registered_locked();

  g_backend.store(backend, std::memory_order_relaxed);
  g_initialized.store(true, std::memory_order_release);
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_shutdown(void) {
  std::lock_guard<std::mutex> lock(g_mutex);
  if (g_session) {
    PerfettoTracingSessionStopBlocking(g_session);
    PerfettoTracingSessionDestroy(g_session);
    g_session = nullptr;
  }
  g_initialized.store(false, std::memory_order_release);
  set_error("ok");
  return UP_OK;
}

UP_API int32_t up_is_initialized(void) {
  return g_initialized.load(std::memory_order_acquire) ? 1 : 0;
}

UP_API up_status up_session_start(const uint8_t* config, size_t len) {
  std::lock_guard<std::mutex> lock(g_mutex);
  if (!g_initialized.load(std::memory_order_acquire)) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  if (g_backend.load(std::memory_order_relaxed) == UP_BACKEND_SYSTEM) {
    return fail(UP_ERR_NOT_SUPPORTED, "system backend does not support in-process session control");
  }
  if (g_session) {
    return fail(UP_ERR_INVALID_ARGUMENT, "session already active");
  }

  std::vector<uint8_t> cfg_storage;
  const void* cfg_ptr = config;
  size_t cfg_len = len;
  if (!config || len == 0) {
    cfg_storage = build_default_config();
    cfg_ptr = cfg_storage.data();
    cfg_len = cfg_storage.size();
  }

  g_session = PerfettoTracingSessionInProcessCreate();
  if (!g_session) return fail(UP_ERR_INTERNAL, "failed to create tracing session");
  PerfettoTracingSessionSetup(g_session, const_cast<void*>(cfg_ptr), cfg_len);
  PerfettoTracingSessionStartBlocking(g_session);
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_session_stop(uint8_t** out_data, size_t* out_len) {
  if (out_data) *out_data = nullptr;
  if (out_len) *out_len = 0;
  std::lock_guard<std::mutex> lock(g_mutex);
  if (!g_initialized.load(std::memory_order_acquire)) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
  if (g_backend.load(std::memory_order_relaxed) == UP_BACKEND_SYSTEM) {
    return fail(UP_ERR_NOT_SUPPORTED, "system backend does not support trace readback");
  }
  return session_stop_locked(out_data, out_len);
}

UP_API up_status up_session_stop_to_file(const char* path) {
  if (!path || path[0] == '\0') return fail(UP_ERR_INVALID_ARGUMENT, "path required");
  uint8_t* data = nullptr;
  size_t len = 0;
  {
    std::lock_guard<std::mutex> lock(g_mutex);
    if (!g_initialized.load(std::memory_order_acquire)) return fail(UP_ERR_NOT_INITIALIZED, "not initialized");
    if (g_backend.load(std::memory_order_relaxed) == UP_BACKEND_SYSTEM) {
      return fail(UP_ERR_NOT_SUPPORTED, "system backend does not support trace readback");
    }
    up_status st = session_stop_locked(&data, &len);
    if (st != UP_OK) return st;
  }

  FILE* f = std::fopen(path, "wb");
  if (!f) {
    up_buffer_free(data);
    return fail(UP_ERR_INTERNAL, "failed to open output file");
  }
  size_t written = std::fwrite(data, 1, len, f);
  std::fclose(f);
  up_buffer_free(data);
  if (written != len) {
    return fail(UP_ERR_INTERNAL, "failed to write full trace");
  }
  set_error("ok");
  return UP_OK;
}

UP_API void up_buffer_free(uint8_t* data) {
  std::free(data);
}

UP_API up_status up_slice_begin(const char* category, const char* name) {
  up_status st = require_initialized();
  if (st != UP_OK) return st;
  if (!name) return fail(UP_ERR_INVALID_ARGUMENT, "name required");
  PerfettoTeCategory* cat = nullptr;
  st = require_category(category, cat);
  if (st != UP_OK) return st;
  PERFETTO_TE(*cat, PERFETTO_TE_SLICE_BEGIN(name));
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_slice_end(const char* category) {
  up_status st = require_initialized();
  if (st != UP_OK) return st;
  PerfettoTeCategory* cat = nullptr;
  st = require_category(category, cat);
  if (st != UP_OK) return st;
  PERFETTO_TE(*cat, PERFETTO_TE_SLICE_END());
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_instant(const char* category, const char* name) {
  up_status st = require_initialized();
  if (st != UP_OK) return st;
  if (!name) return fail(UP_ERR_INVALID_ARGUMENT, "name required");
  PerfettoTeCategory* cat = nullptr;
  st = require_category(category, cat);
  if (st != UP_OK) return st;
  PERFETTO_TE(*cat, PERFETTO_TE_INSTANT(name));
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_counter_int64(const char* category, const char* name, int64_t value) {
  up_status st = require_initialized();
  if (st != UP_OK) return st;
  if (!name) return fail(UP_ERR_INVALID_ARGUMENT, "name required");
  PerfettoTeCategory* cat = nullptr;
  st = require_category(category, cat);
  if (st != UP_OK) return st;
  PERFETTO_TE(*cat, PERFETTO_TE_COUNTER(),
              PERFETTO_TE_COUNTER_TRACK(name, PerfettoTeProcessTrackUuid()),
              PERFETTO_TE_INT_COUNTER(value));
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_counter_double(const char* category, const char* name, double value) {
  up_status st = require_initialized();
  if (st != UP_OK) return st;
  if (!name) return fail(UP_ERR_INVALID_ARGUMENT, "name required");
  PerfettoTeCategory* cat = nullptr;
  st = require_category(category, cat);
  if (st != UP_OK) return st;
  PERFETTO_TE(*cat, PERFETTO_TE_COUNTER(),
              PERFETTO_TE_COUNTER_TRACK(name, PerfettoTeProcessTrackUuid()),
              PERFETTO_TE_DOUBLE_COUNTER(value));
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_async_begin(const char* category, const char* name, uint64_t track_id) {
  up_status st = require_initialized();
  if (st != UP_OK) return st;
  if (!name) return fail(UP_ERR_INVALID_ARGUMENT, "name required");
  if (track_id == 0) return fail(UP_ERR_INVALID_ARGUMENT, "track_id must be non-zero");
  PerfettoTeCategory* cat = nullptr;
  st = require_category(category, cat);
  if (st != UP_OK) return st;
  PERFETTO_TE(*cat, PERFETTO_TE_SLICE_BEGIN(name),
              PERFETTO_TE_NAMED_TRACK("async", track_id, PerfettoTeProcessTrackUuid()));
  set_error("ok");
  return UP_OK;
}

UP_API up_status up_async_end(const char* category, uint64_t track_id) {
  up_status st = require_initialized();
  if (st != UP_OK) return st;
  if (track_id == 0) return fail(UP_ERR_INVALID_ARGUMENT, "track_id must be non-zero");
  PerfettoTeCategory* cat = nullptr;
  st = require_category(category, cat);
  if (st != UP_OK) return st;
  PERFETTO_TE(*cat, PERFETTO_TE_SLICE_END(),
              PERFETTO_TE_NAMED_TRACK("async", track_id, PerfettoTeProcessTrackUuid()));
  set_error("ok");
  return UP_OK;
}

UP_API uint64_t up_next_flow_id(void) {
  return g_next_flow.fetch_add(1, std::memory_order_relaxed);
}

UP_API up_status up_set_thread_name(const char* name) {
  up_status st = require_initialized();
  if (st != UP_OK) return st;
  if (!name || name[0] == '\0') return fail(UP_ERR_INVALID_ARGUMENT, "name required");

  // Use the "any categories" impl so the descriptor is emitted whenever the
  // track_event data source is active, independent of category filters.
  struct PerfettoTeCategory any_cat = PerfettoTeRegisteredDynamicCategory();
  struct PerfettoDsRootTracePacket root;
  struct PerfettoTeTimestamp ts = PerfettoTeGetTimestamp();
  struct PerfettoTeLlIterator it = PerfettoTeLlBeginSlowPath(&any_cat, ts);
  for (; it.impl.ds.tracer != nullptr;
       PerfettoTeLlNext(&any_cat, ts, &it)) {
    PerfettoTeLlPacketBegin(&it, &root);
    {
      struct perfetto_protos_TrackDescriptor td;
      perfetto_protos_TracePacket_begin_track_descriptor(&root.msg, &td);
      perfetto_protos_TrackDescriptor_set_uuid(&td, PerfettoTeThreadTrackUuid());
      perfetto_protos_TrackDescriptor_set_parent_uuid(&td, PerfettoTeProcessTrackUuid());
      {
        struct perfetto_protos_ThreadDescriptor thread;
        perfetto_protos_TrackDescriptor_begin_thread(&td, &thread);
        perfetto_protos_ThreadDescriptor_set_pid(&thread, static_cast<int32_t>(UP_GETPID()));
        perfetto_protos_ThreadDescriptor_set_tid(
            &thread, static_cast<int64_t>(PerfettoGetThreadId()));
        perfetto_protos_ThreadDescriptor_set_cstr_thread_name(&thread, name);
        perfetto_protos_TrackDescriptor_end_thread(&td, &thread);
      }
      perfetto_protos_TracePacket_end_track_descriptor(&root.msg, &td);
    }
    PerfettoTeLlPacketEnd(&it, &root);
  }
  set_error("ok");
  return UP_OK;
}

UP_API const char* up_last_error(void) {
  return g_last_error.c_str();
}

}  // extern "C"
