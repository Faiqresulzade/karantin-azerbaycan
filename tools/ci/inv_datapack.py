"""datapack.unity3d içindəki hər obyektin ölçüsü: növ, ad, bayt (axın daxil), format. Nəticə CSV."""
import sys, csv, collections, UnityPy
from UnityPy.enums import ClassIDType as C
src, out = sys.argv[1], sys.argv[2]
env = UnityPy.load(src)
rows = []
print("faylalar:", len(env.files))
for bn, bf in env.files.items():
    if hasattr(bf, "files"):
        print(bn, "içində", len(bf.files))
        for n, f in bf.files.items():
            ln = getattr(f, "Length", None)
            try: ln = len(f.reader.bytes) if hasattr(f, "reader") else ln
            except Exception: pass
            print("   ", n, type(f).__name__, ln)
for obj in env.objects:
    t = obj.type.name; size = obj.byte_size; name = ""; info = ""; stream = 0
    try:
        if t in ("Texture2D", "Cubemap", "Texture3D", "Texture2DArray", "CubemapArray"):
            d = obj.read(); name = d.m_Name; sd = getattr(d, "m_StreamData", None); stream = sd.size if sd else 0
            fmt = getattr(d, "m_TextureFormat", None) or getattr(d, "m_Format", None)
            info = f"{getattr(d,'m_Width','')}x{getattr(d,'m_Height','')}x{getattr(d,'m_Depth',1)} fmt={int(fmt) if fmt is not None else ''} mips={getattr(d,'m_MipCount','')} rd={int(getattr(d,'m_IsReadable',0))}"
        elif t == "Mesh":
            d = obj.read(); name = d.m_Name; sd = getattr(d, "m_StreamData", None); stream = sd.size if sd else 0
            v = d.m_VertexData.m_VertexCount if d.m_VertexData else 0
            info = f"v={v} sub={len(d.m_SubMeshes)} comp={getattr(d,'m_MeshCompression','')} rd={int(getattr(d,'m_IsReadable',0))} idx={len(getattr(d,'m_IndexBuffer',b'') or b'')}"
        elif t == "AudioClip":
            d = obj.read(); name = d.m_Name; r = getattr(d, "m_Resource", None); stream = r.m_Size if r else 0
            info = f"len={d.m_Length:.2f} ch={d.m_Channels} hz={d.m_Frequency} load={d.m_LoadType} fmt={d.m_CompressionFormat}"
        else:
            try: name = obj.peek_name() or ""
            except Exception: name = ""
    except Exception as e:
        info = "XƏTA " + repr(e)[:80]
    rows.append((t, name, size + stream, size, stream, info, obj.assets_file.name, obj.path_id))
with open(out, "w", newline="") as fh:
    w = csv.writer(fh); w.writerow("type name total obj stream info file path_id".split()); w.writerows(rows)
tot = collections.Counter(); cnt = collections.Counter()
for r in rows: tot[r[0]] += r[2]; cnt[r[0]] += 1
print("cəmi", sum(tot.values()) / 1e6)
for k, v in tot.most_common(25): print(f"{v/1e6:9.2f} MB  {cnt[k]:6d}  {k}")
