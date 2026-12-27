#!/usr/bin/env bash
set -uo pipefail
UNITY=${UNITY_BIN:-/opt/unity/Editor/Unity}
[ -x "$UNITY" ] || UNITY=$(command -v unity-editor)
mkdir -p /ci/out
echo "== unity $( "$UNITY" -version 2>&1 | head -1 )"
LC=$(find /opt/unity -name Unity.Licensing.Client -type f 2>/dev/null | head -1)
if [ -n "${LC:-}" ] && [ -n "${UNITY_EMAIL:-}" ]; then
  timeout 240 "$LC" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" >/ci/out/activate.log 2>&1
  echo "activation exit=$? $(grep -aiE 'success|entitlement' /ci/out/activate.log | tail -1)"
fi
echo "== create project"
"$UNITY" -batchmode -nographics -quit -createProject /ci/proj -logFile /ci/out/create.log; echo "create exit=$?"
mkdir -p /ci/proj/Assets/Look && cp -a /ci/Assets/Look/. /ci/proj/Assets/Look/
echo "== add urp"
"$UNITY" -batchmode -nographics -quit -projectPath /ci/proj -executeMethod LookProbe.AddUrp -logFile /ci/out/addurp.log; echo "addurp exit=$?"
grep -aE 'LOOKPROBE|error CS' /ci/out/addurp.log | head -10
grep -aE 'render-pipelines' /ci/proj/Packages/manifest.json
echo "== look setup + render"
xvfb-run -a -s "-screen 0 1280x720x24" "$UNITY" -batchmode -force-glcore -projectPath /ci/proj \
  -executeMethod LookRender.Run -logFile /ci/out/render.log; echo "render exit=$?"
grep -aE 'LOOKDEV|error CS|Exception|shader.*error|Fatal' /ci/out/render.log | head -60
ls -l /ci/out/shots 2>&1
