#!/usr/bin/env bash
# runs on the emulator runner, cwd = repository root
set -uo pipefail
mkdir -p out
PKG=${APP_PKG:-com.nilenova.noor}
ACT=${APP_ACT:-com.nilenova.noor/.MainActivity}

echo "== device"; adb shell getprop ro.build.version.release; adb shell getprop ro.build.version.sdk; adb shell wm size
adb shell df -h /data | tail -2

echo "== install"
adb install -r -d app.apk 2>&1 | tee out/install.log
INSTALLED=$(adb shell pm list packages | grep -c "$PKG" || true)
echo "package present after install: $INSTALLED" | tee -a out/install.log
adb shell pm path "$PKG" | tee out/pm-path.txt

if [ "$INSTALLED" -eq 0 ]; then
  echo "VERDICT: INSTALL FAILED - package not present after adb install" | tee out/verdict.txt
  adb exec-out screencap -p > out/first_screen.png || true
  exit 1
fi

adb shell settings put secure navigation_mode 0 || true
adb shell cmd overlay enable com.android.internal.systemui.navbar.threebutton || true

echo "== pre-launch sequence"
if [ -n "${PRE_SEQ:-}" ]; then
  IFS=',' read -ra PRE <<< "$PRE_SEQ"
  for t in "${PRE[@]}"; do
    if [ "${t%%:*}" = "PERM" ]; then
      adb shell pm grant "$APP_PKG" android.permission.ACCESS_FINE_LOCATION >/dev/null 2>&1 || true
      adb shell pm grant "$APP_PKG" android.permission.ACCESS_COARSE_LOCATION >/dev/null 2>&1 || true
      echo "granted location to $APP_PKG" | tee -a out/install.log
    fi
    if [ "${t%%:*}" = "TZ" ]; then
      adb shell setprop persist.sys.timezone "${t#*:}" >/dev/null 2>&1 || true
      echo "timezone set to ${t#*:}" | tee -a out/install.log
    fi
    if [ "${t%%:*}" = "GEO" ]; then
      coords="${t#*:}"; lat="${coords%%/*}"; lon="${coords##*/}"
      adb emu geo fix "$lon" "$lat" >/dev/null 2>&1 || true
      echo "geo fix lon=$lon lat=$lat" | tee -a out/install.log
    fi
  done
  sleep 2
fi

adb shell settings put global hide_error_dialogs 1 >/dev/null 2>&1 || true
echo "== launch"
adb logcat -c
adb shell am start -W -n "$ACT" 2>&1 | tee out/launch.txt
sleep "${WAIT_SECONDS:-30}"

PID=$(adb shell pidof "$PKG" | tr -d '\r')
echo "pid after ${WAIT_SECONDS:-30}s: ${PID:-none}" | tee -a out/launch.txt
adb shell ps -A | grep -i sosta | tee out/process.txt || true

echo "== evidence"
adb exec-out screencap -p > out/first_screen.png
sleep 2
adb exec-out screencap -p > out/second_screen.png

tap() {
  adb shell am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS >/dev/null 2>&1 || true
  adb shell input tap "$1" "$2"
  sleep "${3:-4}"
}

if [ "${RECORD:-no}" = "yes" ]; then
echo "== recording"
adb shell rm -f /sdcard/rec.mp4 >/dev/null 2>&1 || true
adb shell "screenrecord --bit-rate 2500000 --time-limit ${RECORD_SECONDS:-25} /sdcard/rec.mp4" &
RECPID=$!

fi

if [ -n "${UI_SEQ:-}" ]; then
  echo "== ui sequence"
  i=1
  IFS=',' read -ra TAPS <<< "$UI_SEQ"
  for t in "${TAPS[@]}"; do
    if [ "$t" = "SHOT" ]; then
      adb exec-out screencap -p > "out/ui_${i}_shot.png"
      i=$((i+1))
      continue
    fi
    if [ "${t%%:*}" = "WAIT" ]; then
      sleep "${t#*:}"
      adb shell am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS >/dev/null 2>&1 || true
      adb shell settings put global hide_error_dialogs 1 >/dev/null 2>&1 || true
      sleep 1
      adb exec-out screencap -p > "out/ui_${i}_wait.png"
      i=$((i+1))
      continue
    fi
    if [ "${t%%:*}" = "TYPE" ]; then
      adb shell input text "${t#*:}"
      sleep 1
      adb exec-out screencap -p > "out/ui_${i}_type.png"
      i=$((i+1))
      continue
    fi
    if [ "$t" = "SCROLL" ]; then
      adb shell input swipe 400 1900 400 800 350
      sleep 2
      adb exec-out screencap -p > "out/ui_${i}_scroll.png"
      i=$((i+1))
      continue
    fi
    if [ "${t%%:*}" = "PERM" ]; then
      adb shell pm grant "$APP_PKG" android.permission.ACCESS_FINE_LOCATION >/dev/null 2>&1 || true
      adb shell pm grant "$APP_PKG" android.permission.ACCESS_COARSE_LOCATION >/dev/null 2>&1 || true
      sleep 1
      adb exec-out screencap -p > "out/ui_${i}_perm.png"
      i=$((i+1))
      continue
    fi
    if [ "${t%%:*}" = "SWIPE" ]; then
      rest="${t#*:}"
      x1="${rest%%-*}"; rest="${rest#*-}"
      y1="${rest%%-*}"; rest="${rest#*-}"
      x2="${rest%%-*}"; y2="${rest##*-}"
      adb shell input swipe "$x1" "$y1" "$x2" "$y2" 300
      sleep 2
      adb exec-out screencap -p > "out/ui_${i}_swipe.png"
      i=$((i+1))
      continue
    fi
    if [ "${t%%:*}" = "GEO" ]; then
      coords="${t#*:}"
      lat="${coords%%/*}"
      lon="${coords##*/}"
      # geo fix takes longitude first, then latitude
      adb emu geo fix "$lon" "$lat" >/dev/null 2>&1 || true
      sleep 2
      adb exec-out screencap -p > "out/ui_${i}_geo.png"
      i=$((i+1))
      continue
    fi
    if [ "$t" = "BACK" ]; then
      adb shell input keyevent 4
      sleep 3
      adb exec-out screencap -p > "out/ui_${i}_back.png"
      i=$((i+1))
      continue
    fi
    tap "${t%%:*}" "${t##*:}" 4
    safe=${t//:/_}
    adb exec-out screencap -p > "out/ui_${i}_tap_${safe}.png"
    i=$((i+1))
  done
fi


if [ "${RECORD:-no}" = "yes" ]; then
  echo "== stop recording"
  adb shell pkill -INT screenrecord >/dev/null 2>&1 || true
  sleep 3
  wait "$RECPID" 2>/dev/null || true
  adb pull /sdcard/rec.mp4 out/recording.mp4 2>&1 | tail -1
  ls -l out/recording.mp4 2>/dev/null || echo "no recording pulled"
fi

# UI_ROWS: comma separated y values of drawer rows; each is opened, captured, closed.
if [ -n "${UI_ROWS:-}" ]; then
  echo "== drawer rows"
  j=1
  IFS=',' read -ra ROWS <<< "$UI_ROWS"
  for y in "${ROWS[@]}"; do
    adb shell am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS >/dev/null 2>&1 || true
    adb shell input swipe 5 800 600 800 350
    sleep 3
    RY="${y%%|*}"
    adb shell input tap 445 "$RY"
    sleep 6
    adb exec-out screencap -p > "out/row_${j}_${RY}.png"
    if [ "$y" != "$RY" ]; then
      FOLLOW="${y#*|}"
      IFS='+' read -ra EXTRA <<< "$FOLLOW"
      k=1
      for e in "${EXTRA[@]}"; do
        [ -z "$e" ] && continue
        adb shell am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS >/dev/null 2>&1 || true
        adb shell input tap "${e%%:*}" "${e##*:}"
        sleep 5
        adb exec-out screencap -p > "out/row_${j}_step_${k}.png"
        k=$((k+1))
      done
    fi
    adb shell input keyevent 4
    sleep 2
    j=$((j+1))
  done
fi

if [ "${UI_DRAWER:-}" = "yes" ]; then
  adb shell input swipe 5 800 600 800 350
  sleep 3
  adb exec-out screencap -p > out/ui_drawer.png
fi

adb logcat -d > out/logcat-full.txt
adb logcat -d | grep -iE "fatal|exception|sosta|noor|flutter|AndroidRuntime" | tail -80 > out/logcat-interesting.txt || true
adb logcat -d -b crash | tail -60 > out/crash.txt || true

if [ -n "${PID:-}" ]; then
  echo "VERDICT: INSTALL OK, APP RUNNING (pid $PID) after ${WAIT_SECONDS:-30}s" | tee out/verdict.txt
else
  echo "VERDICT: INSTALLED BUT PROCESS DIED before ${WAIT_SECONDS:-30}s - see crash.txt" | tee out/verdict.txt
fi
