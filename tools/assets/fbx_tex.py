"""
Binar FBX (Mixamo) içindəki gömülü teksturaları kiçildir (Blender lazım deyil). Repo/LFS ölçüsü üçün:
Mixamo "nonPBR" personajları 4K PNG-lərlə ~115 MB gəlir, 2K/1K ilə ~15-25 MB.
İstifadə:
  python3 tools/assets/fbx_tex.py list in.fbx
  python3 tools/assets/fbx_tex.py shrink in.fbx out.fbx [--max 2048] [--aux 1024]   (aux: Specular/Glossiness/Gloss)
  python3 tools/assets/fbx_tex.py dump in.fbx outdir                                 (teksturaları çıxar)
"""
import io, os, struct, sys, zlib


class Node:
    __slots__ = ("name", "props", "children", "sentinel")

    def __init__(self, name, props, children, sentinel):
        self.name, self.props, self.children, self.sentinel = name, props, children, sentinel


def _read_props(b, pos, n):
    props = []
    for _ in range(n):
        t = chr(b[pos]); pos += 1
        if t in "YCILFD":
            sz = {"Y": 2, "C": 1, "I": 4, "L": 8, "F": 4, "D": 8}[t]
            props.append((t, b[pos:pos + sz])); pos += sz
        elif t in "SR":
            ln = struct.unpack_from("<I", b, pos)[0]
            props.append((t, b[pos + 4:pos + 4 + ln])); pos += 4 + ln
        elif t in "fdlibc":
            ln, enc, clen = struct.unpack_from("<III", b, pos)
            props.append((t, b[pos:pos + 12 + clen])); pos += 12 + clen        # massiv - olduğu kimi saxlanılır
        else:
            raise ValueError(f"naməlum tip {t!r} @ {pos}")
    return props, pos


def parse(data):
    if not data.startswith(b"Kaydara FBX Binary  \x00"):
        raise ValueError("binar FBX deyil")
    ver = struct.unpack_from("<I", data, 23)[0]
    w = 8 if ver >= 7500 else 4
    fmt = "<QQQ" if w == 8 else "<III"
    hdr = struct.calcsize(fmt) + 1

    def node(pos):
        end, nprops, plen = struct.unpack_from(fmt, data, pos)
        if end == 0:
            return None, pos + hdr
        nlen = data[pos + struct.calcsize(fmt)]
        p = pos + struct.calcsize(fmt) + 1
        name = data[p:p + nlen].decode("ascii", "replace"); p += nlen
        props, p2 = _read_props(data, p, nprops)
        assert p2 == p + plen, (name, p2, p + plen)
        kids = []
        q = p2
        sentinel = False
        while q < end:
            k, q = node(q)
            if k is None:
                sentinel = True
                break
            kids.append(k)
        return Node(name, props, kids, sentinel), end

    top = []
    pos = 27
    while True:
        end = struct.unpack_from(fmt, data, pos)[0]
        if end == 0:
            break
        n, pos = node(pos)
        top.append(n)
    footer = data[pos:]
    return ver, top, footer


def _props_bytes(props):
    out = bytearray()
    for t, v in props:
        out += t.encode()
        if t in "SR":
            out += struct.pack("<I", len(v))
        out += v
    return bytes(out)


def serialize(ver, top, footer):
    w = 8 if ver >= 7500 else 4
    fmt = "<QQQ" if w == 8 else "<III"
    hs = struct.calcsize(fmt)
    null = b"\x00" * (hs + 1)
    buf = io.BytesIO()
    buf.write(b"Kaydara FBX Binary  \x00\x1a\x00" + struct.pack("<I", ver))

    def write(n):
        start = buf.tell()
        pb = _props_bytes(n.props)
        nm = n.name.encode("ascii")
        buf.write(b"\x00" * hs)
        buf.write(bytes([len(nm)])); buf.write(nm); buf.write(pb)
        for c in n.children:
            write(c)
        if n.children or n.sentinel:
            buf.write(null)
        end = buf.tell()
        buf.seek(start); buf.write(struct.pack(fmt, end, len(n.props), len(pb))); buf.seek(end)

    for n in top:
        write(n)
    buf.write(footer)
    return buf.getvalue()


def walk(nodes):
    for n in nodes:
        yield n
        yield from walk(n.children)


def videos(top):
    for n in walk(top):
        if n.name == "Video":
            fn = next((c.props[0][1].decode("utf-8", "replace") for c in n.children if c.name in ("RelativeFilename", "Filename") and c.props), "")
            content = next((c for c in n.children if c.name == "Content" and c.props and c.props[0][0] == "R"), None)
            if content is not None and len(content.props[0][1]) > 0:
                yield n, fn, content


def shrink_png(raw, maxsz):
    from PIL import Image
    im = Image.open(io.BytesIO(raw))
    im.load()
    if max(im.size) <= maxsz:
        return raw, im.size, im.size
    k = maxsz / max(im.size)
    small = im.resize((max(1, round(im.size[0] * k)), max(1, round(im.size[1] * k))), Image.LANCZOS)
    o = io.BytesIO()
    fmt = (im.format or "PNG").upper()
    if fmt in ("JPEG", "JPG"):
        small.convert("RGB").save(o, "JPEG", quality=92)
    else:
        small.save(o, "PNG", optimize=True)
    return o.getvalue(), im.size, small.size


AUX = ("specular", "gloss", "roughness", "metal", "_ao", "occlusion")


def main():
    cmd = sys.argv[1]
    data = open(sys.argv[2], "rb").read()
    ver, top, footer = parse(data)
    if cmd == "list":
        for n, fn, c in videos(top):
            print(f"{len(c.props[0][1]) / 1e6:7.2f} MB  {os.path.basename(fn)}")
        return
    if cmd == "dump":
        os.makedirs(sys.argv[3], exist_ok=True)
        for n, fn, c in videos(top):
            open(os.path.join(sys.argv[3], os.path.basename(fn.replace("\\", "/"))), "wb").write(c.props[0][1])
        return
    if cmd == "roundtrip":
        print("eyni" if serialize(ver, top, footer) == data else "FƏRQLİ")
        return
    mx = int(sys.argv[sys.argv.index("--max") + 1]) if "--max" in sys.argv else 2048
    aux = int(sys.argv[sys.argv.index("--aux") + 1]) if "--aux" in sys.argv else 1024
    seen = {}
    for n, fn, c in videos(top):
        raw = c.props[0][1]
        key = hash(raw)
        if key not in seen:
            lim = aux if any(a in os.path.basename(fn).lower() for a in AUX) else mx
            seen[key] = shrink_png(raw, lim)
        new, a, b = seen[key]
        c.props[0] = ("R", new)
        print(f"   {os.path.basename(fn)}: {a} -> {b}, {len(raw) / 1e6:.1f} -> {len(new) / 1e6:.1f} MB")
    out = serialize(ver, top, footer)
    open(sys.argv[3], "wb").write(out)
    print(f"{sys.argv[2]}: {len(data) / 1e6:.1f} -> {len(out) / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
