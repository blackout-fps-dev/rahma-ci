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

echo "--- silence system overlays ---"
# the fullscreen education popup and the crash/ANR dialogs of other processes would sit on top of
# the game and ruin the screenshot; our own crashes are caught from logcat and the process check.
adb shell settings put secure immersive_mode_confirmations confirmed || true
adb shell settings put global hide_error_dialogs 1 || true
adb shell settings put global window_animation_scale 0 || true
adb shell settings put global transition_animation_scale 0 || true
adb shell settings put global animator_duration_scale 0 || true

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

# The game is locked to landscape. On a real phone it is held that way when it starts; the emulator
# boots in portrait, and rotating the display in the middle of the activity being created made
# Android destroy it before Unity had drawn anything (run 9: resume then destroy within 20 ms).
# So put the display in landscape first, then launch.
adb shell settings put system accelerometer_rotation 0 || true
adb shell settings put system user_rotation 1 || true
sleep 3
echo "rotation now: $(adb shell settings get system user_rotation | tr -d '\r')"

echo "--- launch ---"
adb logcat -c || true
adb shell am start -W -n "$act" > out/am-start.txt 2>&1 || true
cat out/am-start.txt
echo "waiting ${WAIT}s"
sleep "$WAIT"

echo "--- evidence ---"
adb exec-out screencap -p > out/01-after-launch.png
# the game runs in landscape, so the framebuffer size is not wm size; take it from the png itself
shot_size=$(python3 -c "
import struct
d = open('out/01-after-launch.png','rb').read(33)
print(struct.unpack('>I', d[16:20])[0], struct.unpack('>I', d[20:24])[0])
" 2>/dev/null || echo "0 0")
fw=${shot_size% *}
fh=${shot_size#* }
echo "framebuffer: ${fw}x${fh}" | tee out/framebuffer.txt
echo "focused window: $(adb shell dumpsys window 2>/dev/null | grep -m1 -E 'mCurrentFocus' | tr -d '\r')" | tee out/focus.txt
adb shell dumpsys activity activities > out/activity.txt 2>&1 || true
adb shell ps -A > out/ps.txt 2>&1 || true
adb logcat -d -v time > out/logcat-full.txt 2>&1 || true
adb logcat -b crash -d -v time > out/logcat-crash.txt 2>&1 || true
grep -aE 'AndroidRuntime|FATAL|SIGSEGV|signal 11|Unity|libc  |ANR in|Force finishing' \
  out/logcat-full.txt > out/logcat-interesting.txt || true

if [ "$TAPS" = "true" ]; then
  echo "--- taps ---"
  w=${fw:-1080}
  h=${fh:-2340}
  if [ "$w" -lt "$h" ]; then
    size=$(adb shell wm size | tr -d '\r' | grep -oE '[0-9]+x[0-9]+' | tail -1)
    w=${size%x*}
    h=${size#*x}
  fi
  # fraction of the framebuffer, default the "start" button of the RAHMA menu; override per run
  TAP="${TAP_XY:-0.72,0.35}"
  tx=$(awk -v a="$w" -v f="${TAP%,*}" 'BEGIN{printf "%d", a*f}')
  ty=$(awk -v a="$h" -v f="${TAP#*,}" 'BEGIN{printf "%d", a*f}')
  echo "framebuffer ${w}x${h}, tapping ${tx},${ty} (fraction ${TAP})"
  adb shell input tap "$tx" "$ty" || true
  sleep 15
  adb exec-out screencap -p > out/02-after-start-tap.png
  # a couple of ordinary in-game touches, to see whether a frame survives input
  adb shell input swipe $((w * 3 / 4)) $((h / 2)) $((w / 4)) $((h / 2)) 300 || true
  sleep 4
  adb shell input tap $((w / 2)) $((h * 3 / 4)) || true
  sleep 6
  adb exec-out screencap -p > out/03-after-taps.png
  adb logcat -d -v time > out/logcat-full.txt 2>&1 || true
  grep -aE 'AndroidRuntime|FATAL|SIGSEGV|signal 11|Unity|libc  |ANR in|Force finishing' \
    out/logcat-full.txt > out/logcat-interesting.txt || true
fi

echo "--- pick up and put down, from the apk itself ---"
# the holding hand is built on a key press and destroyed on release, so the only way to see it in a
# frame from this apk is to press the keys here and take a picture after each one.
for spec in "KEYCODE_1:04-hold-key" "KEYCODE_2:05-hold-paper" "KEYCODE_3:06-hold-torch" "KEYCODE_0:07-released"; do
  key="${spec%%:*}"
  name="${spec#*:}"
  # the first key press of the run was swallowed once (the window was still taking focus), so each
  # key is pressed twice; holding the same item again just re-holds it, so a repeat is harmless
  adb shell input keyevent "$key" || true
  sleep 1
  adb shell input keyevent "$key" || true
  sleep 3
  adb exec-out screencap -p > "out/${name}.png" || true
  echo "took out/${name}.png after $key"
done

echo "--- anything the app wrote on the device ---"
adb shell ls -l /sdcard/Download/ 2>/dev/null | tr -d '\r' | tee out/downloads-dir.txt || true
for f in /sdcard/Download/rahma-diag.txt /sdcard/Download/*.txt; do
  adb pull "$f" out/ 2>/dev/null && echo "pulled $f" || true
done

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
frames=$(adb shell dumpsys gfxinfo "$pkg" 2>/dev/null | tr -d '\r' | grep -m1 -i 'Total frames rendered' || true)
{
  echo "apk: ${APK_URL:-unknown}"
  echo "package: $pkg"
  echo "activity: $act"
  echo "process alive after ${WAIT}s: $alive (pid=${pid:-none})"
  echo "fatal in logcat: $fatal"
  echo "frames: ${frames:-unknown}"
  echo "last unity lines:"
  grep -a 'Unity' out/logcat-full.txt | tail -8 | sed 's/^/  /' || true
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
