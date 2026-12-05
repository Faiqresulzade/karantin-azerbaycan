"""CC0 səslər: OpenGameArt səhifəsindən faylın həqiqi linkini tapır, yükləyir, Assets/Resources/Audio/-ya qoyur.
Zip paketlərdən ad nümunəsinə görə seçib qovluqlara bölür. docs/CREDITS_AUDIO.md yazır (CC0 - istinad tələb olunmur, yenə də qeyd edirik)."""
import io, json, os, re, sys, urllib.parse, zipfile
import requests

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AUD = os.path.join(ROOT, "Assets", "Resources", "Audio")
UA = {"User-Agent": "Mozilla/5.0 (KarantinAzerbaycan CI)"}


def file_url(page, name):
    html = requests.get(page, headers=UA, timeout=60).text
    enc = [re.escape(name), re.escape(urllib.parse.quote(name)), re.escape(name.replace(" ", "%20"))]
    for e in enc:
        m = re.search(r'href="([^"]*/sites/default/files/[^"]*' + e + r')"', html)
        if m:
            return urllib.parse.urljoin(page, m.group(1))
    # OpenGameArt təkrar adlara _0/_1 şəkilçisi əlavə edir: kök + istəyə bağlı şəkilçi + uzantı
    stem, ext = os.path.splitext(name)
    m = re.search(r'href="([^"]*/sites/default/files/[^"]*' + re.escape(urllib.parse.quote(stem)) + r'(?:_\d+)?' + re.escape(ext) + r')"', html)
    if m:
        return urllib.parse.urljoin(page, m.group(1))
    links = re.findall(r'href="([^"]*/sites/default/files/[^"]+)"', html)
    print("   səhifədəki fayllar:", [l.rsplit("/", 1)[-1] for l in links][:8])
    return None


def archive_files(name, data):
    """zip və ya 7z arxivindən (ad, baytlar) siyahısı (7z: runner-dəki 7z əmri)."""
    if name.lower().endswith(".7z"):
        import subprocess, tempfile
        d = tempfile.mkdtemp()
        arc = os.path.join(d, "a.7z"); open(arc, "wb").write(data)
        subprocess.run(["7z", "x", "-y", "-o" + os.path.join(d, "x"), arc], check=True, stdout=subprocess.DEVNULL)
        out = []
        for r, _, fs in os.walk(os.path.join(d, "x")):
            for f in fs:
                full = os.path.join(r, f)
                out.append((os.path.relpath(full, os.path.join(d, "x")), open(full, "rb").read()))
        return out
    z = zipfile.ZipFile(io.BytesIO(data))
    return [(nm, z.read(nm)) for nm in z.namelist()]


def main():
    cat = json.load(open(os.path.join(ROOT, "tools", "assets", "sounds_cc0.json"), encoding="utf-8"))
    credits, n = [], 0
    for it in cat["items"]:
        url = file_url(it["page"], it["file"])
        if not url:
            print("link tapılmadı:", it["page"], it["file"]); continue
        data = requests.get(url, headers=UA, timeout=120).content
        if "zip" in it:
            files = archive_files(it["file"], data)
            for rule in it["zip"]:
                os.makedirs(os.path.join(AUD, rule["out"]), exist_ok=True)
                k = 0
                for nm, blob in files:
                    base = os.path.basename(nm)
                    if not re.search(r"\.(ogg|wav|mp3)$", base, re.I) or not re.search(rule["match"], nm):
                        continue
                    k += 1
                    safe = re.sub(r"[^A-Za-z0-9_.-]", "_", base)
                    open(os.path.join(AUD, rule["out"], safe), "wb").write(blob)
                print(f"{it['title']}: {rule['out']} <- {k} fayl"); n += k
        else:
            out = os.path.join(AUD, it["out"])
            os.makedirs(os.path.dirname(out), exist_ok=True)
            open(out, "wb").write(data)
            print(f"{it['title']}: {it['out']} ({len(data)//1024} KB)"); n += 1
        credits.append(f"- **{it['title']}** — {it['author']}, CC0 — {it['page']}")
    os.makedirs(os.path.join(ROOT, "docs"), exist_ok=True)
    open(os.path.join(ROOT, "docs", "CREDITS_AUDIO.md"), "w", encoding="utf-8").write(
        "# Səs mənbələri (CC0)\n\nOpenGameArt.org-dan, ictimai mülkiyyət (CC0). İstinad tələb olunmur, təşəkkür üçün qeyd edilir.\n\n" + "\n".join(credits) + "\n")
    print("Cəmi:", n)
    if n == 0:
        sys.exit(1)


if __name__ == "__main__":
    main()
