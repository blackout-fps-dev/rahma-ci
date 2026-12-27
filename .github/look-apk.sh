#!/usr/bin/env bash
set -uo pipefail
UNITY=/opt/unity/Editor/Unity
mkdir -p /ci/out
LC=$(find /opt/unity -name Unity.Licensing.Client -type f 2>/dev/null | head -1)
[ -n "${LC:-}" ] && timeout 240 "$LC" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" >/ci/out/activate.log 2>&1
echo "activation exit=$?"
"$UNITY" -batchmode -nographics -quit -createProject /ci/proj -logFile /ci/out/create.log; echo "create=$?"
mkdir -p /ci/proj/Assets/Editor && cp /ci/looksrc/AddUrp.cs /ci/proj/Assets/Editor/AddUrp.cs
"$UNITY" -batchmode -nographics -quit -projectPath /ci/proj -executeMethod AddUrp.Run -logFile /ci/out/addurp.log; echo "addurp=$?"
mkdir -p /ci/proj/Assets/Look/Runtime /ci/proj/Assets/Look/Editor
cp /ci/looksrc/LookAssets.cs /ci/looksrc/LookSwap.cs /ci/looksrc/LookCapture.cs /ci/proj/Assets/Look/Runtime/
cp /ci/looksrc/LookSetup.cs /ci/looksrc/LookSetupOnly.cs /ci/looksrc/LookBuildAndroid.cs /ci/proj/Assets/Look/Editor/
"$UNITY" -batchmode -nographics -quit -projectPath /ci/proj -executeMethod LookSetupOnly.Run -logFile /ci/out/setup.log; echo "setup=$?"
grep -a 'LOOKDEV' /ci/out/setup.log | head -8
"$UNITY" -batchmode -nographics -quit -projectPath /ci/proj -executeMethod LookBuildAndroid.Run -logFile /ci/out/apk.log; echo "apk=$?"
grep -a 'LOOKDEV apk' /ci/out/apk.log; ls -l /ci/proj/Build 2>&1
