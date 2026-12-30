# movie.py <çıxış.mp4> : bütün hərəkətlər bir videoda
import sys,json,subprocess,film,numpy as np
from concurrent.futures import ProcessPoolExecutor
W,H,FPS=1280,576,60
S=[('Yeriş','xezer',2.2,'0:walk:4.9'),
 ('Qaçış','xezer',2.6,'0:walk:7.1,0.1:sprint:1,2.1:sprint:0,2.1:walk:0'),
 ('Atəş','xezer',1.6,','.join(f'{0.2+i*0.1:.2f}:fire' for i in range(9))),
 ('Nişan','xezer',2.2,'0.2:ads:1,'+','.join(f'{0.8+i*0.1:.2f}:fire' for i in range(7))+',1.7:ads:0'),
 ('Bıçaq','xezer',2.6,'0.2:slash,0.85:chop,1.5:stab'),
 ('Qumbara','xezer',2.3,'0.2:frag,1.2:rel'),
 ('Doldurma','xezer',3.9,'0.2:reload:1'),
 ('Silah dəyişmə','ko9',0.9,'-0.16:switch'),
 ('Doldurma','ko9',2.5,'0.1:reload:1'),
 ('Qaçış','ko9',2.0,'0:walk:7.1,0.1:sprint:1,1.6:sprint:0,1.6:walk:0'),
 ('Atəş','ko9',1.3,'0.2:fire,0.5:fire,0.75:fire,0.95:fire'),
 ('Atəş','abseron12',2.0,'0.3:fire,1.2:fire'),
 ('Doldurma','abseron12',3.4,'0.1:reload:1')]
def job(a):
    t,fr=a; c=fr['cam']; return film.cap(film.frame(fr,W,H,dx=c[0]*13,dy=-c[1]*13-c[2]*260),t).tobytes()
if __name__=='__main__':
    P=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(FPS),'-i','-','-c:v','libx264','-pix_fmt','yuv420p','-crf','21','-preset','medium','-movflags','+faststart',sys.argv[1]],stdin=subprocess.PIPE)
    with ProcessPoolExecutor(2) as ex:
        for t,w,d,c in S:
            subprocess.run(['dotnet','v.dll',w,str(d),c,str(FPS)],check=True); F=json.load(open('out.json'))
            for b in ex.map(job,[(t,f) for f in F],chunksize=8): P.stdin.write(b)
            print(t,w,len(F),flush=True)
    P.stdin.close(); P.wait()
