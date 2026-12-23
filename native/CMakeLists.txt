cmake_minimum_required(VERSION 3.22)
project(unityperfetto LANGUAGES C CXX)

set(CMAKE_C_STANDARD 11)
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

add_library(unityperfetto SHARED
  src/unityperfetto.cpp
  perfetto/perfetto_c.cc
)

target_include_directories(unityperfetto
  PUBLIC
    ${CMAKE_CURRENT_SOURCE_DIR}/include
  PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}/perfetto
    ${CMAKE_CURRENT_SOURCE_DIR}/src
)

target_compile_definitions(unityperfetto PRIVATE UNITY_PERFETTO_EXPORTS)

if(ANDROID)
  find_library(log-lib log)
  find_library(android-lib android)
  target_link_libraries(unityperfetto PRIVATE ${log-lib} ${android-lib})

  # Android 15+ (16 KB page size) requires 64-bit shared libraries to have
  # ELF LOAD segments aligned to 16 KB, otherwise the system shows a warning
  # dialog and refuses to load the app on 16 KB devices.
  if(CMAKE_ANDROID_ARCH_ABI STREQUAL "arm64-v8a" OR CMAKE_ANDROID_ARCH_ABI STREQUAL "x86_64")
    target_link_options(unityperfetto PRIVATE
      "-Wl,-z,max-page-size=16384"
      "-Wl,-z,common-page-size=16384"
    )
  endif()
endif()

if(CMAKE_CXX_COMPILER_ID MATCHES "Clang|GNU")
  target_compile_options(unityperfetto PRIVATE -Wall -Wextra -Wno-unused-parameter -fvisibility=hidden)
endif()

# Export only up_* symbols on Unix linkers.
if(ANDROID OR UNIX)
  set_target_properties(unityperfetto PROPERTIES
    CXX_VISIBILITY_PRESET hidden
    VISIBILITY_INLINES_HIDDEN YES
  )
endif()
