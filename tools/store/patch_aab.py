"""Hazır AAB-ın ikonunu və versionCode-unu dəyişir (yenidən yığmadan), sonra jarsigner ilə yükləmə açarı ilə imzalamaq lazımdır.
   python3 patch_aab.py giriş.aab çıxış.aab <köhnə versionCode> <yeni>  (ikon: private Assets/Art/Icon, /tmp/pw worktree)"""
import zipfile, sys, io
from PIL import Image
src, dst, old, new = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); I="/tmp/pw/Assets/Art/Icon/"
def png(f, s):
    b=io.BytesIO(); Image.open(I+f).convert("RGBA").resize((s,s),Image.LANCZOS).save(b,"PNG",compress_level=9); return b.getvalue()
R={"base/res/mipmap-mdpi-v4/ic_launcher_background.png":png("ic_bg.png",432),"base/res/mipmap-mdpi-v4/ic_launcher_foreground.png":png("ic_fg.png",432),"base/res/mipmap-mdpi-v4/app_icon.png":png("ic_full.png",192)}
def ver(b,name):
    # protobuf: versionCode atributu - value sətri "49" (field 3) və kompilyasiya olunmuş int (Primitive.int_decimal_value)
    n=0; i=0
    while (i:=b.find(b"versionCode",i))>=0:
        seg=b[i:i+60]; j=seg.find(b"\x1a\x02"+str(old).encode())
        if j<0: print(name,'başqa yer:',b[i-60:i+50]); i+=11; continue
        k=seg.find(bytes([0x30,old]),j) if seg.find(bytes([0x30,old]),j)>0 else -1
        print(name,"versionCode",seg.hex()); n+=1
        s2=seg[:j]+b"\x1a\x02"+str(new).encode()+seg[j+4:]
        assert k>0; s2=s2[:k]+bytes([0x30,new])+s2[k+2:]
        b=b[:i]+s2+b[i+60:]; i+=60
    return b,n
a=zipfile.ZipFile(src); o=zipfile.ZipFile(dst,"w"); used=set()
for e in a.infolist():
    if e.filename.startswith("META-INF/") and e.filename.split("/")[-1].split(".")[-1] in("SF","RSA","MF","EC","DSA"): continue
    d=a.read(e)
    if e.filename in R: print(e.filename,len(d),"->",len(R[e.filename])); d=R[e.filename]; used.add(e.filename)
    if e.filename.endswith("manifest/AndroidManifest.xml"): d,n=ver(d,e.filename); print(e.filename,"dəyişdi",n)
    z=zipfile.ZipInfo(e.filename,e.date_time); z.compress_type=e.compress_type; z.external_attr=e.external_attr; o.writestr(z,d,compresslevel=6)
o.close(); assert used==set(R),used
