Native save decompression    /    source and build
==================================================
The supplied App/libooz.dll, the embedded copy in PalCalc.SaveReader.dll and
the source tree's costura-win-x64/libooz.dll match the libooz.dll member
of the official zao/ooz Windows release byte for byte.

DLL SHA-256
f7f2d8fc1411e958f5e4f0ca48e60e2561988737f1e697a45f6e9b42f67f297a
https://github.com/zao/ooz/releases/tag/v0.2.3
https://github.com/zao/ooz/releases/download/v0.2.3/bun-0.2.3-x64-Release.zip

ooz-0.2.3-source.zip contains the source for that tag and its pinned SIMDe
submodule. Files are unchanged, with the dependency in place and a copy of
GPLv3 added. The application uses Ooz_Decompress. No game DLL is needed
to build this component. No bundled binary was replaced in this revision.

https://github.com/zao/ooz/tree/d52d2e2b67034baf68435c4673864e7f5e5b0f22
https://github.com/simd-everywhere/simde/tree/dd0b662fd8cf4b1617dbbb4d08aa053e512b08e4

Powzix, zao, rarten and contributors. Project provenance is in README.md
and the individual files. See the GPL-3.0-or-later notice in kraken.cpp,
the full GPLv3 text in Libraries/GPL-3.0.txt and the MIT notice in
Libraries/SIMDe.txt. Keep the file-level notices with the source.

To build the native library with CMake and MSVC x64, extract to a short
writable path. From the extracted ooz-0.2.3 directory, run each line in
a Visual Studio developer command prompt with the C++ workload installed.

cmake -S . -B build -A x64 -DOOZ_BUILD_BUN=OFF -DOOZ_BUILD_EXE=OFF
cmake --build build --config Release --target libooz

The build recipe follows the supplied CMake project. Compiler and linker
versions affect output. This release verified the publisher's binary and
did not recompile the native component. Review licensing of the combined
distribution separately before any public release.
