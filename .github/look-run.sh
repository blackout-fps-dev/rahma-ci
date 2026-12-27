#!/usr/bin/env bash
set -uo pipefail
UNITY=${UNITY_BIN:-/opt/unity/Editor/Unity}
[ -x "$UNITY" ] || UNITY=$(command -v unity-editor)
mkdir -p /ci/out
echo "== unity $("$UNITY" -version 2>&1 | head -1)"
LC=$(find /opt/unity -name Unity.Licensing.Client -type f 2>/dev/null | head -1)
if [ -n "${LC:-}" ] && [ -n "${UNITY_EMAIL:-}" ]; then
  timeout 240 "$LC" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" >/ci/out/activate.log 2>&1
  echo "activation exit=$?"
fi
echo "== templates"; ls /opt/unity/Editor/Data/Resources/PackageManager/ProjectTemplates 2>&1 | head
TPL=$(ls /opt/unity/Editor/Data/Resources/PackageManager/ProjectTemplates/com.unity.template.universal-3d-*.tgz 2>/dev/null | head -1)
echo "== create project (template=${TPL:-none})"
if [ -n "${TPL:-}" ]; then
  "$UNITY" -batchmode -nographics -quit -createProject /ci/proj -cloneFromTemplate "$TPL" -logFile /ci/out/create.log; echo "create exit=$?"
else
  "$UNITY" -batchmode -nographics -quit -createProject /ci/proj -logFile /ci/out/create.log; echo "create exit=$?"
fi
mkdir -p /ci/proj/Assets/Editor && cp /ci/looksrc/AddUrp.cs /ci/proj/Assets/Editor/AddUrp.cs
grep -a 'render-pipelines' /ci/proj/Packages/manifest.json || true
if ! grep -qa 'render-pipelines.universal' /ci/proj/Packages/manifest.json; then
echo "== add urp (package only, no urp code in project yet)"
"$UNITY" -batchmode -nographics -quit -projectPath /ci/proj -executeMethod AddUrp.Run -logFile /ci/out/addurp.log; echo "addurp exit=$?"
grep -aE 'ADDURP|error CS' /ci/out/addurp.log | head -6
grep -a 'render-pipelines' /ci/proj/Packages/manifest.json || echo "URP NOT IN MANIFEST"
fi
ls /ci/proj/Assets 2>&1 | head
mkdir -p /ci/proj/Assets/Look/Runtime /ci/proj/Assets/Look/Editor
cp /ci/looksrc/LookAssets.cs /ci/looksrc/LookSwap.cs /ci/looksrc/LookCapture.cs /ci/proj/Assets/Look/Runtime/
cp /ci/looksrc/LookSetup.cs /ci/looksrc/LookRender.cs /ci/looksrc/LookBuild.cs /ci/proj/Assets/Look/Editor/
echo "== playback engines"; ls /opt/unity/Editor/Data/PlaybackEngines
if [ "${SKIP_PLAYER:-0}" != "1" ] && [ -d /opt/unity/Editor/Data/PlaybackEngines/LinuxStandaloneSupport ]; then
  echo "== build linux player"
  "$UNITY" -batchmode -nographics -quit -projectPath /ci/proj -executeMethod LookBuild.Run -logFile /ci/out/build.log
  echo "build exit=$?"; grep -a 'LOOKDEV build' /ci/out/build.log
  ls -l /ci/proj/Build 2>&1 | head -5
  if [ -x /ci/proj/Build/look.x86_64 ]; then
    echo "== run player"
    timeout 1500 xvfb-run -a -s "-screen 0 1280x720x24" /ci/proj/Build/look.x86_64 \
      -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile /ci/out/player.log
    echo "player exit=$?"
    grep -a 'LOOKDEV' /ci/out/player.log | head -20
    ls -l /ci/out/shots
  fi
fi
echo "== look setup pass"
xvfb-run -a -s "-screen 0 1280x720x24" "$UNITY" -batchmode -force-glcore -quit -projectPath /ci/proj \
  -executeMethod LookRender.Run -logFile /ci/out/setup.log; echo "setup exit=$?"
grep -aE 'LOOKDEV' /ci/out/setup.log | head -20
echo "== look render pass"
timeout 900 xvfb-run -a -s "-screen 0 1280x720x24" "$UNITY" -batchmode -force-glcore -projectPath /ci/proj \
  -executeMethod LookRender.Run -logFile /ci/out/render.log; echo "render exit=$?"
grep -aE 'LOOKDEV|error CS|Exception|Fatal|Aborting' /ci/out/render.log | head -40
ls -l /ci/out/shots 2>&1
