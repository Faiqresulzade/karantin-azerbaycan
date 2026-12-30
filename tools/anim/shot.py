# hər silahın doldurması bir sətirdə: python3 shot.py <boş 0/1> silah...
import sys,subprocess,json; sys.path.insert(0,'.'); import render; from PIL import Image,ImageDraw
rows=[]
for k in sys.argv[2:]:
    subprocess.run(['dotnet','v.dll',k,'12',f'0.03:reload:{sys.argv[1]}','30'],check=True,capture_output=True); F=json.load(open('out.json')); 
    import re
    n=int(open('dur.txt').read()); F=F[:n]; ix=[int(i*(n-1)/9) for i in range(10)]; rows.append((k,[(F[i]['l'],render.frame(F[i],320,144)) for i in ix]))
S=Image.new('RGB',(3200,144*len(rows)))
for y,(k,r) in enumerate(rows):
    for x,(l,im) in enumerate(r): ImageDraw.Draw(im).text((3,2),(k+' ' if x==0 else '')+l,fill=(255,240,90)); S.paste(im,(x*320,y*144))
S.save('t_all.jpg',quality=88); print(S.size)
