#!/bin/bash
# İki emulator = iki telefon: A eyni Wi-Fi otağı yaradır, B kodla qoşulur, hər ikisi hazır, host oyunu başladır.
# B hosta kompüterin 10.0.2.2 ünvanı ilə çatır (A-nın 7777 portu ora yönləndirilib), kod ona görə X05000G2-dir (RelayManager.LanCode).
# İstifadə: emu_coop.sh <apk> <nəticə qovluğu>
set -u
APK=$1; OUT=$2; mkdir -p "$OUT"
. tools/ci/emu_lib.sh
CODE=X05000G2
A=emulator-5554; B=emulator-5556
on() { export ANDROID_SERIAL=$1; }
sdk; avd a; avd b
echo "== iki emulator ($GPU, RAM $RAM)"; start a 5554 2; EA=$!; start b 5556 2; EB=$!
on $A; boot || exit 1; on $B; boot || exit 1
patch_apk "$APK"
on $A; setup_game; on $B; setup_game
for S in $A $B; do on $S; adb logcat -c; adb logcat -v time > "$OUT/full_$S.txt" 2>/dev/null & done
on $A; adb emu redir add udp:7777:7777; adb emu redir list
sleep 20; T0=$(date +%s)
on $A; launch; on $B; launch; sleep 65
on $A; shot a1_menu; on $B; shot b1_menu
echo "== A: otaq yaradır"; on $A; tap "$(u 446)" "$(u 462)"; sleep 15; tap "$(u 500)" "$(u 468)"; sleep 20; shot a2_room
echo "== B: kodla qoşulur"; on $B; tap "$(u 446)" "$(u 462)"; sleep 15; tap "$(u 340)" "$(u 564)"; sleep 10; adb shell input text $CODE; sleep 4; shot b2_code; adb shell input keyevent 66; sleep 6
tap "$(u 740)" "$(u 564)"; sleep 25; shot b3_joined; on $A; shot a3_joined
echo "== hazıram / başla"; on $B; tap "$(u 300)" "$(u 971)"; sleep 8; on $A; tap "$(u 300)" "$(u 971)"; sleep 10; shot a4_ready; tap "$(u 700)" "$(u 971)"
for i in $(seq 1 $((PLAY / 30))); do sleep 30; on $A; shot "a5_$(printf %02d $i)"; on $B; shot "b5_$(printf %02d $i)"
  on $A; adb shell input swipe $((W * 14 / 100)) $((H * 72 / 100)) $((W * 14 / 100)) $((H * 50 / 100)) 1500
done
for S in $A $B; do on $S; alive && echo "NƏTİCƏ $S: oyun işləyir" || echo "NƏTİCƏ $S: OYUN DAYANIB"; done
kill $(jobs -p | grep -v -e $EA -e $EB) 2>/dev/null; sleep 1
trim "$OUT/full_$A.txt" "$OUT/logcat_A.txt"; trim "$OUT/full_$B.txt" "$OUT/logcat_B.txt"
grep -hE "BQ" "$OUT/logcat_A.txt" | tail -15 | sed 's/^/A: /'; grep -hE "BQ" "$OUT/logcat_B.txt" | tail -15 | sed 's/^/B: /'
for S in $A $B; do on $S; adb emu kill >/dev/null 2>&1; done; wait $EA $EB 2>/dev/null; true
