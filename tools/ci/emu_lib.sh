# Emulator skriptlərinin ortaq hissəsi (emulator.sh, emu_coop.sh). Aktiv cihaz: ANDROID_SERIAL.
get() { grep -oP "^$1=\K\S+" ci/emulator.trigger 2>/dev/null | tail -1; }
API=$(get api); API=${API:-34}; W=$(get w); W=${W:-1600}; H=$(get h); H=${H:-720}; PLAY=$(get play); PLAY=${PLAY:-240}
TAG=$(get image); TAG=${TAG:-google_apis}
GPU=$(get gpu); GPU=${GPU:-swangle}
RAM=$(get ram); RAM=${RAM:-6144}
TIER=$(get tier)                                                    # 0-3: keyfiyyət əl ilə (boşdursa oyunun öz seçimi)
PKG=com.azeribaijanquarantine.game
export ANDROID_HOME=${ANDROID_HOME:-/usr/local/lib/android/sdk}; export ANDROID_SDK_ROOT=$ANDROID_HOME ANDROID_AVD_HOME=/tmp/avd
mkdir -p $ANDROID_AVD_HOME
SM=$ANDROID_HOME/cmdline-tools/latest/bin; IMG="system-images;android-$API;$TAG;x86_64"
T0=$(date +%s)

sdk() {
  echo "== SDK: $IMG"
  yes 2>/dev/null | $SM/sdkmanager --install emulator platform-tools "$IMG" > "$OUT/sdk.txt" 2>&1; tr '\r' '\n' < "$OUT/sdk.txt" | grep -v '^\[' | tail -2; rm -f "$OUT/sdk.txt"
  export PATH=$ANDROID_HOME/platform-tools:$ANDROID_HOME/emulator:$PATH
}

# $1 = ad: oyunun telefon profili ilə virtual cihaz
avd() {
  echo no | $SM/avdmanager create avd -f -n "$1" -k "$IMG" > /dev/null 2>&1 || echo "::error::AVD yaradılmadı"
  local C=$ANDROID_AVD_HOME/$1.avd/config.ini
  sed -i -E '/^(hw\.lcd\.|hw\.ramSize|disk\.dataPartition|hw\.gpu\.|vm\.heapSize|hw\.keyboard|skin\.|showDeviceFrame)/d' "$C"
  printf 'hw.lcd.width=%s\nhw.lcd.height=%s\nhw.lcd.density=280\nhw.ramSize=%s\ndisk.dataPartition.size=9G\nhw.gpu.enabled=yes\nhw.gpu.mode=%s\nvm.heapSize=576\nhw.keyboard=yes\n' $H $W $RAM $GPU >> "$C"
}

# $1 = ad, $2 = port, $3 = nüvə: emulatoru arxa fonda açır
start() { emulator -avd "$1" -port "$2" -no-window -gpu $GPU -no-snapshot -no-audio -no-boot-anim -memory $RAM -cores "$3" -no-metrics > "$OUT/emulator_$1.txt" 2>&1 & }

boot() {
  timeout 420 adb wait-for-device shell 'while [ "$(getprop sys.boot_completed)" != "1" ]; do sleep 2; done' || { echo "::error::emulator açılmadı"; tail -30 "$OUT"/emulator_*.txt; return 1; }
  echo "ABI: $(adb shell getprop ro.product.cpu.abilist)   Android $(adb shell getprop ro.build.version.release)"
  adb shell settings put secure immersive_mode_confirmations confirmed
  adb shell settings put global hide_error_dialogs 1
  adb shell settings put system screen_off_timeout 1800000
  adb shell svc power stayon true
  adb shell wm dismiss-keyguard
  adb logcat -G 16M
  # İlk açılışda sistem mövzunu hələ qurur: bu vaxt oyun açıq olsa, CONFIG_ASSETS_PATHS ekranı yenidən yaradır və Unity bağlanır (oyunun səhvi deyil)
  local k; for k in $(seq 1 30); do adb logcat -d 2>/dev/null | grep -q "Finished processing BOOT_COMPLETED" && break; sleep 5; done; sleep 15
  echo "sistem hazırdır (+$((k * 5 + 15)) s)"
}

# $1 = APK -> /tmp/px/b.apk (yalnız emulator üçün düzəldilmiş surət)
patch_apk() {
  echo "== emulator surəti (SEVL/WFE -> NOP, yenidən imza)"
  local BT=$(ls -d $ANDROID_HOME/build-tools/* | sort -V | tail -1) R=$PWD
  rm -rf /tmp/px && mkdir -p /tmp/px && cp "$1" /tmp/px/a.apk && (cd /tmp/px && unzip -q a.apk 'lib/arm64-v8a/*.so' && python3 "$R/tools/ci/emu_patch.py" lib/arm64-v8a/*.so && zip -q -1 a.apk lib/arm64-v8a/*.so)
  "$BT/zipalign" -f -p 4 /tmp/px/a.apk /tmp/px/b.apk && rm -f /tmp/px/a.apk
  [ -f /tmp/emu.jks ] || keytool -genkeypair -keystore /tmp/emu.jks -storepass android -keypass android -alias emu -keyalg RSA -keysize 2048 -validity 1000 -dname CN=emu >/dev/null 2>&1
  "$BT/apksigner" sign --ks /tmp/emu.jks --ks-pass pass:android /tmp/px/b.apk 2>/dev/null || echo "::error::imza alınmadı"
}

setup_game() {
  timeout 900 adb install -g --no-streaming /tmp/px/b.apk | tail -1
  if [ -n "$TIER" ]; then                                           # userdebug image: PlayerPrefs birbaşa yazılır
    adb root >/dev/null; sleep 3; adb wait-for-device
    local D=/data/data/$PKG; local U=$(adb shell stat -c %u $D | tr -d '\r') P=$D/shared_prefs/$PKG.v2.playerprefs.xml
    printf '<?xml version="1.0" encoding="utf-8" standalone="yes" ?>\n<map>\n    <int name="bq_quality_mode" value="1" />\n    <int name="bq_quality_level" value="%s" />\n</map>\n' "$TIER" > /tmp/prefs.xml
    adb push /tmp/prefs.xml /data/local/tmp/prefs.xml >/dev/null
    adb shell "mkdir -p $D/shared_prefs && cp /data/local/tmp/prefs.xml $P && chown -R $U:$U $D/shared_prefs && chmod 771 $D/shared_prefs && chmod 660 $P && restorecon -R $D/shared_prefs" 2>/dev/null
  fi
  ACT=$(adb shell cmd package resolve-activity --brief $PKG | tail -1 | tr -d '\r')
}

el() { echo $(( $(date +%s) - T0 )); }
alive() { [ -n "$(adb shell pidof $PKG)" ]; }
shot() { adb exec-out screencap -p > "$OUT/$1.png" 2>/dev/null; echo "[$(el) s] kadr $1 ($(stat -c %s "$OUT/$1.png") bayt), pid $(adb shell pidof $PKG)"; }
tap() { adb shell input tap "$1" "$2"; echo "[$(el) s] toxunuş $1,$2"; }
u() { echo $(( $1 * H / 1080 )); }                                  # menyu vahidi (hündürlük 1080)
# ilk açılışda Android rəng mövzusunu qurur və açıq tətbiqi yenidən yaradır (Unity bunda prosesi bağlayır) - belə halda bir də açılır
launch() {
  local k; for k in 1 2 3; do
    adb shell am start -W -n "$ACT" | grep -E "Status|LaunchState|TotalTime" | tr '\n' ' '; echo
    sleep 7; alive && sleep 9; alive && return; echo "[$(el) s] proses yoxdur, yenidən açılır"
  done
}
mem() {
  adb shell dumpsys meminfo $PKG | grep -E "TOTAL PSS" | sed "s/^/[$1] /" | tee -a "$OUT/mem.txt"
  adb root >/dev/null 2>&1; sleep 2; adb wait-for-device
  adb shell "cat /proc/\$(pidof $PKG)/smaps" > /tmp/smaps.txt 2>/dev/null; python3 tools/ci/smaps.py /tmp/smaps.txt "$1" | tee -a "$OUT/mem.txt"
  adb shell cat /proc/meminfo | grep -E "MemTotal|MemAvailable|SwapFree|SwapTotal" | tr '\n' ' '; echo
}
# $1 = tam log, $2 = çıxış: yalnız oyuna aid sətirlər
trim() { grep -E " (V|D|I|W|E|F)/(Unity|CRASH|AndroidRuntime|DEBUG|libc|ActivityManager|ActivityTaskManager|lowmemorykiller|GameActivity|art)|FATAL|ANR|bakuquarantine|$PKG" "$1" | head -c 3000000 > "$2"; rm -f "$1"; }
