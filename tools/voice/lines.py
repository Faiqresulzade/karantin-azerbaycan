"""Səsləndiriləcək mətnlər koddan götürülür (VoiceLines.cs, Loc.cs) və ElevenLabs üçün bir neçə mətnə yığılır: hər səs üçün bir generasiya,
cümlələr arasında uzun fasilə. Sonra split.py faylı fasilələrdən bölür.
   python3 lines.py <qovluq>  ->  <ad>.txt (yapışdırılan mətn), lines.json (sıra: hansı cümlə hansı fayla gedir)"""
import json, os, re, sys
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."); S = lambda p: open(os.path.join(ROOT, "Assets/Scripts", p), encoding="utf-8").read()
STR = r'"((?:[^"\\]|\\.)*)"'
# ton nişanı: Eleven v3/v4 kvadrat mötərizədəki göstərişi oxumur, ifa edir
TONE = {"downed": "[in pain, shouting]", "revived_other": "[urgent]", "perk": "[surprised]", "box_weapon": "[confident]", "box_wonder": "[amazed]", "pap": "[excited]", "door": "[tense]", "whoswho": "[terrified]"}
ANN = [("maxammo", "Tam patron!"), ("instakill", "Ani ölüm!"), ("doublepoints", "Qoşa xal!"), ("nuke", "Bomba!"), ("carpenter", "Dülgər!"), ("firesale", "Ucuz bazar!"), ("zombieblood", "Zombi qanı!"), ("bonuspoints", "Xal kisəsi!")]


def voices():
    src = S("Content/VoiceLines.cs"); out = {}
    for m in re.finditer(r'\["(\w+)"\] = new Dictionary<string, \(string\[\], string\[\]\)>\s*\{(.*?)\n            \},', src, re.S):
        for e in re.finditer(r'\["(\w+)"\] = \(new\[\] \{(.*?)\}, new\[\]', m.group(2)):
            for i, t in enumerate(re.findall(STR, e.group(2))): out.setdefault(m.group(1), []).append(dict(file=f"Voice/{m.group(1)}/{e.group(1)}/{i}", text=t, tone=TONE.get(e.group(1), "")))
    out["announcer"] = [dict(file=f"Announcer/{k}/0", text=t, tone="[deep, menacing]") for k, t in ANN]
    loc = S("Core/Loc.cs"); out["radio"] = [dict(file=f"World/Radio/news{n}", text=t, tone="") for n, t in sorted((int(a), b) for a, b in re.findall(r'"radio_news(\d+)", new\[\] \{ ' + STR, loc))]
    return out


if __name__ == "__main__":
    d = sys.argv[1]; os.makedirs(d, exist_ok=True); V = voices(); json.dump(V, open(os.path.join(d, "lines.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    for k, ls in V.items():
        t = "\n\n[long pause]\n\n".join((l["tone"] + " " + l["text"]).strip() for l in ls); open(os.path.join(d, k + ".txt"), "w", encoding="utf-8").write(t + "\n"); print(f"{k}: {len(ls)} cümlə, {len(t)} simvol")
    print("cəmi", sum(len(v) for v in V.values()), "cümlə,", sum(len(l["text"]) for v in V.values() for l in v), "simvol (nişansız)")
