#!/bin/bash
# Hazır APK-nı Android emulatorunda açır (GitHub runner, KVM + SwiftShader): menyu -> tək oyun -> bir neçə dəqiqə oyun, arxa fon/qayıdış.
# ARM64 kod Google-un x86_64 image-indəki tərcüməçi ilə işləyir, ona görə FPS göstərici deyil - yoxlanan: açılış, çökmə, yaddaş, ekran.
# İstifadə: emulator.sh <apk> <nəticə qovluğu>;  parametrlər ci/emulator.trigger-də
set -u
APK=$1; OUT=$2; mkdir -p "$OUT"
. tools/ci/emu_lib.sh
MAP=$(get map); RESUME=$(get resume)                                # map=may28: ikinci xəritə; resume=1: bağla-aç, saxlanmış oyundan davam
sdk; avd t
echo "== emulator ($GPU, RAM $RAM)"; start t 5554 4; EMU=$!; export ANDROID_SERIAL=emulator-5554
boot || exit 1
patch_apk "$APK"
echo "== quraşdırma"; setup_game
adb logcat -c; adb logcat -v time > "$OUT/logcat_full.txt" 2>/dev/null &
LC=$!
T0=$(date +%s)
echo "== açılış: $ACT"; launch
for i in 1 2 3; do sleep 15; shot "a_$i"; alive || break; done
if ! alive; then echo "::error::oyun açılışda dayandı"; else
  mem menyu
  tap "$(u 446)" "$(u 370)"; sleep 12; shot b_solo
  if [ "$MAP" = "may28" ]; then tap "$(u 849)" "$(u 374)"; sleep 8; shot b_may28; fi
  tap "$(u 391)" "$(u 867)"
  N=$((PLAY / 20))
  for i in $(seq 1 $N); do sleep 20; shot "c_$(printf %02d $i)"; alive || break
    # joystik ilə irəli (sol tərəf), sonra dönmə (sağ tərəf)
    adb shell input swipe $((W * 14 / 100)) $((H * 72 / 100)) $((W * 14 / 100)) $((H * 50 / 100)) 1500
    [ $((i % 3)) = 0 ] && adb shell input swipe $((W * 60 / 100)) $((H * 45 / 100)) $((W * 72 / 100)) $((H * 45 / 100)) 400
  done
  alive && mem oyun
  [ "$(get memsample)" = "1" ] && alive && python3 tools/ci/memsample.py /tmp/smaps.txt "$(adb shell pidof $PKG | tr -d '\r')" "$OUT" | tee -a "$OUT/mem.txt"
  echo "== arxa fon və qayıdış"; adb shell input keyevent HOME; sleep 6; shot d_home
  launch; sleep 15; shot e_back
  echo "== Geri düyməsi"; adb shell input keyevent BACK; sleep 10; shot f_pause
  if [ "$RESUME" = "1" ]; then
    echo "== bağla-aç, saxlanmış oyundan davam"; adb shell am force-stop $PKG; sleep 3
    launch; sleep 45; shot g_menu
    tap "$(u 446)" "$(u 370)"; sleep 12; shot g_solo; tap "$(u 391)" "$(u 867)"
    for i in 1 2 3 4 5 6 7 8 9; do sleep 20; alive || break; done; shot g_resumed; sleep 25; shot g_resumed2
  fi
fi
alive && echo "NƏTİCƏ: oyun işləyir" || echo "NƏTİCƏ: OYUN DAYANIB"
sleep 2; kill $LC 2>/dev/null
alive_end=$(grep -c "has died" "$OUT/logcat_full.txt"); [ "$alive_end" != 0 ] && { tail -n 6000 "$OUT/logcat_full.txt" | gzip > "$OUT/logcat_tail.gz"; adb logcat -b events -d -v time 2>/dev/null | grep -E "wm_|am_" | tail -n 400 > "$OUT/events.txt"; }      # proses ölübsə səbəbi axtarmaq üçün
trim "$OUT/logcat_full.txt" "$OUT/logcat.txt"
adb emu kill >/dev/null 2>&1; wait $EMU 2>/dev/null; true
