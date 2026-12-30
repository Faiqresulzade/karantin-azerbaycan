# big.py <çıxış> <W> <sütun> [silah|əmrlər|kadr,kadr..]... (60 kadr/san)
import sys,subprocess,json,film; from PIL import Image
out,W,cols=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); H=int(W*.45/2)*2; R=[]
for a in sys.argv[4:]:
    w,c,ix=a.split('|'); ix=[int(x) for x in ix.split(',')]; subprocess.run(['dotnet','v.dll',w,str(max(ix)/60+.05),c,'60'],check=True); F=json.load(open('out.json')); R+=[film.cap(film.frame(F[i],W,H),f"{i/60:.2f}") for i in ix]
S=Image.new('RGB',(W*cols,H*((len(R)+cols-1)//cols)))
for i,r in enumerate(R): S.paste(r,((i%cols)*W,(i//cols)*H))
S.save(out,quality=90); print(S.size)
