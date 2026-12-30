# FBX -> npz (Unity oxları): meshlər (dünya), sümüklər, çəkilər
import bpy, sys, numpy as np, json
from mathutils import Matrix
src, out = sys.argv[-2], sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False, ignore_leaf_bones=False, automatic_bone_orientation=False)
C = np.array([[-1,0,0],[0,0,1],[0,-1,0]],float)      # blender -> unity
D = {}; meta = dict(objs=[], bones=[])
dg = bpy.context.evaluated_depsgraph_get()
arm = next((o for o in bpy.data.objects if o.type=='ARMATURE'), None)
if arm:
    names=[b.name for b in arm.data.bones]
    for b in arm.data.bones:
        m = np.array(arm.matrix_world @ b.matrix_local)
        meta['bones'].append(dict(n=b.name.split(':')[-1], p=names.index(b.parent.name) if b.parent else -1, pos=(C@m[:3,3]).tolist()))
for o in bpy.data.objects:
    if o.type!='MESH': continue
    me=o.data; me.calc_loop_triangles()
    mw=np.array(o.matrix_world)
    v=np.array([x.co[:] for x in me.vertices]); v=(v@mw[:3,:3].T+mw[:3,3])@C.T
    f=np.array([t.vertices[:] for t in me.loop_triangles]); f=f[:,::-1] if np.linalg.det(C@mw[:3,:3])<0 else f
    mi=np.array([t.material_index for t in me.loop_triangles])
    uv=np.zeros((len(f),3,2))
    if me.uv_layers:
        L=me.uv_layers[0].data; uv=np.array([[L[l].uv[:] for l in t.loops] for t in me.loop_triangles]); 
        if np.linalg.det(C@mw[:3,:3])<0: uv=uv[:,::-1]
    i=len(meta['objs']); D[f'v{i}']=v; D[f'f{i}']=f; D[f'm{i}']=mi; D[f'uv{i}']=uv
    rec=dict(n=o.name, mats=[(m.name if m else '') for m in me.materials], org=(C@mw[:3,3]).tolist(), parent=o.parent.name if o.parent else '')
    if arm and o.vertex_groups:
        gn=[g.name.split(':')[-1] for g in o.vertex_groups]; bn=[b['n'] for b in meta['bones']]
        W=np.zeros((len(v),4)); I=np.zeros((len(v),4),int)
        for k,x in enumerate(me.vertices):
            g=sorted([(q.weight,bn.index(gn[q.group])) for q in x.groups if gn[q.group] in bn],reverse=True)[:4]
            s=sum(a for a,_ in g) or 1
            for j,(a,b) in enumerate(g): W[k,j]=a/s; I[k,j]=b
        D[f'w{i}']=W; D[f'i{i}']=I; rec['skin']=1
    meta['objs'].append(rec)
D['meta']=np.array(json.dumps(meta)); np.savez(out,**D)
for r,i in zip(meta['objs'],range(99)): print(r['n'],r['mats'],D[f'v{i}'].min(0).round(3),D[f'v{i}'].max(0).round(3),len(D[f'f{i}']),r['parent'],np.round(r['org'],3))
print([b['n'] for b in meta['bones']][:80])
