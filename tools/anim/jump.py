import json,subprocess,numpy as np,movie
from render import load
def run(w,d,c,fps=60):
    subprocess.run(['dotnet','v.dll',w,str(d),c,str(fps)],check=True); return json.load(open('out.json'))
m,_=load('kamran'); bn=[b['n'] for b in m['bones']]; L,R=bn.index('LeftHand'),bn.index('RightHand')
def ang(a,b): return np.degrees(2*np.arccos(np.clip(abs((a*b).sum(-1)),0,1)))
for t,w,d,c in movie.S+[('ləğv','xezer',2,'0.1:reload:1,1.0:cancel'),('ləğv+bıçaq','ko9',2,'0.1:reload:1,1.0:cancel,1.0:slash'),('mina','xezer',1.2,'0.1:place'),('qaçış+bıçaq','xezer',1.5,'0:walk:7.1,0:sprint:1,0.6:slash'),('qaçış+doldurma','xezer',3,'0:walk:7.1,0:sprint:1,0.5:reload:1,1.5:cancel')]:
    F=run(w,d,c); G=np.array([[p for p in f['p'] if p[0]==w][0][2] for f in F]); B=np.array([f['b'] for f in F]); out=[]
    for n,X in (('silah',G),('sol əl',B[:,L]),('sağ əl',B[:,R])):
        dp=np.linalg.norm(np.diff(X[:,:3],axis=0),axis=1)*100; da=ang(X[1:,3:7],X[:-1,3:7]); vis=X[1:,1]/np.maximum(X[1:,2],.05)>-.55
        i=(dp*vis).argmax(); j=(da*vis).argmax(); out.append(f"{n} {dp[i]:.1f}sm@{(i+1)/60:.2f} {da[j]:.0f}°@{(j+1)/60:.2f}")
    print(f"{t} {w}: "+' | '.join(out))
