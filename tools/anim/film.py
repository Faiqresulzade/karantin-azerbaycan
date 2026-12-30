"""film.py <çıxış.mp4|.jpg> : hərəkətlərin teksturalı videosu (oyunun öz kodu ilə hesablanan pozalar)"""
import sys,json,subprocess,ctypes,glob,os,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
import render
L2=ctypes.CDLL('./rast2.so'); P=render.P; T={}
PR=os.environ.get('BQ_PRIV','priv')+'/Assets/'      # şəxsi repodan endirilmiş modellər və teksturalar
def tex(mat,key):
    k=mat
    if k in T: return T[k]
    f=None
    if mat.startswith('M_W_'):
        n=mat[4:]; g=glob.glob(PR+f'Art/Textures/Weapons/*/T_A_{n}_Albedo.png'); f=g[0] if g else None
    elif 'AKM' in mat: f=PR+'Imported/Weapons/ChamferZone/WPNT_AKM_AlbedoTransparency.png'
    elif 'MK2' in mat: f=PR+'Imported/Weapons/ChamferZone/WPNT_MK2Grenade_AlbedoTransparency.png'
    a=(np.asarray(Image.open(f).convert('RGB').resize((1024,1024)),np.float32)/255)**2.2 if f else np.full((2,2,3),.10,np.float32)
    T[k]=np.ascontiguousarray(a,np.float32); return T[k]
ARMS='kamran'; PLAIN=False
CT={'kamran':{'Ch15_body':'Kamran_SwatGuy__file1','Ch15_body1':'Kamran_SwatGuy__file5'},'rauf':{'*':'Rauf_Swat__pasted__file3'},'sevda':{'*':'Sevda_Louise__file1'},'tural':{'*':'Tural_Pete__file1'},'aysel':{'*':'Aysel_Jody__Ch12__mod__V01_01_Ch12_Body_Diffuse_1'},'elchin':{'*':'Elchin_Joe__Ch12__mod__V01_01_Ch12_Body_Diffuse_1'},'leyla':{'*':'Leyla_Suzie__Ch12__mod__V01_01_Ch12_Body_Diffuse_1'},'nigar':{'*':'Nigar_Martha__Ch12__mod__V01_01_Ch12_Body_Diffuse_1'}}
def ctex(a,mt):
    k=a+mt
    if k not in T:
        n=CT[a].get(mt.split('.')[0]) or CT[a].get('*'); T[k]=np.ascontiguousarray((np.asarray(Image.open(f'tex/{n}.png').convert('RGB').resize((1024,1024)),np.float32)/255)**2.2,np.float32)
    return T[k]
GL=np.zeros((2,2,3),np.float32); GL[:]=(.024,.027,.022)
BG={}
def bg(W,H,dx,dy,src='bg.jpg'):
    if src not in BG: BG[src]=Image.open(src).convert('RGB').filter(ImageFilter.GaussianBlur(1.2))
    im=BG[src]; w=im.width*0.86; h=w*H/W; x=(im.width-w)/2+dx; y=(im.height-h)*.45+dy; return (np.asarray(im.crop((int(x),int(y),int(x+w),int(y+h))).resize((W,H)),np.float32)/255)**2.2
def frame(fr,W,H,dx=0,dy=0,ss=2):
    W*=ss;H*=ss; z=np.zeros(W*H,np.float32); img=np.ascontiguousarray(bg(W,H,dx,dy).reshape(-1,3)*.9); f=H*.5/np.tan(np.radians(fr['fov'])*.5); Lt=np.array([-.45,.75,-.48],np.float32); Lt/=np.linalg.norm(Lt)
    def dr(v,n,t,uv,tx,gl,met):
        c=lambda a,d:np.ascontiguousarray(a,d); v,n,t,uv=c(v,np.float32),c(n,np.float32),c(t,np.int32),c(uv,np.float32); fp=ctypes.c_float
        L2.rast2(W,H,fp(f),P(v),P(n),P(t),P(uv),len(t),P(tx),tx.shape[1],tx.shape[0],fp(gl),fp(met),P(Lt),P(z),P(img))
    for k,i,TT in fr['p']:
        if TT[7]==0: continue
        m,r=render.load(k); o=r[i]; M=render.R(TT[3:7]); org=np.array(o['o']['org'],np.float32); v=(o['v']-org)*TT[7]@M.T+np.array(TT[:3],np.float32); n=o['n']@M.T
        d=render.RAW[k]; mi=d[f'm{i}']; uv=d[f'uv{i}']
        for j in np.unique(mi): s=mi==j; mt=o['o']['mats'][min(j,len(o['o']['mats'])-1)]; dr(v,n,o['f'][s],uv[s],tex(mt,k),.55 if 'Knife' in mt or 'Pistol' in mt else .35,.75 if 'Knife' in mt else .45)
    if fr['b']:
        m,r=render.load(ARMS)
        for i,o in enumerate(r):
            if 'skin' not in o['o'] or len(o['f'])==0: continue
            vv,nn=render.skin(m,o,fr['b']); d=render.RAW[ARMS]; keep=o['keep']; mi=d[f'm{i}'][keep]; uv=d[f'uv{i}'][keep]
            for j in np.unique(mi):
                s=mi==j; mt=o['o']['mats'][min(j,len(o['o']['mats'])-1)]; dr(vv,nn,o['f'][s],uv[s],GL if PLAIN else ctex(ARMS,mt),.18,0)
    a=(np.clip(img.reshape(H,W,3),0,1)**(1/2.2)*255).astype(np.uint8); return Image.fromarray(a).resize((W//ss,H//ss),Image.LANCZOS)
F1=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',26)
def cap(im,t): d=ImageDraw.Draw(im); w=d.textlength(t,font=F1); d.rectangle((18,14,34+w,54),fill=(0,0,0)); d.text((26,18),t,font=F1,fill=(240,205,120)); return im
