"""ElevenLabs-dən gələn bir faylı cümlələrə bölür, səviyyəni bərabərləşdirir və Resources/Audio-ya yazır (ogg, mono, 44.1 kHz).
   python3 split.py lines.json <səs: kamran, announcer, radio...> giriş.mp3 <Resources/Audio qovluğu> [--gap 0.6]
Cümlə sayı uyğun gəlməsə heç nə yazmır, tapdığı parçaları göstərir. radio: dar zolaq (köhnə dinamik), announcer: alçaq ton və əks-səda."""
import json, os, re, subprocess, sys
L, who, src, dst = sys.argv[1:5]; gap = float(sys.argv[sys.argv.index("--gap") + 1]) if "--gap" in sys.argv else .6; want = json.load(open(L, encoding="utf-8"))[who]
run = lambda a: subprocess.run(a, capture_output=True, text=True).stderr
dur = float(re.search(r"Duration: (\d+):(\d+):([\d.]+)", run(["ffmpeg", "-hide_banner", "-i", src])).expand(r"\3")) + 60 * int(re.search(r"Duration: \d+:(\d+)", run(["ffmpeg", "-hide_banner", "-i", src])).group(1))
def cut(g):
    e = run(["ffmpeg", "-hide_banner", "-i", src, "-af", f"silencedetect=noise=-38dB:d={g}", "-f", "null", "-"]); a = [float(x) for x in re.findall(r"silence_start: (-?[\d.]+)", e)]; b = [float(x) for x in re.findall(r"silence_end: ([\d.]+)", e)] + [dur]
    p, t = [], 0.0
    for s, q in zip(a, b):
        if s - t > .18: p.append((t, s))
        t = q
    if dur - t > .18: p.append((t, dur))
    return p
# fasilə həddini uyğunlaşdır: cümlə içindəki qısa nəfəslər bölünmə sayılmasın
P = cut(gap)
for g in [gap] + [x / 20 for x in range(6, 41)]:
    if len(P) == len(want): break
    P = cut(g)
if len(P) != len(want): sys.exit(f"{who}: {len(want)} cümlə gözlənirdi, {len(P)} parça tapıldı: " + " ".join(f"{a:.1f}-{b:.1f}" for a, b in P))
FX = {"radio": "highpass=f=380,lowpass=f=3100,acrusher=bits=9:mix=0.25,", "announcer": "asetrate=44100*0.9,aresample=44100,aecho=0.8:0.6:70|130:0.28|0.16,bass=g=4:f=110,"}.get(who, "")
for (a, b), l in zip(P, want):
    f = os.path.join(dst, l["file"] + ".ogg"); os.makedirs(os.path.dirname(f), exist_ok=True)
    r = subprocess.run(["ffmpeg", "-v", "error", "-y", "-ss", f"{max(0, a - .04):.3f}", "-to", f"{b + .12:.3f}", "-i", src, "-af", f"aresample=44100,{FX}loudnorm=I=-17:TP=-1.5:LRA=9", "-ac", "1", "-ar", "44100", "-c:a", "libvorbis", "-q:a", "4", f], capture_output=True, text=True)
    print(("OK " if not r.returncode else "SƏHV ") + f"{b - a:.2f} s  {l['file']}  {l['text']}", r.stderr[:200])
