#!/bin/sh
# Cross-compiles gpbstats64.dlo (Windows x64 DLL) with clang and lld-link.
# Freestanding: links only against kernel32, through an import library generated
# from kernel32.def, so no Windows SDK or C runtime is needed to build or run it.
set -eu
cd "$(dirname "$0")"
mkdir -p build
llvm-dlltool -m i386:x86-64 -d kernel32.def -l build/kernel32.lib
clang --target=x86_64-pc-windows-msvc -std=c99 -O2 -Wall -Wextra -Werror \
	-ffreestanding -fno-builtin -fno-stack-protector -mno-stack-arg-probe \
	-c src/gpbstats.c -o build/gpbstats.obj
lld-link /dll /nodefaultlib /entry:DllMain /machine:x64 /subsystem:windows \
	/out:build/gpbstats64.dlo build/gpbstats.obj build/kernel32.lib
echo "built plugin/build/gpbstats64.dlo"
