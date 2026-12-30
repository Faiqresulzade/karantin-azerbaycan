import subprocess,json,film,os; from PIL import Image
ks='kamran rauf tural elchin aysel leyla nigar sevda'.split(); W,H=800,360; S=Image.new('RGB',(W*4,H*len(ks)))
for y,k in enumerate(ks):
    film.ARMS=k; os.environ['ARMS']=k; x=0
    for w,c,ix in (('ko9','0.05:frag',(0,)),('xezer','0.05:frag',(1,14)),('xezer','0.05:slash',(4,))):
        subprocess.run(['dotnet','v.dll',w,'0.7',c,'30'],check=True); F=json.load(open('out.json'))
        for i in ix: S.paste(film.cap(film.frame(F[i],W,H),k),(x*W,y*H)); x+=1
S.save('t_all.jpg',quality=88)
