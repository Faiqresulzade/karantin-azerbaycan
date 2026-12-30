"""render.py <out.json> <şəkil> [sütun] [hər neçə kadr] [W] : kadr vərəqi və ya mp4"""
import sys, json, numpy as np, ctypes, subprocess
from PIL import Image, ImageDraw
L=ctypes.CDLL('./rast.so'); fp=ctypes.POINTER(ctypes.c_float); ip=ctypes.POINTER(ctypes.c_int)
def P(a): return a.ctypes.data_as(fp if a.dtype==np.float32 else ip)
C={}; RAW={}
COL={'M_W_KnifeSurvival_0':(.42,.42,.44),'WPNM_MK2Grenade':(.27,.31,.2),'WPNM_AKM':(.3,.27,.25),'M_W_Pistol1911_0':(.33,.33,.36),'M_W_Pistol1911_1':(.35,.22,.13),'knuckles':(.6,.48,.25)}
def gear(v,f,m):
    # yalnız yuxarı qolda duran ayrıca hissələr (yastıq, kisə, qayış): dirsəyə çatmayan adacıqlar
    el=abs(next(b['pos'][0] for b in m['bones'] if b['n']=='RightForeArm')); _,inv=np.unique(np.round(v,4),axis=0,return_inverse=True); inv=inv.ravel(); lab=np.arange(inv.max()+1); t=inv[f]
    while True:
        mn=lab[t].min(1); new=lab.copy(); [np.minimum.at(new,t[:,j],mn) for j in range(3)]; new=new[new]
        if (new==lab).all(): break
        lab=new
    mx=np.zeros(len(lab)); np.maximum.at(mx,lab[inv],np.abs(v[:,0])); return mx[lab[t[:,0]]]<el+.10
def load(k):
    if k in C: return C[k]
    d=RAW[k]=np.load(f'npz/{k}.npz'); m=json.load(open(f'npz/{k}.json')); r=[]
    for i,o in enumerate(m['objs']):
        v=d[f'v{i}'].astype(np.float32); f=d[f'f{i}'].astype(np.int32); mi=d[f'm{i}']
        if 'skin' in o:
            bn=[b['n'] for b in m['bones']]; arm=np.array([('Arm' in n or 'Hand' in n) for n in bn]); keep=(arm[d[f'i{i}']]*d[f'w{i}']).sum(1)>.6; kf=keep[f].all(1)&~gear(v,f,m); f=f[kf]
        col=np.array([COL.get(o['mats'][min(j,len(o['mats'])-1)],(.34,.33,.33) if j%2==0 else (.4,.28,.17)) for j in mi],np.float32) if 'skin' not in o else np.tile(np.array([(.30,.31,.27)],np.float32),(len(f),1))
        pass
        n=np.zeros_like(v); fn=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); [np.add.at(n,f[:,j],fn) for j in range(3)]; n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-9
        r.append(dict(keep=kf if 'skin' in o else None,v=v,f=f,c=col,n=n.astype(np.float32),o=o,W=d[f'w{i}'] if 'skin' in o else None,I=d[f'i{i}'] if 'skin' in o else None))
    C[k]=(m,r); return C[k]
def R(q):
    x,y,z,w=q; return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]],np.float32)
def skin(m,o,b):
    B=np.array(b,np.float32); Rs=np.stack([R(x[3:7]) for x in B]); rest=np.array([x['pos'] for x in m['bones']],np.float32)
    used=np.unique(o['f']); I=o['I'][used]; w=o['W'][used].astype(np.float32); v=o['v'][used]; q=np.einsum('nkab,nkb->nka',Rs[I],v[:,None]-rest[I])+B[I][:,:,:3]
    vv=np.zeros_like(o['v']); vv[used]=(q*w[...,None]).sum(1); nn=np.zeros_like(vv); nn[used]=(np.einsum('nkab,nb->nka',Rs[I],o['n'][used])*w[...,None]).sum(1); return vv,nn
def frame(fr,W,H,arms='kamran',extra=None):
    z=np.zeros(W*H,np.float32); img=np.zeros((H*W,3),np.float32); yy=np.linspace(0,1,H)[:,None,None]; img[:]=((1-yy)*np.array([.33,.36,.42])+yy*np.array([.24,.23,.22])).repeat(W,1).reshape(-1,3); img=np.ascontiguousarray(img)
    f=H*.5/np.tan(np.radians(fr['fov'])*.5); Lt=np.array([-.45,.75,-.48],np.float32); Lt/=np.linalg.norm(Lt)
    def dr(v,n,t,c): v=np.ascontiguousarray(v,np.float32); n=np.ascontiguousarray(n,np.float32); t=np.ascontiguousarray(t,np.int32); c=np.ascontiguousarray(c,np.float32); L.rast(W,H,ctypes.c_float(f),P(v),P(n),P(t),P(c),len(t),P(Lt),P(z),P(img))
    for k,i,T in fr['p']:
        if T[7]==0: continue
        m,r=load(k); o=r[i]; M=R(T[3:7]); org=np.array(o['o']['org'],np.float32); dr((o['v']-org)*T[7]@M.T+np.array(T[:3],np.float32),o['n']@M.T,o['f'],o['c'])
    if fr['b']:
        m,r=load(arms); o=r[0]; B=np.array(fr['b'],np.float32); Rs=np.stack([R(b[3:7]) for b in B]); rest=np.array([b['pos'] for b in m['bones']],np.float32)
        used=np.unique(o['f']); I=o['I'][used]; w=o['W'][used].astype(np.float32); v=o['v'][used]; q=np.einsum('nkab,nkb->nka',Rs[I],v[:,None]-rest[I])+B[I][:,:,:3]; vv=np.zeros_like(o['v']); vv[used]=(q*w[...,None]).sum(1); nn=np.zeros_like(vv); nn[used]=(np.einsum('nkab,nb->nka',Rs[I],o['n'][used])*w[...,None]).sum(1); dr(vv,nn,o['f'],o['c'])
    a=(np.clip(img.reshape(H,W,3),0,1)**.8*255).astype(np.uint8); return Image.fromarray(a)
if __name__=='__main__':
    src,dst=sys.argv[1:3]; cols=int(sys.argv[3]) if len(sys.argv)>3 else 6; st=int(sys.argv[4]) if len(sys.argv)>4 else 1; W=int(sys.argv[5]) if len(sys.argv)>5 else 360; H=int(W*.45/2)*2
    F=json.load(open(src))
    if dst.endswith('.mp4'):
        p=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r','30','-i','-','-pix_fmt','yuv420p','-crf','20',dst],stdin=subprocess.PIPE)
        for f in F: p.stdin.write(frame(f,W,H).tobytes())
        p.stdin.close(); p.wait()
    else:
        F=F[::st]; rows=(len(F)+cols-1)//cols; S=Image.new('RGB',(W*cols,H*rows))
        for i,f in enumerate(F): im=frame(f,W,H); ImageDraw.Draw(im).text((4,2),f['l'],fill=(255,240,90)); S.paste(im,((i%cols)*W,(i//cols)*H))
        S.save(dst,quality=88)
    print(dst,len(F))
