# rttyeng — IonoTTY's RTTY decoders A, B and C (and its AFSK modulator) as one
# shared library for the C# application. GCC/Clang (MinGW-w64 on Windows):
# decoder C needs .incbin and per-ISA builds, as in IonoTTY.
cmake_minimum_required(VERSION 3.16)
project(rttyeng C)
set(CMAKE_C_STANDARD 11)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
set(IT ${CMAKE_CURRENT_SOURCE_DIR}/ionotty)
set(DR ${IT}/third_party/drtty)

add_library(rttycore STATIC ${IT}/core/rtty_dec.c ${IT}/core/front.c ${IT}/core/spectrum.c
            ${IT}/core/words.c ${IT}/core/deeplex.c ${IT}/core/cty.c ${IT}/core/tx.c ${IT}/core/zoomfft.c)
target_include_directories(rttycore PUBLIC ${IT}/core)
target_compile_options(rttycore PRIVATE -O2)
if(NOT WIN32)
  target_link_libraries(rttycore PUBLIC m)
endif()

include(CheckCSourceCompiles)
check_c_source_compiles("#if !defined(__x86_64__) && !defined(__i386__)
#error not x86
#endif
int main(void) { return 0; }" RENG_X86)
add_library(drtty_avx2 STATIC ${DR}/drtty_enc_avx2.c)
target_include_directories(drtty_avx2 PRIVATE ${DR}/compat ${DR})
if(RENG_X86)
  target_compile_options(drtty_avx2 PRIVATE -O2 -mavx2 -mfma -ffp-contract=off)
else()
  target_compile_options(drtty_avx2 PRIVATE -O2 -ffp-contract=off)
endif()
add_library(drtty STATIC ${DR}/drtty_front.c ${DR}/drtty_kernel.c ${DR}/drtty_merge.c
            ${DR}/drtty_enc_generic.c ${DR}/drtty_enc_sse.c ${DR}/glue.c ${IT}/core/deep.c)
target_include_directories(drtty PUBLIC ${DR}/compat ${DR} ${IT}/core)
target_compile_options(drtty PRIVATE -O2 -ffp-contract=off)
target_compile_definitions(drtty PRIVATE DRTTY_BLOB_PATH=${DR}/deeprtty.bin)
set_source_files_properties(${DR}/glue.c PROPERTIES OBJECT_DEPENDS ${DR}/deeprtty.bin)
target_link_libraries(drtty PUBLIC drtty_avx2 rttycore)

add_library(rttyeng SHARED rttyeng.c)
target_compile_definitions(rttyeng PRIVATE IONOTTY_DEEP=1)
target_compile_options(rttyeng PRIVATE -O2 -Wall)
target_link_libraries(rttyeng PRIVATE drtty rttycore)
if(WIN32)
  # the core's own functions (rtx_*, afsk_*) are called from C# too
  target_link_options(rttyeng PRIVATE -static -static-libgcc -Wl,--export-all-symbols)
  set_target_properties(rttyeng PROPERTIES PREFIX "")
else()
  find_package(Threads REQUIRED)
  target_link_libraries(rttyeng PRIVATE Threads::Threads m)
endif()
