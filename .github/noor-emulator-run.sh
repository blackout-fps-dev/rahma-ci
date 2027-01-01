#!/usr/bin/env bash
# runs on the emulator runner, cwd = repository root
set -uo pipefail
mkdir -p out
PKG=com.sosta.noor
ACT=com.sosta.noor/.MainActivity

echo "== device"; adb shell getprop ro.build.version.release; adb shell getprop ro.build.version.sdk; adb shell getprop ro.product.cpu.abi
adb shell df -h /data | tail -2

echo "== install"
adb install -r -d app.apk 2>&1 | tee out/install.log
INSTALLED=$(adb shell pm list packages | grep -c "$PKG" || true)
echo "package present after install: $INSTALLED" | tee -a out/install.log
adb shell pm path "$PKG" | tee out/pm-path.txt

if [ "$INSTALLED" -eq 0 ]; then
  echo "VERDICT: INSTALL FAILED - package not present after adb install" | tee out/verdict.txt
  adb shell dumpsys package installer 2>/dev/null | tail -40 > out/installer.txt || true
  adb exec-out screencap -p > out/first_screen.png || true
  exit 1
fi

echo "== launch"
adb logcat -c
adb shell am start -W -n "$ACT" 2>&1 | tee out/launch.txt
sleep "${WAIT_SECONDS:-30}"

PID=$(adb shell pidof "$PKG" | tr -d '\r')
echo "pid after ${WAIT_SECONDS:-30}s: ${PID:-none}" | tee -a out/launch.txt
adb shell ps -A | grep -i sosta | tee out/process.txt || true
adb shell dumpsys activity activities | grep -iE "mResumedActivity|topResumedActivity|sosta" | head -10 | tee out/activity.txt || true

echo "== evidence"
adb exec-out screencap -p > out/first_screen.png
sleep 2
adb exec-out screencap -p > out/second_screen.png

echo "== ui walk (drawer + new screens)"
# افتح الدرج بسحب من الحد الشمال
adb shell input swipe 8 1100 700 1100 300
sleep 3
adb exec-out screencap -p > out/ui_01_drawer.png
if [ -n "${UI_TAPS:-}" ]; then
  i=2
  for y in $UI_TAPS; do
    adb shell input tap 300 "$y"
    sleep 4
    adb exec-out screencap -p > "out/ui_0${i}_tap_${y}.png"
    i=$((i+1))
    adb shell input keyevent 4
    sleep 1
    adb shell input swipe 8 1100 700 1100 300
    sleep 2
  done
fi

adb logcat -d > out/logcat-full.txt
adb logcat -d | grep -iE "fatal|exception|sosta|noor|flutter|AndroidRuntime" | tail -80 > out/logcat-interesting.txt || true
adb logcat -d -b crash | tail -60 > out/crash.txt || true

if [ -n "${PID:-}" ]; then
  echo "VERDICT: INSTALL OK, APP RUNNING (pid $PID) after ${WAIT_SECONDS:-30}s" | tee out/verdict.txt
else
  echo "VERDICT: INSTALLED BUT PROCESS DIED before ${WAIT_SECONDS:-30}s - see crash.txt" | tee out/verdict.txt
fi
