#!/bin/bash
# Hazır APK-nı Android emulatorunda açır (GitHub runner, KVM + SwiftShader): menyu -> tək oyun -> bir neçə dəqiqə oyun, arxa fon/qayıdış.
# ARM64 kod Google-un x86_64 image-indəki tərcüməçi ilə işləyir, ona görə FPS göstərici deyil - yoxlanan: açılış, çökmə, yaddaş, ekran.
# İstifadə: emulator.sh <apk> <nəticə qovluğu>;  parametrlər ci/emulator.trigger-də (api, w, h, play)
set -u
APK=$1; OUT=$2; mkdir -p "$OUT"
get() { grep -oP "^$1=\K\S+" ci/emulator.trigger 2>/dev/null | tail -1; }
API=$(get api); API=${API:-34}; W=$(get w); W=${W:-1600}; H=$(get h); H=${H:-720}; PLAY=$(get play); PLAY=${PLAY:-240}
TAG=$(get image); TAG=${TAG:-google_apis}
GPU=$(get gpu); GPU=${GPU:-swiftshader_indirect}
RAM=$(get ram); RAM=${RAM:-6144}
MAP=$(get map); RESUME=$(get resume)                                # map=may28: ikinci xəritə; resume=1: bağla-aç, saxlanmış oyundan davam
TIER=$(get tier)                                                    # 0-3: keyfiyyət əl ilə (boşdursa oyunun öz seçimi)
PKG=com.azeribaijanquarantine.game
export ANDROID_HOME=${ANDROID_HOME:-/usr/local/lib/android/sdk}; export ANDROID_SDK_ROOT=$ANDROID_HOME ANDROID_AVD_HOME=/tmp/avd
mkdir -p $ANDROID_AVD_HOME
SM=$ANDROID_HOME/cmdline-tools/latest/bin; IMG="system-images;android-$API;$TAG;x86_64"
echo "== SDK: $IMG"
yes 2>/dev/null | $SM/sdkmanager --install emulator platform-tools "$IMG" > "$OUT/sdk.txt" 2>&1; tail -2 "$OUT/sdk.txt"
export PATH=$ANDROID_HOME/platform-tools:$ANDROID_HOME/emulator:$PATH
echo no | $SM/avdmanager create avd -f -n t -k "$IMG" > "$OUT/avd.txt" 2>&1; tail -2 "$OUT/avd.txt"
C=$ANDROID_AVD_HOME/t.avd/config.ini
sed -i -E '/^(hw\.lcd\.|hw\.ramSize|disk\.dataPartition|hw\.gpu\.|vm\.heapSize|hw\.keyboard|skin\.|showDeviceFrame)/d' "$C"
cat >> "$C" <<I
hw.lcd.width=$H
hw.lcd.height=$W
hw.lcd.density=280
hw.ramSize=$RAM
disk.dataPartition.size=9G
hw.gpu.enabled=yes
hw.gpu.mode=$GPU
vm.heapSize=576
hw.keyboard=yes
I
echo "== emulator ($GPU)"; emulator -help-gpu 2>/dev/null | head -40
emulator -avd t -no-window -gpu $GPU -no-snapshot -no-audio -no-boot-anim -memory $RAM -cores 4 -no-metrics > "$OUT/emulator.txt" 2>&1 &
EMU=$!
timeout 420 adb wait-for-device shell 'while [ "$(getprop sys.boot_completed)" != "1" ]; do sleep 2; done' || { echo "::error::emulator açılmadı"; tail -30 "$OUT/emulator.txt"; exit 1; }
echo "ABI: $(adb shell getprop ro.product.cpu.abilist)   Android $(adb shell getprop ro.build.version.release)"
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell settings put global hide_error_dialogs 1
adb shell settings put system screen_off_timeout 1800000
adb shell svc power stayon true
adb shell wm dismiss-keyguard
adb logcat -G 16M
echo "== emulator surəti (SEVL/WFE -> NOP, yenidən imza)"
BT=$(ls -d $ANDROID_HOME/build-tools/* | sort -V | tail -1); R=$PWD
rm -rf /tmp/px && mkdir -p /tmp/px && cp "$APK" /tmp/px/a.apk && (cd /tmp/px && unzip -q a.apk 'lib/arm64-v8a/*.so' && python3 "$R/tools/ci/emu_patch.py" lib/arm64-v8a/*.so && zip -q -1 a.apk lib/arm64-v8a/*.so)
"$BT/zipalign" -f -p 4 /tmp/px/a.apk /tmp/px/b.apk && rm -f /tmp/px/a.apk
[ -f /tmp/emu.jks ] || keytool -genkeypair -keystore /tmp/emu.jks -storepass android -keypass android -alias emu -keyalg RSA -keysize 2048 -validity 1000 -dname CN=emu >/dev/null 2>&1
"$BT/apksigner" sign --ks /tmp/emu.jks --ks-pass pass:android /tmp/px/b.apk && APK=/tmp/px/b.apk || echo "::warning::imza alınmadı"
echo "== quraşdırma"
timeout 900 adb install -g --no-streaming "$APK" || { echo "::error::APK qurulmadı"; exit 1; }
if [ -n "$TIER" ]; then                                             # userdebug image: PlayerPrefs birbaşa yazılır
  adb root >/dev/null; sleep 3; adb wait-for-device
  D=/data/data/$PKG; U=$(adb shell stat -c %u $D | tr -d '\r'); P=$D/shared_prefs/$PKG.v2.playerprefs.xml
  printf '<?xml version="1.0" encoding="utf-8" standalone="yes" ?>\n<map>\n    <int name="bq_quality_mode" value="1" />\n    <int name="bq_quality_level" value="%s" />\n</map>\n' "$TIER" > /tmp/prefs.xml
  adb push /tmp/prefs.xml /data/local/tmp/prefs.xml >/dev/null
  adb shell "mkdir -p $D/shared_prefs && cp /data/local/tmp/prefs.xml $P && chown -R $U:$U $D/shared_prefs && chmod 771 $D/shared_prefs && chmod 660 $P && restorecon -R $D/shared_prefs"; adb shell ls -la $D/shared_prefs
fi
adb logcat -c; adb logcat -v time > "$OUT/logcat_full.txt" 2>/dev/null &
LC=$!
T0=$(date +%s)
el() { echo $(( $(date +%s) - T0 )); }
shot() { adb exec-out screencap -p > "$OUT/$1.png" 2>/dev/null; echo "[$(el) s] kadr $1 ($(stat -c %s "$OUT/$1.png") bayt), pid $(adb shell pidof $PKG)"; }
tap() { adb shell input tap "$1" "$2"; echo "[$(el) s] toxunuş $1,$2"; }
u() { echo $(( $1 * H / 1080 )); }                                    # menyu vahidi (hündürlük 1080)
alive() { [ -n "$(adb shell pidof $PKG)" ]; }
mem() {
  adb shell dumpsys meminfo $PKG | grep -E "TOTAL PSS" | sed "s/^/[$1] /" | tee -a "$OUT/mem.txt"
  adb root >/dev/null 2>&1; sleep 2; adb wait-for-device
  adb shell "cat /proc/\$(pidof $PKG)/smaps" > /tmp/smaps.txt 2>/dev/null; python3 tools/ci/smaps.py /tmp/smaps.txt "$1" | tee -a "$OUT/mem.txt"
  adb shell cat /proc/meminfo | grep -E "MemTotal|MemAvailable|SwapFree|SwapTotal" | tr '\n' ' '; echo
}
ACT=$(adb shell cmd package resolve-activity --brief $PKG | tail -1 | tr -d '\r')
echo "== açılış: $ACT"
adb shell am start -W -n "$ACT" | tr '\n' ' '; echo
# menyu görünənə qədər: Unity logunda "[BQ" və ya 150 s
for i in 1 2 3; do sleep 15; shot "a_$i"; alive || break; done
if ! alive; then echo "::error::oyun açılışda dayandı"; else
  mem menyu
  tap "$(u 446)" "$(u 370)"; sleep 12; shot b_solo
  if [ "$MAP" = "may28" ]; then tap "$(u 849)" "$(u 374)"; sleep 8; shot b_may28; fi
  tap "$(u 391)" "$(u 867)"
  N=$((PLAY / 20))
  for i in $(seq 1 $N); do sleep 20; shot "c_$(printf %02d $i)"; alive || break
    # joystik ilə irəli (sol tərəf), sonra atəş (sağ aşağı)
    adb shell input swipe $((W * 14 / 100)) $((H * 72 / 100)) $((W * 14 / 100)) $((H * 50 / 100)) 1500
    [ $((i % 3)) = 0 ] && adb shell input swipe $((W * 60 / 100)) $((H * 45 / 100)) $((W * 72 / 100)) $((H * 45 / 100)) 400
  done
  alive && mem oyun
  [ "$(get memsample)" = "1" ] && alive && python3 tools/ci/memsample.py /tmp/smaps.txt "$(adb shell pidof $PKG | tr -d '\r')" "$OUT" | tee -a "$OUT/mem.txt"
  echo "== arxa fon və qayıdış"; adb shell input keyevent HOME; sleep 6; shot d_home
  adb shell am start -W -n "$ACT" | grep -E "Status|LaunchState" ; sleep 15; shot e_back
  echo "== Geri düyməsi"; adb shell input keyevent BACK; sleep 10; shot f_pause
  if [ "$RESUME" = "1" ]; then
    echo "== bağla-aç, saxlanmış oyundan davam"; adb shell am force-stop $PKG; sleep 3
    adb shell am start -W -n "$ACT" | grep -E "Status|LaunchState"; sleep 45; shot g_menu
    tap "$(u 446)" "$(u 370)"; sleep 12; shot g_solo; tap "$(u 391)" "$(u 867)"
    for i in 1 2 3 4 5 6 7 8 9; do sleep 20; alive || break; done; shot g_resumed; sleep 25; shot g_resumed2
  fi
fi
alive && echo "NƏTİCƏ: oyun işləyir" || echo "NƏTİCƏ: OYUN DAYANIB"
sleep 2; kill $LC 2>/dev/null
grep -E " (V|D|I|W|E|F)/(Unity|CRASH|AndroidRuntime|DEBUG|libc|ActivityManager|ActivityTaskManager|lowmemorykiller|GameActivity|art)|FATAL|ANR|bakuquarantine|$PKG" "$OUT/logcat_full.txt" | head -c 3000000 > "$OUT/logcat.txt"
grep -c "" "$OUT/logcat.txt"; rm -f "$OUT/logcat_full.txt"
adb emu kill >/dev/null 2>&1; wait $EMU 2>/dev/null; true
