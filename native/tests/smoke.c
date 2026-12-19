#include "unityperfetto.h"

#include <assert.h>
#include <stdio.h>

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

  assert(up_slice_begin("unity", "smoke") == UP_OK);
  assert(up_slice_end("unity") == UP_OK);
  assert(up_instant("unity", "smoke.instant") == UP_OK);
  assert(up_counter_int64("unity", "smoke.counter", 1) == UP_OK);
  assert(up_counter_double("unity", "smoke.counterd", 1.0) == UP_OK);
  assert(up_async_begin("unity", "smoke.async", 42) == UP_OK);
  assert(up_async_end("unity", 42) == UP_OK);

  assert(up_shutdown() == UP_OK);
  assert(up_is_initialized() == 0);
  assert(up_slice_begin("unity", "smoke") == UP_ERR_NOT_INITIALIZED);

  printf("SMOKE_OK\n");
  return 0;
}
