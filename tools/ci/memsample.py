#!/usr/bin/env python3
"""Tətbiqin ən böyük anonim yaddaş bölgələrində nə olduğunu təxmin edir (root emulator). İstifadə: memsample.py <smaps> <pid> <çıxış qovluğu>"""
import collections, math, re, struct, subprocess, sys

regs, cur = [], None
for line in open(sys.argv[1], errors="replace"):
    m = re.match(r"^([0-9a-f]+)-([0-9a-f]+) (\S+) \S+ \S+ \d+\s*(.*)$", line)
    if m:
        cur = [int(m.group(1), 16), int(m.group(2), 16), m.group(3), m.group(4).strip(), 0]
        regs.append(cur)
    m = re.match(r"^Pss:\s+(\d+) kB", line)
    if m:
        cur[4] = int(m.group(1)) / 1024
regs = sorted((r for r in regs if not r[3].startswith("/") and r[4] > 20), key=lambda r: -r[4])[:8]
PAGE = 4096


def kind(b):
    if not any(b):
        return "sıfır"
    text = sum(32 <= c < 127 or c in (9, 10, 13) for c in b[:1024]) / 1024
    if text > 0.95:
        return "mətn"
    f = struct.unpack("<256f", b[:1024])
    ok = [x for x in f if x == x and abs(x) < 1e5 and (abs(x) > 1e-7 or x == 0)]
    if len(ok) > 250:
        nz = [x for x in ok if x]
        if nz and all(abs(x) <= 1.0 for x in nz) and len(nz) > 100:
            return "float -1..1 (səs/normal)"
        if len(nz) > 60:
            return "float (mesh/matris)"
    h = collections.Counter(b[:2048])
    e = -sum(c / 2048 * math.log2(c / 2048) for c in h.values())
    q = struct.unpack("<128Q", b[:1024])
    if sum(0x700000000000 <= x < 0x7fffffffffff for x in q) > 24:
        return "göstəricilər (obyektlər)"
    s = struct.unpack("<256H", b[:512])
    if len(set(s)) > 60 and max(s) - min(s) < 6000:
        return "u16 indekslər"
    return "yüksək entropiya (sıxılmış/ASTC)" if e > 7.2 else "qarışıq" if e > 3 else "seyrək"


for a, z, perm, name, pss in regs:
    raw = subprocess.run(["adb", "exec-out", f"dd if=/proc/{sys.argv[2]}/mem bs={PAGE} skip={a // PAGE} count={(z - a) // PAGE} 2>/dev/null"], capture_output=True).stdout
    c = collections.Counter(kind(raw[i:i + PAGE]) for i in range(0, len(raw) - PAGE + 1, PAGE))
    print(f"bölgə {a:x} {perm} {name or '[adsız]'}: {pss:.0f} MB, oxundu {len(raw) / 1048576:.0f} MB")
    for k, v in c.most_common():
        print(f"     {v * PAGE / 1048576:7.1f} MB  {k}")
    # növünü əl ilə yoxlamaq üçün nümunə: hər 256 KB-dan bir səhifə
    with open(f"{sys.argv[3]}/mem_{a:x}.bin", "wb") as o:
        for i in range(0, len(raw), 262144):
            o.write(raw[i:i + PAGE])
