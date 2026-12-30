"""Karantin Azərbaycan - hazır massivləri (sims, muzzle, blood, bits) PNG + .meta edir: python3 pack.py <npy qovluğu> <Assets/Resources/FX>
Rəng sRGB kodlanır (import: sRGB, clamp, Android ASTC 6x6, tüstüdə 8x8). Mövcud .meta-nın guid-i saxlanır."""
import sys, os, re, uuid, numpy as np
from PIL import Image
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.maximum(x, 1e-9), 1 / 2.4) - 0.055)
META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
  isReadable: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 1
  spriteMode: 0
  alphaUsage: {alpha}
  alphaIsTransparency: 0
  textureType: 0
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Android
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: {fmt}
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 1
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
src, dst = sys.argv[1:3]; os.makedirs(dst, exist_ok=True); tot = 0
for name, f, fmt in (('T_FxBoom', 'boom', 50), ('T_FxPuff', 'puff', 51), ('T_FxMuzzle', 'mz', 50), ('T_FxBlood', 'blood', 50), ('T_FxBits', 'bits', 50)):
    s = np.load(f'{src}/{f}.npy')
    if f == 'puff':                                                        # toz açıq görünsün; seyrəlmə yavaş getsin (solmanı hissəciyin öz alfası verir, kadrlar yalnız parçalanmanı)
        s[..., 0] = np.clip(s[..., 0] * 1.22, 0, 1)
        for i in range(64):
            c = s[i // 8 * 128:i // 8 * 128 + 128, i % 8 * 128:i % 8 * 128 + 128, 2]; k = np.interp(i, [0, 10, 40, 63], [0.80, 0.86, 0.72, 0.34]) / max(0.02, np.percentile(c, 99.5)); c[:] = np.clip(c * min(k, 6), 0, 1)
    if s.ndim == 2: im = np.repeat(srgb(s)[..., None], 3, -1)
    elif f == 'boom': im = np.dstack([srgb(s[..., 0]), srgb(s[..., 1]), 0 * s[..., 0], np.clip(s[..., 2], 0, 1)])
    else: g = srgb(s[..., 0]); im = np.dstack([g, g, g, np.clip(s[..., 2], 0, 1)])
    p = f'{dst}/{name}.png'; Image.fromarray((im * 255 + 0.5).astype(np.uint8)).save(p, optimize=True); m = p + '.meta'; old = re.search(r'guid: (\w+)', open(m).read()) if os.path.exists(m) else None
    open(m, 'w').write(META.format(guid=old.group(1) if old else uuid.uuid4().hex, alpha=0 if im.shape[-1] == 3 else 1, fmt=fmt)); b = 6 if fmt == 50 else 8; k = ((im.shape[0] + b - 1) // b) ** 2 * 16 * 4 / 3 / 1e6; tot += k
    print(name, im.shape, f'PNG {os.path.getsize(p) / 1e6:.2f} MB, ASTC {k:.2f} MB')
print(f'cəmi {tot:.2f} MB')
