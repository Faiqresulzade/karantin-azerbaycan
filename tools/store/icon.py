# Karantin Azərbaycan - tətbiqin ikonu: arxa fon (Qız qalası silueti, qırmızı ay) + Blender-də çəkilmiş zombi (fg.png, zombie_bust.py).
# Çıxış: ic_bg.png + ic_fg.png (adaptiv ikonun iki qatı), icon512.png (Google Play və köhnə launcher-lər). Private repoda Assets/Art/Icon.
import numpy as np, math, random
from PIL import Image, ImageDraw, ImageFilter, ImageChops
N=1296
rng=np.random.default_rng(7)
def radial(w,h,cx,cy,r,p=2.0):
    y,x=np.mgrid[0:h,0:w].astype(np.float32); d=np.sqrt((x-cx)**2+(y-cy)**2)/r
    return np.clip(1-d,0,1)**p
def smooth_noise(w,h,cells,seed):
    r=np.random.default_rng(seed); out=np.zeros((h,w),np.float32); amp=1; tot=0
    for k in range(5):
        c=cells*(2**k); g=Image.fromarray((r.random((max(2,int(c*h/w)),c))*255).astype(np.uint8)).resize((w,h),Image.BICUBIC)
        out+=np.asarray(g,np.float32)/255*amp; tot+=amp; amp*=0.5
    return out/tot
def background(w,h,cx,cy,R,tower):
    y=np.linspace(0,1,h,dtype=np.float32)[:,None]
    top=np.array([14,20,22],np.float32); mid=np.array([44,14,12],np.float32); bot=np.array([10,8,8],np.float32)
    t=np.where(y<0.62,y/0.62,1.0); base=top*(1-t[...,None])+mid*t[...,None]
    k=np.clip((y-0.62)/0.38,0,1)[...,None]; base=base*(1-k)+bot*k
    img=np.broadcast_to(base,(h,w,3)).copy()
    n=smooth_noise(w,h,4,3)
    glow=radial(w,h,cx,cy,R*2.1,1.6)[...,None]; img+=glow*np.array([150,34,16],np.float32)*(0.55+0.7*n[...,None])
    # solğun qırmızı ay
    yy,xx=np.mgrid[0:h,0:w].astype(np.float32); d=np.sqrt((xx-cx)**2+(yy-cy)**2)
    moon=np.clip((R-d)/3,0,1)[...,None]; tex=smooth_noise(w,h,7,11)[...,None]
    mc=np.array([236,92,44],np.float32)*(0.62+0.55*tex); img=img*(1-moon*0.92)+mc*moon*0.92
    # duman zolaqları
    f=smooth_noise(w,h,3,21); img=img*(0.82+0.36*f[...,None])
    im=Image.fromarray(np.clip(img,0,255).astype(np.uint8))
    # Qız qalası: silindr, mazğallar, sağda çıxıntı (kontrfors)
    tx,tw,ty=tower; S=2; m=Image.new("L",(w*S,h*S),0); d2=ImageDraw.Draw(m)
    X=lambda v:int(v*S)
    d2.polygon([(X(tx-tw*0.5),X(ty)),(X(tx+tw*0.5),X(ty)),(X(tx+tw*0.56),X(h)),(X(tx-tw*0.56),X(h))],fill=255)
    cr=9
    for i in range(cr):
        a=tx-tw*0.52+tw*1.04*i/cr; d2.rectangle([X(a),X(ty-tw*0.075),X(a+tw*1.04/cr*0.62),X(ty+4)],fill=255)
    d2.rectangle([X(tx-tw*0.53),X(ty),X(tx+tw*0.53),X(ty+tw*0.05)],fill=255)
    d2.polygon([(X(tx+tw*0.45),X(ty+tw*0.10)),(X(tx+tw*0.74),X(ty+tw*0.14)),(X(tx+tw*0.80),X(h)),(X(tx+tw*0.45),X(h))],fill=255)
    # uzaq damlar
    r=random.Random(5); a=0
    while a<w:
        b=r.randint(int(w*0.05),int(w*0.12)); hh=h*(0.80-r.random()*0.07); d2.rectangle([X(a),X(hh),X(a+b),X(h)],fill=255); a+=b
    m=m.resize((w,h),Image.LANCZOS)
    sil=Image.new("RGB",(w,h),(13,9,9)); im.paste(sil,(0,0),m)
    # qala üzərində üfüqi hörgü kəmərləri və iki pəncərə
    ov=Image.new("RGBA",(w,h),(0,0,0,0)); o=ImageDraw.Draw(ov)
    yb=ty+tw*0.12
    while yb<h: o.line([(tx-tw*0.52,yb),(tx+tw*0.52,yb)],fill=(120,34,20,60),width=max(2,int(tw*0.012))); yb+=tw*0.115
    for (fx,fy) in ((-0.12,0.42),(0.16,0.86)): o.rounded_rectangle([tx+tw*fx-tw*0.03,ty+tw*fy,tx+tw*fx+tw*0.03,ty+tw*fy+tw*0.12],tw*0.02,fill=(255,150,60,235))
    im.paste(ov,(0,0),ov)
    fog=radial(w,h,w*0.5,h*1.02,h*0.62,1.3)[...,None]*np.array([96,26,14],np.float32)*(0.5+0.8*smooth_noise(w,h,5,33)[...,None])
    im=Image.fromarray(np.clip(np.asarray(im,np.float32)+fog*0.75,0,255).astype(np.uint8))
    return im
def zombie(scale,eye=True):
    z=Image.open("fg.png").convert("RGBA"); a=np.asarray(z,np.float32).copy()
    rgb=a[...,:3]/255; rgb=np.clip((rgb*1.22)**0.90,0,1)
    # baş yarası solğunlaşır (mağaza ikonunda qan az)
    H=a.shape[0]; yy,xx=np.mgrid[0:H,0:H].astype(np.float32)
    w=np.clip(1-np.hypot((xx-H*0.415)/(H*0.075),(yy-H*0.268)/(H*0.10)),0,1)[...,None]; w=np.clip(w*2.2,0,1)
    g=rgb.mean(-1,keepdims=True); rgb=rgb*(1-w*0.6)+(g*np.array([1.0,0.86,0.74]))*w*0.6
    a[...,:3]=rgb*255; z=Image.fromarray(a.astype(np.uint8))
    if eye:
        s=H; ex,ey=0.360*s,0.413*s; gl=np.zeros((s,s,3),np.float32)
        gl+=radial(s,s,ex,ey,s*0.085,2.2)[...,None]*np.array([255,96,26],np.float32)*1.0
        gl+=radial(s,s,ex,ey,s*0.022,0.9)[...,None]*np.array([255,214,140],np.float32)*1.2
        ex2,ey2=0.545*s,0.455*s; gl+=radial(s,s,ex2,ey2,s*0.055,2.0)[...,None]*np.array([255,70,18],np.float32)*0.8
        gl+=radial(s,s,ex2,ey2,s*0.014,0.9)[...,None]*np.array([255,190,110],np.float32)*1.1
        b=np.asarray(z,np.float32).copy(); al=b[...,3:]/255; b[...,:3]=255-(255-b[...,:3])*(255-np.clip(gl,0,255))/255*1.0
        z=Image.fromarray(np.dstack([np.clip(b[...,:3],0,255),b[...,3]]).astype(np.uint8))
    a=np.asarray(z,np.float32).copy(); q=a.shape[1]; k=int(q*0.88); f=np.ones(q,np.float32); f[k:]=np.linspace(1,0,q-k); a[...,3]*=f; z=Image.fromarray(a.astype(np.uint8))
    return z.resize((int(N*scale),int(N*scale)),Image.LANCZOS)
if __name__=="__main__":
    bg=background(N,N,N*0.55,N*0.42,N*0.25,(N*0.285,N*0.17,N*0.30))
    fg=Image.new("RGBA",(N,N),(0,0,0,0)); z=zombie(0.86); fg.paste(z,(int(N*0.5-z.width*0.505),N-z.height+int(N*0.02)),z)
    bg.save("ic_bg.png"); fg.save("ic_fg.png")
    full=bg.convert("RGBA"); full.alpha_composite(fg); full=full.convert("RGB")
    c=int(N*(1-72/108)/2); core=full.crop((c,c,N-c,N-c)); core.resize((512,512),Image.LANCZOS).save("icon512.png")
    s=Image.new("RGB",(1500,520),(40,40,40)); s.paste(full.resize((512,512)),(4,4)); s.paste(core.resize((512,512)),(520,4))
    for i,(k,sh) in enumerate(((192,'c'),(96,'c'),(48,'c'),(192,'r'))):
        t=core.resize((k,k),Image.LANCZOS); m=Image.new("L",(k*4,k*4),0); d=ImageDraw.Draw(m); (d.ellipse if sh=='c' else (lambda b,fill:d.rounded_rectangle(b,k*0.9,fill=fill)))([0,0,k*4-1,k*4-1],fill=255); m=m.resize((k,k),Image.LANCZOS)
        s.paste(t,(1060+(i%2)*210,10+(i//2)*220),m)
    s.save("s3.jpg",quality=90)
