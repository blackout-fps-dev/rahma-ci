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
echo "== create project"
"$UNITY" -batchmode -nographics -quit -createProject /ci/proj -logFile /ci/out/create.log; echo "create exit=$?"
mkdir -p /ci/proj/Assets/Editor && cp /ci/looksrc/AddUrp.cs /ci/proj/Assets/Editor/AddUrp.cs
echo "== add urp (package only, no urp code in project yet)"
"$UNITY" -batchmode -nographics -quit -projectPath /ci/proj -executeMethod AddUrp.Run -logFile /ci/out/addurp.log; echo "addurp exit=$?"
grep -aE 'ADDURP|error CS' /ci/out/addurp.log | head -6
grep -a 'render-pipelines' /ci/proj/Packages/manifest.json || echo "URP NOT IN MANIFEST"
mkdir -p /ci/proj/Assets/Look && cp /ci/looksrc/LookAssets.cs /ci/looksrc/LookSetup.cs /ci/looksrc/LookRender.cs /ci/looksrc/LookCapture.cs /ci/proj/Assets/Look/
echo "== look setup + render"
timeout 900 xvfb-run -a -s "-screen 0 1280x720x24" "$UNITY" -batchmode -force-glcore -projectPath /ci/proj \
  -executeMethod LookRender.Run -logFile /ci/out/render.log; echo "render exit=$?"
grep -aE 'LOOKDEV|error CS|Exception|Fatal|Aborting' /ci/out/render.log | head -40
ls -l /ci/out/shots 2>&1
