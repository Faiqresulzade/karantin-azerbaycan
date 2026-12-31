# Emulatorda APK yoxlaması: bu fayl dəyişəndə .github/workflows/emulator.yml işə düşür (tools/ci/emulator.sh, coop=1: emu_coop.sh)
# gpu: swangle | lavapipe | swiftshader (köhnə GLES tərcüməçisi, 261 uniform limiti);  tier: 0-3 (boş = oyunun seçimi)
# branch=apk-store: private reponun "apk" əvəzinə başqa budağı (mağaza faylından yığılmış APK)
# Oppo A18 profili: ram=4096 w=1612 h=720 tier=0;  map=may28, resume=1, memsample=1, coop=1 (iki emulator, eyni Wi-Fi otağı)
api=34
image=google_apis
gpu=swangle
ram=4096
w=1280
h=576
play=260
tier=0
map=may28
resume=1
n=34
branch=apk-store
