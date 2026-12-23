cmake_minimum_required(VERSION 3.22)
project(KinetiXFbx C)

set(CMAKE_C_STANDARD 99)
set(CMAKE_C_STANDARD_REQUIRED ON)

set(UFBX_WRITE_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../ufbx-write")

add_library(kinetix_fbx SHARED
    kinetix_fbx.c
    ${UFBX_WRITE_DIR}/ufbx_write.c
)

target_include_directories(kinetix_fbx PRIVATE
    ${UFBX_WRITE_DIR}
)

target_compile_definitions(kinetix_fbx PRIVATE
    UFBXW_BUILD
)

if(UNIX AND NOT APPLE)
    target_link_libraries(kinetix_fbx PRIVATE m)
endif()

set_target_properties(kinetix_fbx PROPERTIES
    OUTPUT_NAME "kinetix_fbx"
)
