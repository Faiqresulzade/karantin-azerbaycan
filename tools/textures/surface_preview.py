"""Şəhər səthlərinin Unity-siz önizləməsi: TownWall.shader-in öz mətni (HLSLINCLUDE) Slang ilə GLSL-ə çevrilir və proqram renderində çəkilir.
Material rəqəmləri preview.py (M) və TownKit.cs-dən (Fines) oxunur, ASTC sıxılması da göstərilir. Hər sətir: köhnə | yeni (High, --tier=low / medium ilə o səviyyənin öz çözünürlüyü və tekstura ölçüsü).
   pip install slangpy moderngl astc-encoder-py
   python3 surface_preview.py <çıxış.jpg> <Art/Town>[,<yeni Art/Town>] <Resources/Town> [--tier=low] [--old=köhnə.shader] M_TownWall:wall1 M_TownGround:floor10:0.2 ...
Baxış: along (divar boyu, yaxından uzağa), wall1, wall3, wall10, far, edge1, floor1, floor3, floor10 (rəqəm: kameranın məsafəsi, m). Üçüncü ədəd: suvaq payı."""
import re, os, sys, ctypes, glob
import numpy as np, moderngl, slangpy
from PIL import Image, ImageDraw
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."); SHADER = f"{ROOT}/Assets/Shaders/TownWall.shader"
MINI = """
#define TEXTURE2D(n) Texture2D<float4> n
#define TEXTURE2D_ARRAY(n) Texture2DArray<float4> n
#define SAMPLER(n) SamplerState n
#define TEXTURE2D_PARAM(t,s) Texture2D<float4> t, SamplerState s
#define TEXTURE2D_ARGS(t,s) t, s
#define SAMPLE_TEXTURE2D(t,s,u) t.SampleBias(s,u,MIPB)
#define SAMPLE_TEXTURE2D_GRAD(t,s,u,a,b) t.SampleGrad(s,u,(a)*exp2(MIPB),(b)*exp2(MIPB))
#define SAMPLE_TEXTURE2D_ARRAY(t,s,u,i) t.SampleBias(s,float3(u,i),MIPB)
#define SAMPLE_TEXTURE2D_ARRAY_GRAD(t,s,u,i,a,b) t.SampleGrad(s,float3(u,i),a,b)
#define _GlobalMipBias float2(MIPB,exp2(MIPB))
#define SAMPLE_TEXTURE2D_ARRAY_LOD(t,s,u,i,l) t.SampleLevel(s,float3(u,i),l)
#define UNITY_MATRIX_P float4x4(1,0,0,0, 0,2.0503,0,0, 0,0,1,0, 0,0,0,1)
#define _ScaledScreenParams float4(0,HEIGHT,0,0)
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define UNITY_BRANCH [branch]
#define half float
#define half2 float2
#define half3 float3
#define half4 float4
float3 UnpackNormalScale(float4 p,float s){ float3 n; n.xyz=p.rgb*2-1; n.xy*=s; return n; }
"""
# URP-nin PBR düsturu + baked lampalar (işıqlanma və istiqamət lightmap kimi), ay, sadə əks, ACES
WRAP = """
cbuffer Prev { float4 cam; float4 lampP[4]; float4 lampC[4]; float4 fwd; };
float3 env(float3 R,float rough){ float3 c=lerp(float3(.05,.055,.075),float3(.10,.075,.055),saturate(1-abs(R.y)*2)); for(int i=0;i<4;i++){ float x=saturate(dot(R,normalize(lampP[i].xyz+1e-4))); c+=lampC[i].rgb*.55*pow(x,lerp(220,3,sqrt(rough)))*lerp(1.0,.04,sqrt(rough)); } return c; }
float spec(float r2,float ro,float3 N,float3 L,float3 V){ float3 H=normalize(L+V); float nh=saturate(dot(N,H)), lh=saturate(dot(L,H)), d=nh*nh*(r2-1)+1.00001; return r2/(d*d*max(.1,lh*lh)*(ro*4+2)); }
float4 frag(float2 uv:TEXCOORD0,float3 pw:TEXCOORD1,float3 Ng:TEXCOORD2,float4 T:TEXCOORD3,float4 col:TEXCOORD4):SV_Target
{
  float3 V=normalize(cam.xyz-pw), alb, nt; float gloss, occ;
#ifdef _BQ_SURF_HQ
  TownS q=TownFine(uv,col,TownMacro(pw),pw,saturate(Ng.y*4-3)); alb=q.alb; nt=q.nt; gloss=q.gloss; occ=q.occ;
#else
  float k,h; float4 g=0;
  #ifdef OLD
  alb=TownAlbedo(uv,col,k,h);
  #else
  alb=TownAlbedo(uv,col,TownMacro(pw),dot(pw-cam.xyz,fwd.xyz),true,k,h,g);
  #endif
  nt=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv*_ScaleA),_Bump);
  #ifdef _TWO_LAYER
  nt=lerp(nt,UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpB,sampler_BumpMap,uv*_ScaleB),_Bump),k);
  #endif
  nt.xy+=g.rg; gloss=saturate(_Smooth*(0.5+h))*(1-.6*col.a); occ=lerp(0.45,1.0,saturate(h*1.6+k*0.4));
#endif
  occ*=lerp(.35,1,col.b); float3 N=normalize(nt.x*T.xyz+nt.y*T.w*cross(Ng,T.xyz)+nt.z*Ng), E=float3(.055,.05,.05), dir=0; float sw=dot(E,1);
  for(int i=0;i<4;i++){ float3 d=lampP[i].xyz-pw; float D=dot(d,d); d/=sqrt(D); float3 e=lampC[i].rgb*saturate(dot(Ng,d))/(D+.3); E+=e; float w=dot(e,1); dir+=d*w; sw+=w; }
  dir=dir/sw*.5; float3 gi=E*(dot(N,dir)+.5)/max(1e-4,dot(Ng,dir)+.5)+(N.y>0?lerp(float3(.137,.124,.147),float3(.133,.223,.448),N.y):lerp(float3(.137,.124,.147),float3(.055,.036,.028),-N.y))*.36*col.b;
  float pr=1-gloss, ro=max(pr*pr,.0078), r2=ro*ro; float3 c=alb*.96*gi*occ; c+=env(reflect(-V,N),pr)*occ*lerp(.04,saturate(gloss+.04),pow(1-saturate(dot(N,V)),4))/(r2+1);
  float3 L=normalize(float3(-.52,.67,.53)); c+=(alb*.96+.04*spec(r2,ro,N,L,V))*float3(.36,.56,1)*.15*saturate(dot(N,L));
#ifdef _BQ_SURF_HQ
  float ll=length(dir), ps=1-min(gloss,.82), rs=ps*ps; c+=min(spec(rs*rs,rs,N,dir/max(ll,1e-3),V),24)*.04*gi*saturate(ll*2.4-.15)*saturate(gloss*2.6-.3)*occ;
#endif
  c=lerp(float3(.035,.021,.0146),c,exp2(-pow(length(cam.xyz-pw)*.0288,2)))*2.46; c=(c*(2.51*c+.03))/(c*(2.43*c+.59)+.14); return float4(pow(saturate(c),1/2.2),1);
}
"""
VERT = """#version 450
in vec3 p; in vec2 t; in vec4 c; uniform mat4 M; uniform vec3 N; uniform vec4 T;
layout(location=0) out vec2 uv; layout(location=1) out vec3 pw; layout(location=2) out vec3 n; layout(location=3) out vec4 tg; layout(location=4) out vec4 col;
void main(){ gl_Position=M*vec4(p,1); uv=t; pw=p; n=N; tg=T; col=c; }"""

# ---------------------------------------------------------------- Slang (C API) -> GLSL
_l = ctypes.CDLL(glob.glob(os.path.join(os.path.dirname(slangpy.__file__), "libslang-compiler.so*"))[0], mode=ctypes.RTLD_GLOBAL); V_, C_, I_ = ctypes.c_void_p, ctypes.c_char_p, ctypes.c_int
for n, r, a in (("spCreateSession", V_, [C_]), ("spCreateCompileRequest", V_, [V_]), ("spProcessCommandLineArguments", I_, [V_, ctypes.POINTER(C_), I_]), ("spCompile", I_, [V_]), ("spGetDiagnosticOutput", C_, [V_]), ("spGetEntryPointSource", C_, [V_, I_])): f = getattr(_l, n); f.restype = r; f.argtypes = a
_ses = _l.spCreateSession(None)


# səviyyə: kadr, supersampling, mip meyli (URP: çözünürlük miqyası), teksturanın kiçilməsi (globalTextureMipmapLimit), _BQNear
TIERS = {"low": (960, 540, 1, -1.0, 2), "medium": (1280, 720, 1, -.58, 1), "high": (1600, 900, 2, -1.26, 1)}
TIER = next((a[7:] for a in sys.argv if a.startswith("--tier=")), "high"); W0, H0, SS, MIPB, DIV = TIERS[TIER]


def include(path): return re.sub(r"#include.*", "", re.search(r"HLSLINCLUDE(.*?)ENDHLSL", open(path, encoding="utf8").read(), re.S).group(1)).replace("float4 _BQNear;", "cbuffer NearBlock { float4 _BQNear; };")


def glsl(path, defs):
    tmp = "/tmp/surface_preview.hlsl"; open(tmp, "w").write("".join(f"#define {d} 1\n" for d in defs) + f"#define MIPB ({MIPB})\n#define HEIGHT {H0}\n" + MINI + include(path) + WRAP); a = [x.encode() for x in (tmp, "-lang", "hlsl", "-target", "glsl", "-profile", "glsl_450", "-stage", "fragment", "-entry", "frag", "-line-directive-mode", "none")]
    r = _l.spCreateCompileRequest(_ses); _l.spProcessCommandLineArguments(r, (C_ * len(a))(*a), len(a))
    if _l.spCompile(r): sys.exit((_l.spGetDiagnosticOutput(r) or b"").decode()[:3000])
    s = _l.spGetEntryPointSource(r, 0).decode()                            # ayrıca tekstura + sampler -> GL-in birləşik sampler2D-si
    for p, q in ((r"layout\(binding = \d+\)\s*uniform sampler \w+;", ""), (r"layout\(binding = \d+\)\s*uniform texture2D(Array)? (\w+)_0;", r"uniform sampler2D\1 \2;"), (r"sampler2D(Array)?\((\w+?)_0,\s*\w+\)", r"\2"),
                 (r"\bsampler \w+, ", ""), (r"(TownTap_\d\()(?:sampler_\w+, )+", r"\1"), (r"layout\(binding = \d+\)\s*layout\(std140\)", "layout(std140)")): s = re.sub(p, q, s)
    return s


# ---------------------------------------------------------------- teksturalar
ctx = moderngl.create_context(standalone=True, backend="egl", require=430); _t, _p = {}, {}


def astc(d, blk):
    import astc_encoder as A
    c = A.ASTCContext(A.ASTCConfig(A.ASTCProfile.LDR, *blk, 1, 60)); w = A.ASTCSwizzle.from_str("RGBA"); q = c.compress(A.ASTCImage(A.ASTCType.U8, d.shape[1], d.shape[0], 1, data=np.ascontiguousarray(d).tobytes()), w); o = A.ASTCImage(A.ASTCType.U8, d.shape[1], d.shape[0], 1); c.decompress(q, o, w); return np.frombuffer(o.data, np.uint8).reshape(d.shape)


def tex(path, srgb=False, array=False):
    if path in _t: return _t[path]
    im = Image.open(path).convert("RGBA"); im = im if DIV == 1 else Image.merge("RGBA", [c.resize((im.width // DIV, im.height // DIV), Image.BOX) for c in im.split()]); d = astc(np.asarray(im), (5, 5) if array else (6, 6))
    if array: n = d.shape[0]; t = ctx.texture_array((n, n, d.shape[1] // n), 4, np.stack([d[::-1][:, i:i + n] for i in range(0, d.shape[1], n)]).tobytes())
    else: t = ctx.texture(d.shape[1::-1], 4, d[::-1].tobytes(), internal_format=0x8C43 if srgb else 0x8058)
    t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR if TIER == "high" else moderngl.LINEAR_MIPMAP_NEAREST, moderngl.LINEAR); _t[path] = t; return t


# ---------------------------------------------------------------- materiallar
def materials():
    s = open(f"{ROOT}/tools/blender/town/preview.py", encoding="utf8").read(); ns = {}; exec(s[s.index("M = {"):s.index("PLAIN =")], ns); cs = open(f"{ROOT}/Assets/Editor/Setup/TownKit.cs", encoding="utf8").read()
    lst = lambda n: re.findall(r'"(\w+)"', re.search(n + r" = \{(.*?)\}", cs).group(1)); G, S = lst("Grain"), lst("Masonry"); F = {}
    for n, b in re.findall(r'\["(\w+)"\] = new Fine \{(.*?)\}', cs):
        num = lambda k, d: float((re.search(rf"\b{k} = ([\d.]+)", b) or [0, d])[1]); rows = re.search(r"Vector4\((.*?)\)", b); F[n] = (G.index(re.search(r'grain = "(\w+)"', b)[1]), num("k", 1), num("vary", 0), [float(x.strip("f ")) for x in rows[1].split(",")] + [0] if rows else [0] * 4, "split = true" in b)
    out = {}
    for n, m in ns["M"].items():
        f, two = F.get(m[0], (3, 1, 0, [0] * 4, False)), len(m) > 3; sm = re.search(rf'x\.name == "{n}"[^;]*?"_Smooth", ([\d.]+)', cs)
        out[n] = dict(a=m[0], b=m[3] if two else None, _BaseColor=(*m[2], 1), _ColorB=(*(m[5] if two else (1, 1, 1)), 1), _ScaleA=1 / m[1], _ScaleB=1 / (m[4] if two else 1), _Dirt=(.0953, .0638, .0432, 1), _ScaleD=2, _Bump=1.2, _Smooth=float(sm[1]) if sm else .22,
                      _DetA=f[0], _DetK=f[1], _StoneK=f[2], _Rows=f[3], _Patch=float(f[4]), _DetB=F.get(m[3], (1,))[0] if two else 1, _Stone=S.index(m[0]) if m[0] in S else -1, _Wet={"M_TownGround": 1, "M_TownAsphalt": 1, "M_TownPave": .8}.get(n, 0))
    return out


def near():
    """_BQNear: TownSurface.cs-dəki Near cədvəlindən."""
    if TIER == "high": return [0] * 4
    cs = open(f"{ROOT}/Assets/Scripts/World/TownSurface.cs", encoding="utf8").read(); v = [[float(x.strip(" f")) for x in g.split(",")] for g in re.findall(r"new Vector3\((.*?)\)", cs)][("low", "medium").index(TIER)]; return [v[0], 1 / v[1], 512 // DIV, v[2]]


def layout(path):
    o, L = 0, {}
    for ty, ns in re.findall(r"(float4|half4|float|half)\s+([^;]+);", re.sub(r"//.*", "", re.search(r"CBUFFER_START\(UnityPerMaterial\)(.*?)CBUFFER_END", open(path, encoding="utf8").read(), re.S).group(1))):
        n = 4 if ty.endswith("4") else 1
        for q in ns.split(","):
            if n == 4: o = (o + 3) // 4 * 4
            L[q.strip()] = (o, n); o += n
    return L


# ---------------------------------------------------------------- səhnə: 24 m divar və ya döşəmə, nöqtə rəngi kit.py-dəki kimi seyrək şəbəkədə
def noise(x, y, s): g = np.random.default_rng(s).random((64, 64)); x, y = x % 64, y % 64; i, j = np.floor(x).astype(int), np.floor(y).astype(int); u, v = x - i, y - j; u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v); G = lambda a, b: g[b % 64, a % 64]; return (G(i, j) * (1 - u) + G(i + 1, j) * u) * (1 - v) + (G(i, j + 1) * (1 - u) + G(i + 1, j + 1) * u) * v


def grid(wall, pl):
    A, B = np.meshgrid(np.arange(-12, 12.01, .7 if wall else 1), np.arange(0, 8, .7) if wall else np.arange(-24, 8.01, 1)); Z = A * 0
    if wall: P, R, G = (A, B, Z), pl + (noise(A / 2.2 + 9, B / 2.2 + 7, 1) - .5) * 1.5, .75 * np.exp(-B / .8) + .25 * noise(A / 1.4 + 20, B / 1.4, 4)
    else: P, R, G = (A, Z, B), pl + (noise(A / 2.4 + 9, B / 2.4 + 30, 1) - .5) * 1.3, .1 + .45 * noise(A / 1.9 + 9, B / 1.9 + 40, 6)
    h, w = A.shape; i = np.arange(h * w).reshape(h, w); I = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[:-1, :-1], i[1:, 1:], i[1:, :-1]], -1); return np.dstack([*P, A, B, np.clip(R, 0, 1), np.clip(G, 0, 1), Z + 1, Z]).astype("f4"), I.astype("i4")


def camera(eye, at, fov, asp):
    eye, at = np.array(eye, float), np.array(at, float); f = at - eye; f /= np.linalg.norm(f); s = np.cross(f, (0, 1, 0)); s /= np.linalg.norm(s); V = np.eye(4); V[0, :3], V[1, :3], V[2, :3] = s, np.cross(s, f), -f; V[:3, 3] = -V[:3, :3] @ eye
    t = 1 / np.tan(np.radians(fov) / 2); P = np.zeros((4, 4)); P[0, 0], P[1, 1], P[2, 2], P[2, 3], P[3, 2] = t / asp, t, 200.05 / -199.95, 20 / -199.95, -1; return (P @ V).astype("f4")


LW = [((-1.6, 3.3, 1.4), (2.6, 1.9, 1.15)), ((5.5, 3.4, 2.2), (3, 2.2, 1.3))]; LG = [((-1.5, 3.6, -5), (5.5, 4.0, 2.4)), ((3.5, 3.6, -13), (6.5, 4.7, 2.8)), ((2.5, 3.0, 1.5), (2.2, 1.6, 1.0))]; LF = [((-4, 3.3, 4), (20, 14, 8)), ((7, 3.4, 5), (16, 11, 6))]
VIEWS = {"along": ((-7.5, 1.6, 1.1), (0, 1.5, -.35), LW), "edge1": ((-1.5, 1.5, 1.0), (-1.75, 1.45, 0), LW), "wall1": ((.3, 1.5, 1.0), (-.15, 1.45, 0), LW), "wall3": ((1.2, 1.6, 3), (-.2, 1.6, 0), LW), "wall10": ((3, 1.7, 9.5), (-1.5, 2.4, 0), LW), "far": ((2, 1.7, 15), (0, 3.6, 0), LF),
         "floor1": ((0, 1.0, .6), (0, 0, -.1), LG), "floor3": ((0, 1.65, 1), (0, 0, -1.6), LG), "floor10": ((0, 1.65, 2), (0, .6, -8), LG)}


def draw(shader, mode, m, view, pl, art, res, W=W0, H=H0):
    """Səviyyənin öz kadrı (High: 900p, 2x supersampling; Low/Medium: telefondakı kimi böyüdülür). 1 və 3 m-də kadrın ortası 1:1 kəsilir, uzaqda bütöv kadr kiçildilir."""
    eye, at, lamps = VIEWS[view]; wall = not view.startswith("floor"); key = (shader, mode, bool(m["b"]))
    if key not in _p: _p[key] = ctx.program(vertex_shader=VERT, fragment_shader=glsl(shader, (["_TWO_LAYER"] if m["b"] else []) + {"old": ["OLD"], "hq": ["_BQ_SURF_HQ"]}.get(mode, [])))
    pr = _p[key]; fb = ctx.framebuffer([ctx.texture((W * SS, H * SS), 4)], ctx.depth_renderbuffer((W * SS, H * SS))); fb.use(); ctx.enable(moderngl.DEPTH_TEST); fb.clear(.01, .012, .018, 1); v, i = grid(wall, pl)
    va = ctx.vertex_array(pr, [(ctx.buffer(v.reshape(-1, 9).tobytes()), "3f 2f 4f", "p", "t", "c")], ctx.buffer(i.tobytes())); pr["M"].write(camera(eye, at, 52, W / H).T.tobytes()); pr["N"].value, pr["T"].value = ((0, 0, 1), (1, 0, 0, 1)) if wall else ((0, 1, 0), (1, 0, 0, -1)); keep = []
    for j, b in enumerate([pr[n] for n in pr if isinstance(pr[n], moderngl.UniformBlock)]):
        d = np.zeros(b.size // 4, "f4")
        if "PerMaterial" in b.name:
            for q, (o, n) in layout(shader).items(): d[o:o + n] = m.get(q, 0)
        elif "Near" in b.name: d[:4] = near()
        else:
            d[:3] = eye; v = np.array(at, float) - eye; d[36:39] = v / np.linalg.norm(v)
            for k, (p, c) in enumerate(lamps): d[4 + k * 4:7 + k * 4] = p; d[20 + k * 4:23 + k * 4] = c
        keep.append(ctx.buffer(d.tobytes())); keep[-1].bind_to_uniform_block(j); b.binding = j
    def find(n): return next(f"{d}/{n}.png" for d in (art[:1] if mode == "old" else art[::-1]) if os.path.exists(f"{d}/{n}.png"))
    j = 0
    for n, f in (("_BaseMap", lambda: tex(find(f"T_{m['a']}_AH"), True)), ("_BumpMap", lambda: tex(find(f"T_{m['a']}_N"))), ("_MapB", lambda: tex(find(f"T_{m['b']}_AH"), True)), ("_BumpB", lambda: tex(find(f"T_{m['b']}_N"))), ("_BQDetail", lambda: tex(res + "/T_TownDetail.png", array=True)), ("_BQStone", lambda: tex(res + "/T_TownStone.png", array=True))):
        if n in pr: f().use(j); pr[n].value = j; j += 1
    va.render(); im = Image.frombytes("RGBA", (W * SS, H * SS), fb.color_attachments[0].read()).convert("RGB").transpose(Image.FLIP_TOP_BOTTOM); im = im.resize((W, H), Image.BOX) if TIER == "high" else im.resize((1600, 900), Image.BILINEAR); W, H = 1600, 900; fb.release(); return im.crop((W // 4, H // 4, W * 3 // 4, H * 3 // 4)) if view[-1] in "13" else im.resize((W // 2, H // 2), Image.LANCZOS)


if __name__ == "__main__":
    out, art, res = sys.argv[1], sys.argv[2].split(","), sys.argv[3]; old = next((a[6:] for a in sys.argv if a.startswith("--old=")), None); MT = materials(); rows = []
    for a in sys.argv[4:]:
        if a.startswith("--"): continue
        n, v, *p = a.split(":"); ims = [draw(old if k == "old" else SHADER, k, MT[n], v, float(p[0]) if p else .45, art, res) for k in (["old"] if old else ["low"]) + (["hq"] if TIER == "high" else ["low"] if old else [])]; r = Image.new("RGB", (sum(i.width for i in ims) + 6, ims[0].height), (0, 0, 0))
        for k, i in enumerate(ims): r.paste(i, (k * (i.width + 6), 0))
        ImageDraw.Draw(r).text((8, 8), f"{n}  {v}   {f'evvel | sonra ({TIER})' if old else TIER}", fill=(255, 255, 0)); rows.append(r); print(a, flush=True)
    o = Image.new("RGB", (rows[0].width, sum(r.height + 6 for r in rows))); y = 0
    for r in rows: o.paste(r, (0, y)); y += r.height + 6
    o.save(out, quality=90)
