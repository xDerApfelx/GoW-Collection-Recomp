# One game of the God of War Collection on ps3kit:
#   cmake -S games -B build/gow1 -DGAME=gow1
cmake_minimum_required(VERSION 3.20)
set(GAME gow1 CACHE STRING "game folder in games/")
project(${GAME} LANGUAGES C CXX)
set(CMAKE_C_STANDARD 17)
set(CMAKE_CXX_STANDARD 20)

set(G "${CMAKE_CURRENT_SOURCE_DIR}/${GAME}")
set(KIT "${CMAKE_CURRENT_SOURCE_DIR}/../external/GoW-Ascension-Recomp/ps3kit" CACHE PATH "ps3kit")
get_filename_component(KIT "${KIT}" ABSOLUTE)
add_subdirectory("${KIT}" ps3kit EXCLUDE_FROM_ALL)

find_package(Python3 COMPONENTS Interpreter REQUIRED)
file(GLOB_RECURSE KIT_LIBS CONFIGURE_DEPENDS "${KIT}/libs/*.c")
set(NIDS "${CMAKE_CURRENT_BINARY_DIR}/ppu_hle_nids.cpp")
add_custom_command(OUTPUT "${NIDS}"
    COMMAND "${Python3_EXECUTABLE}" -X utf8 "${KIT}/tools/gen_hle_nids.py" --out "${NIDS}" --all
    DEPENDS "${KIT}/tools/gen_hle_nids.py" ${KIT_LIBS})

file(GLOB PPU CONFIGURE_DEPENDS "${G}/src/*.cpp")
file(GLOB SPU CONFIGURE_DEPENDS "${G}/spu/*/spu_recomp.c" "${G}/spu/*.c")
file(GLOB COMMON CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/common/*.c")
file(GLOB HOST CONFIGURE_DEPENDS "${G}/host/*.cpp")
list(APPEND SPU "${KIT}/runtime/spu/spu_dispatch_mt.c")

add_executable(${GAME} "${KIT}/runtime/ppu/tests/boot_main.cpp"
    "${KIT}/runtime/ppu/ppu_loader.cpp" "${KIT}/runtime/ppu/ppu_hle.cpp"
    "${KIT}/runtime/ppu/ppu_fs.cpp" "${KIT}/runtime/ppu/ppu_sysprx.cpp"
    "${NIDS}" ${COMMON} ${PPU} ${SPU} ${HOST})
target_include_directories(${GAME} PRIVATE "${G}/src" "${KIT}/include" "${KIT}/runtime/ppu"
    "${KIT}/runtime/spu" "${KIT}/runtime/memory" "${KIT}/runtime/syscalls"
    "${KIT}/runtime/platform" "${KIT}/libs/video")
target_compile_options(${GAME} PRIVATE -fno-strict-aliasing)
# movie.c (the films of Volume II) reads ffmpeg structures.
set_source_files_properties("${CMAKE_CURRENT_SOURCE_DIR}/common/movie.c" PROPERTIES
    INCLUDE_DIRECTORIES "${KIT}/libs;${PS3RECOMP_FFMPEG_INCLUDE_DIR}" COMPILE_DEFINITIONS PS3RECOMP_FFMPEG_RUNTIME)
# framerate.c: address of the "frames per second" variable (EU release).
# skip.c: the movie player object of God of War 1 and 2.
set(MOVIE_gow1 0x6E9B50)
set(MOVIE_gow2 0x828FE0)
set(STATE_gow1 0x614)
set(STATE_gow2 0x61C)
if(DEFINED MOVIE_${GAME})
    set_source_files_properties("${CMAKE_CURRENT_SOURCE_DIR}/common/skip.c" PROPERTIES COMPILE_DEFINITIONS "MOVIE_ADDRESS=${MOVIE_${GAME}}u;MOVIE_STATE=${STATE_${GAME}}")
endif()
set(RATE_gow1 0x531E00)
set(RATE_gow2 0x572124)
if(DEFINED RATE_${GAME})
    set_source_files_properties("${CMAKE_CURRENT_SOURCE_DIR}/common/framerate.c" PROPERTIES COMPILE_DEFINITIONS "FRAMERATE_ADDRESS=${RATE_${GAME}}u")
endif()
target_link_libraries(${GAME} PRIVATE ps3recomp_runtime dbghelp user32 gdi32 winmm dxguid
    d3d12 dxgi d3dcompiler ole32 bcrypt pdh winhttp ws2_32 synchronization)
# Map file: matches crash addresses to functions.
target_link_options(${GAME} PRIVATE -static "-Wl,-Map=${GAME}.map")

# Same options as the Ascension port: AVX2/FMA, but no automatic contraction of a*b+c.
set_source_files_properties(${PPU} PROPERTIES COMPILE_OPTIONS "-w;-ffp-contract=off;-mavx2;-mfma")
set_source_files_properties(${SPU} PROPERTIES
    COMPILE_OPTIONS "-w;-msse4.1;-mfma;-ffp-contract=off;-frounding-math"
    COMPILE_DEFINITIONS "SPU_USE_DISPATCH_MT;SPU_ASSUME_SPU_FP;SPU_XFLOAT_RESULT_CHECK;SPU_LS_NO_HOOKS;SPU_HELPERS2")
