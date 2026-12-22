#!/usr/bin/env python3
"""/proc/<pid>/smaps -> yaddaş bölgüsü (ada görə PSS, MB). İstifadə: smaps.py <fayl> [başlıq]"""
import collections, re, sys

tot, priv, cnt, big = collections.Counter(), collections.Counter(), collections.Counter(), []
name, size = "", 0
for line in open(sys.argv[1], errors="replace"):
    m = re.match(r"^([0-9a-f]+)-([0-9a-f]+) (\S+) \S+ \S+ \d+\s*(.*)$", line)
    if m:
        perm, raw = m.group(3), m.group(4).strip()
        size = (int(m.group(2), 16) - int(m.group(1), 16)) / 1048576
        n = raw or "[adsız]"
        if n.startswith("/data/app/"):
            n = "app: " + n.rsplit("/", 1)[-1]
        elif n.startswith(("/system", "/apex", "/vendor", "/product", "/data/dalvik")):
            n = "sistem"
        elif n.startswith("/dev/"):
            n = n.split(" ")[0]
        name = f"{n} {perm}" if n.startswith("[") else n
        continue
    m = re.match(r"^(Pss|Private_Dirty):\s+(\d+) kB", line)
    if m:
        v = int(m.group(2)) / 1024
        if m.group(1) == "Pss":
            tot[name] += v
            cnt[name] += 1
            if v > 7.5:
                big.append((v, size, name))
        else:
            priv[name] += v
print(f"--- {sys.argv[2] if len(sys.argv) > 2 else ''} PSS cəmi {sum(tot.values()):.0f} MB, private dirty {sum(priv.values()):.0f} MB")
for k, v in tot.most_common(22):
    print(f"{v:8.1f} MB  dirty {priv[k]:7.1f}  x{cnt[k]:<5d} {k}")
big.sort(reverse=True)
print("ən böyük bölgələr:", ", ".join(f"{v:.0f}/{s:.0f} {n}" for v, s, n in big[:24]))
