"""Yoxlama: oyunçunun gəzə bildiyi hər yerdə gözə görünən, amma toxunulmayan (içindən keçilən) şaquli səthlər. Pullu keçidlər açıq sayılır.
   python3 walk.py <xəritə.fbx> <xəritə.json>        (export.py-dən sonra; divar adı çıxsa - səhvdir, xırda əşya və dağıntı kənarı normaldır)
2026-12-31: arxa fon evinin divarı metronun girişini örtürdü, bu yoxlama onu tapır."""
import bpy,sys,json; from mathutils import Vector; from mathutils.bvhtree import BVHTree; from collections import deque
src,js=sys.argv[-2:]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src,use_anim=False); J=json.load(open(js))
def tree(f):
    V=[];F=[];own=[];off=0
    for o in bpy.data.objects:
        if o.type!='MESH' or not f(o.name): continue
        M=o.matrix_world; V+=[M@v.co for v in o.data.vertices]
        for p in o.data.polygons: F.append([off+i for i in p.vertices]); own.append(o.name)
        off+=len(o.data.vertices)
    return BVHTree.FromPolygons(V,F),own
vis,own=tree(lambda n:not n.startswith(('COL_','Bar_','Ground_'))); col,_=tree(lambda n:n.startswith(('COL_','Ground_')))
S=.4; st=next(m for m in J['marks'] if m['name']=='PlayerSpawn_1'); s=Vector((st['x'],st['z'],st['y']+.3))
key=lambda i,j,z:(i,j,round(z/1.5)); D=Vector((0,0,-1)); seen={}; q=deque([(0,0,s.z)]); seen[(0,0,round(s.z/1.5))]=1; H={}; n=0
while q:
    i,j,z=q.popleft(); n+=1
    if n>60000: break
    a=Vector((s.x+i*S,s.y+j*S,z))
    for di,dj in ((1,0),(-1,0),(0,1),(0,-1)):
        d=Vector((di,dj,0)); b=a+d*S
        f=col.ray_cast(b+Vector((0,0,1.0)),D,2.2)
        if f[0] is None: continue
        nz=f[0].z
        if abs(nz-z)>.55 or f[1].z<.5: continue
        side=Vector((-dj,di,0)); blocked=any(col.ray_cast(a+Vector((0,0,h))+side*u,d,S+.3)[0] is not None for h in (.6,1.0,1.5) for u in (-.25,0,.25))
        if blocked: continue
        for h in (.8,1.1,1.5):
            r=vis.ray_cast(a+Vector((0,0,h)),d,S)
            if r[0] is not None and abs(r[1].z)<.6: H.setdefault(own[r[2]],{}).setdefault((round(r[0].x/2)*2,round(r[0].y/2)*2,round(z,0)),[]).append((round(h,1)))
        k=(i+di,j+dj,round(nz/1.5))
        if k not in seen: seen[k]=1; q.append((i+di,j+dj,nz))
print('xana',n)
for o,c in sorted(H.items(),key=lambda x:-sum(len(v) for v in x[1].values())): print(o,sum(len(v) for v in c.values()),[(k,len(v)) for k,v in sorted(c.items(),key=lambda x:-len(x[1]))[:5]])
