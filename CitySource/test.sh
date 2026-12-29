#!/bin/bash
# Plays the city map in copies of the project, without a window and without sound, three at a time.
# Usage: test.sh <folder for the copies> [test names]
P="$(cd "$(dirname "$0")/.." && pwd)"; W="$1"; shift; T=(${@:-Climbing WallRunning Walking Everybody}); U=~/Unity/Hub/Editor/6000.7.1f1/Editor/Unity
one() { n=$1; shift; C="$W/copy$n"; mkdir -p "$C"; rsync -a --delete --exclude Temp --exclude Logs --exclude .git --exclude Builds "$P/" "$C/"; mkdir -p "$C/Assets/PlayTests"; cp "$P/CitySource/CityTests.cs.txt" "$C/Assets/PlayTests/CityTests.cs"
  sed -i 's/"dependencies": {/"dependencies": {\n    "com.unity.test-framework": "'$(sed -n 's/.*"version": *"\(.*\)".*/\1/p' "$P"/Library/PackageCache/com.unity.test-framework@*/package.json | head -1)'",/' "$C/Packages/manifest.json"; sed -i 's/playModeTestRunnerEnabled: 0/playModeTestRunnerEnabled: 1/' "$C/ProjectSettings/ProjectSettings.asset"
  timeout 300 $U -batchmode -projectPath "$C" -runTests -testPlatform PlayMode -testFilter "$(IFS=';'; echo "${*/#/CityTests.}")" -testResults "$C/result.xml" -logFile "$C/test.log" >/dev/null 2>&1; echo "== $* (exit $?)"; grep -aE "^RES|error CS|Exception:|^Assert" "$C/test.log" | sort -u | head -60; }
k=0; for t in "${T[@]}"; do k=$((k+1)); one $k "$t" > "$W/$k.txt" & [ $((k % 3)) = 0 ] && wait; done; wait; cat "$W"/[0-9].txt; rm -f "$W"/[0-9].txt
