#!/usr/bin/env bash
set -uo pipefail
mkdir -p out
PKG=com.sosta.noor
ACT=com.sosta.noor/.MainActivity

echo "== device"; adb shell getprop ro.build.version.release; adb shell getprop ro.build.version.sdk
adb shell settings put secure accessibility_enabled 1
# لا حوارات ANR/crash فوق التطبيق: بتمنع أي تفاعل وتلبس الصور.
adb shell settings put global hide_error_dialogs 1
adb shell settings put global anr_show_background 0
adb shell settings put global window_animation_scale 0.0 || true

echo "== install"; adb install -r -d app.apk 2>&1 | tee out/install.log
adb shell pm list packages | grep -c "$PKG" | tee -a out/install.log

echo "== launch"; adb logcat -c
adb shell am start -W -n "$ACT" 2>&1 | tee out/launch.txt
sleep 12

echo "== steps: $STEPS"
python3 .github/noor-nav.py "$STEPS" 2>&1 | tee out/nav-log.txt

echo "== tail state"
adb shell pidof "$PKG" | tee out/pid.txt
adb logcat -d -b crash | tail -40 > out/crash.txt || true
adb logcat -d | grep -iE "flutter|noor|exception|fatal" | tail -60 > out/logcat-interesting.txt || true
if grep -qi "exception\|fatal" out/crash.txt; then
  echo "VERDICT: crash lines present, see crash.txt" | tee out/verdict.txt
else
  echo "VERDICT: ran the step list without a crash (see nav-log.txt and screenshots)" | tee out/verdict.txt
fi
