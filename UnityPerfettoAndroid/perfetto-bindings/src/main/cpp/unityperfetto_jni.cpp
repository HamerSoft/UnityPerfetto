#include "unityperfetto.h"

#include <jni.h>

#include <cstdint>
#include <vector>

namespace {
const char* jstring_to_cstr(JNIEnv* env, jstring value, jboolean* is_copy) {
  if (value == nullptr) {
    *is_copy = JNI_FALSE;
    return nullptr;
  }
  *is_copy = JNI_TRUE;
  return env->GetStringUTFChars(value, nullptr);
}

void release_cstr(JNIEnv* env, jstring value, const char* cstr, jboolean is_copy) {
  if (is_copy == JNI_TRUE && value != nullptr && cstr != nullptr) {
    env->ReleaseStringUTFChars(value, cstr);
  }
}
}  // namespace

extern "C" {

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeInit(JNIEnv*, jclass, jint backend) {
  return static_cast<jint>(up_init(static_cast<int32_t>(backend)));
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeShutdown(JNIEnv*, jclass) {
  return static_cast<jint>(up_shutdown());
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeIsInitialized(JNIEnv*, jclass) {
  return static_cast<jint>(up_is_initialized());
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeStartSession(JNIEnv* env, jclass, jbyteArray config) {
  if (config == nullptr) {
    return static_cast<jint>(up_session_start(nullptr, 0));
  }
  jsize len = env->GetArrayLength(config);
  if (len <= 0) {
    return static_cast<jint>(up_session_start(nullptr, 0));
  }
  std::vector<uint8_t> data(static_cast<size_t>(len));
  env->GetByteArrayRegion(config, 0, len, reinterpret_cast<jbyte*>(data.data()));
  if (env->ExceptionCheck()) {
    env->ExceptionClear();
    return static_cast<jint>(UP_ERR_INVALID_ARGUMENT);
  }
  return static_cast<jint>(up_session_start(data.data(), data.size()));
}

JNIEXPORT jbyteArray JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeStopSession(JNIEnv* env, jclass) {
  uint8_t* data = nullptr;
  size_t len = 0;
  up_status status = up_session_stop(&data, &len);
  if (status != UP_OK) {
    return nullptr;
  }

  jbyteArray out = env->NewByteArray(static_cast<jsize>(len));
  if (out == nullptr) {
    up_buffer_free(data);
    return nullptr;
  }
  if (len > 0) {
    env->SetByteArrayRegion(out, 0, static_cast<jsize>(len), reinterpret_cast<const jbyte*>(data));
    if (env->ExceptionCheck()) {
      env->ExceptionClear();
      up_buffer_free(data);
      return nullptr;
    }
  }
  up_buffer_free(data);
  return out;
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeStopSessionToFile(JNIEnv* env, jclass, jstring path) {
  jboolean copy = JNI_FALSE;
  const char* c_path = jstring_to_cstr(env, path, &copy);
  up_status status = up_session_stop_to_file(c_path);
  release_cstr(env, path, c_path, copy);
  return static_cast<jint>(status);
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeBeginSlice(JNIEnv* env, jclass, jstring category, jstring name) {
  jboolean cat_copy = JNI_FALSE;
  jboolean name_copy = JNI_FALSE;
  const char* c_category = jstring_to_cstr(env, category, &cat_copy);
  const char* c_name = jstring_to_cstr(env, name, &name_copy);
  up_status status = up_slice_begin(c_category, c_name);
  release_cstr(env, name, c_name, name_copy);
  release_cstr(env, category, c_category, cat_copy);
  return static_cast<jint>(status);
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeEndSlice(JNIEnv* env, jclass, jstring category) {
  jboolean cat_copy = JNI_FALSE;
  const char* c_category = jstring_to_cstr(env, category, &cat_copy);
  up_status status = up_slice_end(c_category);
  release_cstr(env, category, c_category, cat_copy);
  return static_cast<jint>(status);
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeInstant(JNIEnv* env, jclass, jstring category, jstring name) {
  jboolean cat_copy = JNI_FALSE;
  jboolean name_copy = JNI_FALSE;
  const char* c_category = jstring_to_cstr(env, category, &cat_copy);
  const char* c_name = jstring_to_cstr(env, name, &name_copy);
  up_status status = up_instant(c_category, c_name);
  release_cstr(env, name, c_name, name_copy);
  release_cstr(env, category, c_category, cat_copy);
  return static_cast<jint>(status);
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeCounterInt64(
    JNIEnv* env, jclass, jstring category, jstring name, jlong value) {
  jboolean cat_copy = JNI_FALSE;
  jboolean name_copy = JNI_FALSE;
  const char* c_category = jstring_to_cstr(env, category, &cat_copy);
  const char* c_name = jstring_to_cstr(env, name, &name_copy);
  up_status status = up_counter_int64(c_category, c_name, static_cast<int64_t>(value));
  release_cstr(env, name, c_name, name_copy);
  release_cstr(env, category, c_category, cat_copy);
  return static_cast<jint>(status);
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeCounterDouble(
    JNIEnv* env, jclass, jstring category, jstring name, jdouble value) {
  jboolean cat_copy = JNI_FALSE;
  jboolean name_copy = JNI_FALSE;
  const char* c_category = jstring_to_cstr(env, category, &cat_copy);
  const char* c_name = jstring_to_cstr(env, name, &name_copy);
  up_status status = up_counter_double(c_category, c_name, static_cast<double>(value));
  release_cstr(env, name, c_name, name_copy);
  release_cstr(env, category, c_category, cat_copy);
  return static_cast<jint>(status);
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeBeginAsync(
    JNIEnv* env, jclass, jstring category, jstring name, jlong track_id) {
  jboolean cat_copy = JNI_FALSE;
  jboolean name_copy = JNI_FALSE;
  const char* c_category = jstring_to_cstr(env, category, &cat_copy);
  const char* c_name = jstring_to_cstr(env, name, &name_copy);
  up_status status = up_async_begin(c_category, c_name, static_cast<uint64_t>(track_id));
  release_cstr(env, name, c_name, name_copy);
  release_cstr(env, category, c_category, cat_copy);
  return static_cast<jint>(status);
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeEndAsync(JNIEnv* env, jclass, jstring category, jlong track_id) {
  jboolean cat_copy = JNI_FALSE;
  const char* c_category = jstring_to_cstr(env, category, &cat_copy);
  up_status status = up_async_end(c_category, static_cast<uint64_t>(track_id));
  release_cstr(env, category, c_category, cat_copy);
  return static_cast<jint>(status);
}

JNIEXPORT jlong JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeNextFlowId(JNIEnv*, jclass) {
  return static_cast<jlong>(up_next_flow_id());
}

JNIEXPORT jint JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeSetThreadName(JNIEnv* env, jclass, jstring name) {
  jboolean name_copy = JNI_FALSE;
  const char* c_name = jstring_to_cstr(env, name, &name_copy);
  up_status status = up_set_thread_name(c_name);
  release_cstr(env, name, c_name, name_copy);
  return static_cast<jint>(status);
}

JNIEXPORT jstring JNICALL Java_com_hamersoft_unityperfetto_Perfetto_nativeLastError(JNIEnv* env, jclass) {
  const char* err = up_last_error();
  if (err == nullptr) {
    err = "unknown error";
  }
  return env->NewStringUTF(err);
}

}  // extern "C"
