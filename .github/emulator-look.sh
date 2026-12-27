#!/usr/bin/env bash
set +e
APK=$(find dl -name '*.apk' | head -1)
echo "apk=$APK"; ls -l "$APK"
adb devices
adb wait-for-device
installed=no
for i in $(seq 1 40); do
  if adb install -r "$APK"; then installed=yes; echo "installed on try $i"; break; fi
  sleep 5
done
echo "installed=$installed"
adb shell pm list packages | grep -a look
adb shell wm size 1280x720
adb shell settings put system accelerometer_rotation 0
adb shell settings put system user_rotation 1
for i in $(seq 1 10); do
  adb shell monkey -p com.sostawy.looksandbox -c android.intent.category.LAUNCHER 1 && break
  sleep 5
done
sleep 60
mkdir -p out
adb shell screencap -p /sdcard/before.png; adb pull /sdcard/before.png out/before.png
adb shell input tap 640 360
sleep 8
adb shell screencap -p /sdcard/after.png; adb pull /sdcard/after.png out/after.png
adb logcat -d | grep -a LOOKDEV > out/logcat.txt
adb logcat -d | tail -300 > out/logcat-tail.txt
tail -20 out/logcat.txt
