find_package(Threads REQUIRED)

# Put the samples next to the OptickCore shared library so that they can be run from the build tree
if(NOT CMAKE_RUNTIME_OUTPUT_DIRECTORY)
	set(CMAKE_RUNTIME_OUTPUT_DIRECTORY "${Optick_BINARY_DIR}")
endif()


# Code shared by the console samples
file(GLOB TEST_ENGINE_SRC "Common/TestEngine/*.*")
source_group("TestEngine" FILES ${TEST_ENGINE_SRC})


# Console App
add_executable(ConsoleApp "ConsoleApp/main.cpp" ${TEST_ENGINE_SRC})
target_include_directories(ConsoleApp PRIVATE "Common/TestEngine")
target_link_libraries(ConsoleApp PRIVATE OptickCore Threads::Threads)
set_target_properties(ConsoleApp PROPERTIES FOLDER Samples)


# Multithreaded Console App
add_executable(ConsoleAppMT "ConsoleAppMT/main.cpp" ${TEST_ENGINE_SRC})
target_include_directories(ConsoleAppMT PRIVATE "Common/TestEngine")
target_link_libraries(ConsoleAppMT PRIVATE OptickCore Threads::Threads)
set_target_properties(ConsoleAppMT PROPERTIES FOLDER Samples)


# DirectX 12
if(WIN32 AND OPTICK_USE_D3D12)
	file(GLOB D3D12_SAMPLE_SRC "WindowsD3D12/*.cpp" "WindowsD3D12/*.h")
	add_executable(WindowsD3D12 WIN32 ${D3D12_SAMPLE_SRC})
	target_compile_definitions(WindowsD3D12 PRIVATE
		UNICODE
		_UNICODE
		SAMPLE_ASSETS_DIR=L"${CMAKE_CURRENT_SOURCE_DIR}/WindowsD3D12/"
	)
	target_link_libraries(WindowsD3D12 PRIVATE OptickCore d3d12 dxgi d3dcompiler)
	set_target_properties(WindowsD3D12 PROPERTIES FOLDER Samples)
endif()
