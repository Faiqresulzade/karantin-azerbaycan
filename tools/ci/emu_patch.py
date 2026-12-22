#!/usr/bin/env python3
"""Emulator üçün: Google-un ARM64 tərcüməçisi (ndk_translation) SEVL təlimatını tanımır və Unity-nin spin kilidində SIGILL verir.
Real telefonda belə problem yoxdur. Buna görə yalnız emulator surətinin .so fayllarında SEVL/WFE -> NOP edilir (emulator.sh çağırır,
sonra APK sınaq açarı ilə yenidən imzalanır). Yayılan APK-ya toxunulmur.
İstifadə: emu_patch.py <fayl.so> ..."""
import struct, sys

SEVL, WFE, NOP = bytes.fromhex("bf2003d5"), bytes.fromhex("5f2003d5"), bytes.fromhex("1f2003d5")

for path in sys.argv[1:]:
    lib = bytearray(open(path, "rb").read())
    done = 0
    if lib[:4] == b"\x7fELF" and lib[4] == 2 and struct.unpack_from("<H", lib, 18)[0] == 183:
        phoff = struct.unpack_from("<Q", lib, 32)[0]
        size, count = struct.unpack_from("<HH", lib, 54)
        for i in range(count):
            kind, flags, off, _, _, fsz = struct.unpack_from("<IIQQQQ", lib, phoff + i * size)
            if kind != 1 or not flags & 1:                      # yalnız icra olunan PT_LOAD
                continue
            for word in (SEVL, WFE):
                k = lib.find(word, off, off + fsz)
                while k >= 0:
                    if (k - off) % 4 == 0:
                        lib[k:k + 4] = NOP
                        done += 1
                    k = lib.find(word, k + 1, off + fsz)
    if done:
        open(path, "wb").write(lib)
    print(f"{path.split('/')[-1]}: {done} təlimat dəyişdi")
