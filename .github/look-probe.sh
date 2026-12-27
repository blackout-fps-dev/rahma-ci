#!/usr/bin/env bash
set -uo pipefail
UNITY=${UNITY_BIN:-/opt/unity/Editor/Unity}
[ -x "$UNITY" ] || UNITY=$(command -v unity-editor)
echo "== unity: $UNITY"; "$UNITY" -version 2>&1 | head -3
echo "== PackageManager dir"; ls /opt/unity/Editor/Data/Resources/PackageManager/ 2>&1
echo "== templates"; find /opt/unity/Editor/Data/Resources/PackageManager -maxdepth 3 -name '*.tgz' 2>/dev/null | head -20
echo "== builtin pkgs count"; ls /opt/unity/Editor/Data/Resources/PackageManager/BuiltInPackages 2>/dev/null | wc -l
echo "== mesa"; ls /usr/lib/x86_64-linux-gnu/ 2>/dev/null | grep -iE 'libGL|libEGL|swrast|llvmpipe|osmesa' | head -12
echo "== tools"; for t in python3 xvfb-run glxinfo; do printf '%s: ' "$t"; command -v $t || echo missing; done
echo "== licensing client"; ls /opt/unity/Editor/Data/Resources/Licensing/Client/ 2>&1 | head
echo "== activate"
LC=$(find /opt/unity -name Unity.Licensing.Client -type f 2>/dev/null | head -1)
if [ -n "${LC:-}" ] && [ -n "${UNITY_EMAIL:-}" ]; then
  timeout 240 "$LC" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" 2>&1 | tail -5
  echo "activation exit=$?"
else
  echo "no credentials in env (UNITY_EMAIL set=${UNITY_EMAIL:+yes})"
fi
echo "== create project"
"$UNITY" -batchmode -nographics -quit -createProject /ci/proj -logFile /ci/out/create.log; echo "createProject exit=$?"
tail -5 /ci/out/create.log 2>/dev/null
echo "== manifest"; cat /ci/proj/Packages/manifest.json 2>/dev/null | head -40
echo "== project settings"; ls /ci/proj/ProjectSettings 2>/dev/null | head
mkdir -p /ci/proj/Assets/Look && cp -a /ci/Assets/Look/. /ci/proj/Assets/Look/ 2>&1
echo "== add urp"
"$UNITY" -batchmode -nographics -quit -projectPath /ci/proj -executeMethod LookProbe.AddUrp -logFile /ci/out/addurp.log; echo "addurp exit=$?"
grep -iE 'LOOKPROBE|render-pipelines|error' /ci/out/addurp.log | tail -15
echo "== manifest after"; grep -iE 'render-pipelines|shadergraph|core' /ci/proj/Packages/manifest.json
echo "== render smoke"
"$UNITY" -batchmode -force-glcore -projectPath /ci/proj -executeMethod LookProbe.Render -logFile /ci/out/render.log; echo "render exit=$?"
grep -iE 'LOOKPROBE|error|shader|glx|opengl|exception' /ci/out/render.log | head -30
ls -l /ci/out/*.png 2>&1
