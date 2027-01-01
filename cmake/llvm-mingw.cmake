# llvm-mingw from deps/ instead of Visual Studio.
set(CMAKE_SYSTEM_NAME Windows)
set(CMAKE_SYSTEM_PROCESSOR AMD64)
if(CMAKE_HOST_WIN32)
    set(_llvm "${CMAKE_CURRENT_LIST_DIR}/../deps/llvm-mingw/bin")
    set(CMAKE_C_COMPILER   "${_llvm}/clang.exe")
    set(CMAKE_CXX_COMPILER "${_llvm}/clang++.exe")
    set(CMAKE_RC_COMPILER  "${_llvm}/llvm-windres.exe")
else()   # Linux and macOS build the same Windows program, for Proton or Wine
    string(TOLOWER "${CMAKE_HOST_SYSTEM_NAME}" _host)
    set(_llvm "${CMAKE_CURRENT_LIST_DIR}/../deps/${_host}/llvm-mingw/bin/x86_64-w64-mingw32")
    set(CMAKE_C_COMPILER   "${_llvm}-clang")
    set(CMAKE_CXX_COMPILER "${_llvm}-clang++")
    set(CMAKE_RC_COMPILER  "${_llvm}-windres")
endif()
# -fms-extensions: without it clang ignores __declspec(thread) and __declspec(align)
#   with only a warning, and threads then share variables.
# _WIN32_WINNT: llvm-mingw assumes Windows 7 otherwise.
set(CMAKE_C_FLAGS_INIT   "-fms-extensions -D_WIN32_WINNT=0x0A00")
set(CMAKE_CXX_FLAGS_INIT "-fms-extensions -D_WIN32_WINNT=0x0A00")
