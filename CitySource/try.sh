#!/bin/bash
# Copies the builders into the project, runs one of them in a Unity without a window, and takes them out again.
# Usage: try.sh <Class.Method>
cd "$(dirname "$0")/.." && mkdir -p Assets/Editor && for f in MeshMaker CityKit CityMap CityPictures CityGame; do [ -f CitySource/$f.cs.txt ] && cp CitySource/$f.cs.txt Assets/Editor/$f.cs; done
timeout 900 ~/Unity/Hub/Editor/6000.7.1f1/Editor/Unity -batchmode -quit -projectPath "$PWD" -executeMethod "$1" -logFile Logs/build.log >/dev/null 2>&1; echo "exit $?"
grep -aE "error CS|Shader error|Exception|_DONE|^RES|no such" Logs/build.log | sort -u | head -30
rm -rf Assets/Editor Assets/Editor.meta
