cmake_minimum_required(VERSION 3.22)
project(unityperfetto_jni LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

set(UP_NATIVE_DIR "${CMAKE_CURRENT_LIST_DIR}/../../../../../native")

add_library(unityperfetto SHARED
  ${UP_NATIVE_DIR}/src/unityperfetto.cpp
  ${UP_NATIVE_DIR}/perfetto/perfetto_c.cc
  unityperfetto_jni.cpp
)

target_include_directories(unityperfetto
  PRIVATE
    ${UP_NATIVE_DIR}/include
    ${UP_NATIVE_DIR}/perfetto
)

find_library(log-lib log)
find_library(android-lib android)
target_link_libraries(unityperfetto PRIVATE ${log-lib} ${android-lib})

# Android 15+ (16 KB page size) requires 64-bit shared libraries to have
# ELF LOAD segments aligned to 16 KB.
if(CMAKE_ANDROID_ARCH_ABI STREQUAL "arm64-v8a" OR CMAKE_ANDROID_ARCH_ABI STREQUAL "x86_64")
  target_link_options(unityperfetto PRIVATE
    "-Wl,-z,max-page-size=16384"
    "-Wl,-z,common-page-size=16384"
  )
endif()

target_compile_options(unityperfetto PRIVATE -Wall -Wextra -Wno-unused-parameter -fvisibility=hidden)
set_target_properties(unityperfetto PROPERTIES
  CXX_VISIBILITY_PRESET hidden
  VISIBILITY_INLINES_HIDDEN YES
)
