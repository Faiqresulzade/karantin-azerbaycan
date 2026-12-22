# Google Play banneri (1024x500), üç dildə. İşə salma: icon.py-dən sonra, eyni qovluqda (BigShouldersStencil-Black.ttf, BarlowCondensed-SemiBold.ttf lazımdır).
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import icon as comp
W,H=2048,1000
bg=comp.background(W,H,W*0.735,H*0.42,H*0.40,(W*0.515,H*0.13,H*0.44)).convert("RGBA")
z=comp.zombie(1.02); z=z.resize((int(z.width*0.86),int(z.height*0.86)),Image.LANCZOS)
a=np.asarray(z,np.float32).copy(); w=a.shape[1]; fade=np.ones(w,np.float32); fade[int(w*0.9):]=np.linspace(1,0,w-int(w*0.9)); a[...,3]*=fade; z=Image.fromarray(a.astype(np.uint8))
bg.alpha_composite(z,(int(W*0.735-z.width*0.505),H-z.height+30))
# sol tərəf qaralır - başlıq oxunsun
g=np.zeros((H,W,4),np.float32); x=np.linspace(0,1,W); k=np.clip((0.50-x)/0.36,0,1)**0.8; g[...,3]=(k*200)[None,:]; g[...,:3]=np.array([9,10,9]); bg.alpha_composite(Image.fromarray(g.astype(np.uint8)))
d=ImageDraw.Draw(bg)
f1=ImageFont.truetype("BigShouldersStencil-Black.ttf",232); f2=ImageFont.truetype("BigShouldersStencil-Black.ttf",182); f3=ImageFont.truetype("BarlowCondensed-SemiBold.ttf",58)
x0=110
def tw(t,f): b=d.textbbox((0,0),t,font=f); return b[2]-b[0]
T1,T2="KARANTİN","AZƏRBAYCAN"
s1=tw(T1,f1); f2=ImageFont.truetype("BigShouldersStencil-Black.ttf",int(182*s1/tw(T2,ImageFont.truetype("BigShouldersStencil-Black.ttf",182))))
def shadow(xy,t,f,col):
    sh=Image.new("RGBA",bg.size,(0,0,0,0)); ImageDraw.Draw(sh).text((xy[0]+6,xy[1]+8),t,font=f,fill=(0,0,0,230)); bg.alpha_composite(sh.filter(ImageFilter.GaussianBlur(9))); ImageDraw.Draw(bg).text(xy,t,font=f,fill=col)
y=262
shadow((x0,y),T1,f1,(236,230,214,255)); b=d.textbbox((x0,y),T1,font=f1); y2=b[3]+22
b0=d.textbbox((0,0),T2,font=f2); shadow((x0,y2-b0[1]),T2,f2,(224,180,90,255)); y3=y2+b0[3]-b0[1]+34
for i,c in enumerate(((0,181,226),(239,51,64),(80,158,47))): d.rectangle([x0+i*96,y3,x0+i*96+92,y3+10],fill=c)
import sys
for lang,t in (("az","Zombi dalğalarına qarşı sağ qal"),("tr","Zombi dalgalarına karşı hayatta kal"),("en","Survive the zombie waves")):
    im=bg.copy(); ImageDraw.Draw(im).text((x0,y3+30),t,font=f3,fill=(236,230,214,235)); im.convert("RGB").resize((1024,500),Image.LANCZOS).save(f"feature_{lang}.png")
