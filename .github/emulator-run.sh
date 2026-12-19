#!/usr/bin/env bash
# Runs inside the Android emulator that reactivecircus/android-emulator-runner has already booted.
# Kept as a real file because that action executes every line of its inline `script:` separately
# with sh -c, which breaks multi-line bash.
#
# Env: WAIT_SECONDS (default 75), TAPS (default true)
set -uo pipefail

WAIT="${WAIT_SECONDS:-75}"
TAPS="${TAPS:-true}"
mkdir -p out

echo "--- emulator ---"
adb devices
echo "sdk: $(adb shell getprop ro.build.version.sdk | tr -d '\r')"
echo "release: $(adb shell getprop ro.build.version.release | tr -d '\r')"
echo "abi: $(adb shell getprop ro.product.cpu.abi | tr -d '\r')"
adb shell wm size | tr -d '\r' | tee out/wm-size.txt

echo "--- install ---"
adb shell pm list packages -3 | tr -d '\r' | sort > /tmp/before.txt
if ! adb install -r -g app.apk > out/install.txt 2>&1; then
  echo "INSTALL FAILED"
  cat out/install.txt
  echo "install failed" > out/verdict.txt
  exit 1
fi
cat out/install.txt
adb shell pm list packages -3 | tr -d '\r' | sort > /tmp/after.txt

pkg=$(comm -13 /tmp/before.txt /tmp/after.txt | sed 's/^package://' | head -1)
if [ -z "$pkg" ]; then
  aapt2=$(ls "${ANDROID_SDK_ROOT:-$ANDROID_HOME}"/build-tools/*/aapt2 2>/dev/null | head -1)
  if [ -n "$aapt2" ]; then
    pkg=$("$aapt2" dump badging app.apk 2>/dev/null | sed -n "1s/.*package: name='\([^']*\)'.*/\1/p")
  fi
fi
if [ -z "$pkg" ]; then
  echo "COULD NOT DETERMINE THE PACKAGE NAME"
  echo "package unknown" > out/verdict.txt
  exit 1
fi
echo "package: $pkg"

act=$(adb shell cmd package resolve-activity --brief "$pkg" | tr -d '\r' | tail -1)
case "$act" in
  */*) ;;
  *) act=$(adb shell cmd package resolve-activity --brief -c android.intent.category.LAUNCHER "$pkg" | tr -d '\r' | tail -1) ;;
esac
echo "activity: $act"

echo "--- launch ---"
adb logcat -c || true
adb shell am start -W -n "$act" > out/am-start.txt 2>&1 || true
cat out/am-start.txt
echo "waiting ${WAIT}s"
sleep "$WAIT"

echo "--- evidence ---"
adb exec-out screencap -p > out/01-after-launch.png
adb shell dumpsys activity activities > out/activity.txt 2>&1 || true
adb shell ps -A > out/ps.txt 2>&1 || true
adb logcat -d -v time > out/logcat-full.txt 2>&1 || true
adb logcat -b crash -d -v time > out/logcat-crash.txt 2>&1 || true
grep -aE 'AndroidRuntime|FATAL|SIGSEGV|signal 11|Unity|libc  |ANR in|Force finishing' \
  out/logcat-full.txt > out/logcat-interesting.txt || true

if [ "$TAPS" = "true" ]; then
  echo "--- taps ---"
  size=$(adb shell wm size | tr -d '\r' | grep -oE '[0-9]+x[0-9]+' | tail -1)
  w=${size%x*}
  h=${size#*x}
  cx=$((w / 2))
  echo "screen ${w}x${h}, tapping at x=${cx}"
  adb shell input tap "$cx" $((h * 3 / 4)) || true
  sleep 3
  adb shell input swipe $((w * 3 / 4)) $((h / 2)) $((w / 4)) $((h / 2)) 300 || true
  sleep 3
  adb shell input tap "$cx" $((h / 2)) || true
  sleep 8
  adb exec-out screencap -p > out/02-after-taps.png
  adb logcat -d -v time > out/logcat-full.txt 2>&1 || true
  grep -aE 'AndroidRuntime|FATAL|SIGSEGV|signal 11|Unity|libc  |ANR in|Force finishing' \
    out/logcat-full.txt > out/logcat-interesting.txt || true
fi

echo "--- verdict ---"
pid=$(adb shell pidof "$pkg" | tr -d '\r' | awk '{print $1}')
if [ -z "$pid" ]; then
  pid=$(adb shell ps -A | tr -d '\r' | awk -v p="$pkg" 'index($0, p) {print $2; exit}')
fi
alive=no
[ -n "$pid" ] && alive=yes
fatal=no
if grep -aqE 'FATAL EXCEPTION|AndroidRuntime: FATAL|FATAL: main|SIGSEGV' out/logcat-full.txt; then
  fatal=yes
fi
{
  echo "apk: ${APK_URL:-unknown}"
  echo "package: $pkg"
  echo "activity: $act"
  echo "process alive after ${WAIT}s: $alive (pid=${pid:-none})"
  echo "fatal in logcat: $fatal"
} | tee out/verdict.txt

grep -aE 'ResumedActivity|mResumedActivity' out/activity.txt | head -3 || true

if [ "$alive" != "yes" ]; then
  echo "APP PROCESS IS NOT ALIVE - the app did not stay running"
  exit 1
fi
if [ "$fatal" = "yes" ]; then
  echo "FATAL EXCEPTION IN LOGCAT"
  grep -aE -A 25 'FATAL EXCEPTION|AndroidRuntime: FATAL' out/logcat-full.txt | head -60
  exit 1
fi
echo "APP STAYED UP WITH NO FATAL EXCEPTION"
