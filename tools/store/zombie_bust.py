# Karantin Azərbaycan - ikon və banner üçün zombi büstü (Blender, bpy). Model və poza private repodan z/ qovluğuna çəkilir:
#   python3 zombie_bust.py m=Zombie_Romero a=Zombie@Scream yaw=16 pitch=-4 d=0.62 cu=0.09 f=30 o=fg.png res=1296 s=96 key=34 rim=80 rim2=46 under=8
import bpy,sys,math,mathutils
from mathutils import Vector
a=dict(x.split("=",1) for x in sys.argv[1:])
name,anim,frame,out,res,smp=a["m"],a["a"],int(a["f"]),a["o"],int(a.get("res",512)),int(a.get("s",32))
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
bpy.ops.import_scene.fbx(filepath=f"z/{name}.fbx")
arm=[o for o in sc.objects if o.type=='ARMATURE'][0]
before=set(bpy.data.actions)
bpy.ops.import_scene.fbx(filepath=f"z/{anim}.fbx")
act=[x for x in bpy.data.actions if x not in before][0]
for o in list(sc.objects):
    if o.type=='ARMATURE' and o!=arm: bpy.data.objects.remove(o)
pre=arm.pose.bones[0].name.split(":")[0]
for c in act.layers[0].strips[0].channelbags[0].fcurves: c.data_path=c.data_path.replace("mixamorig:",pre+":")
arm.animation_data_create(); arm.animation_data.action=act; arm.animation_data.action_slot=act.slots[0]
sc.frame_set(frame); bpy.context.view_layer.update()
hb=[b for b in arm.pose.bones if b.name.endswith("Head")][0]
hp=arm.matrix_world@hb.head; ht=arm.matrix_world@hb.tail
up=(ht-hp).normalized()
fwd=(arm.matrix_world.to_3x3()@hb.matrix.to_3x3()@Vector((0,0,1))).normalized()
print("head",hp[:],"up",up[:],"fwd",fwd[:])
# materiallar: parıltı az, dəri tünd
for m in bpy.data.materials:
    if not m.node_tree: continue
    b=[n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED']
    if b: b[0].inputs["Roughness"].default_value=0.5 if not b[0].inputs["Roughness"].links else b[0].inputs["Roughness"].default_value
c=hp+up*float(a.get("cu",0.11))+fwd*0.05
def light(kind,pos,col,power,size=0.3,spot=None):
    l=bpy.data.lights.new("l",kind); l.color=col; l.energy=power
    if kind=='AREA': l.size=size
    o=bpy.data.objects.new("l",l); o.location=pos; sc.collection.objects.link(o)
    o.rotation_euler=(c-Vector(pos)).to_track_quat('-Z','Y').to_euler(); return o
side=fwd.cross(up).normalized()
yaw=float(a.get("yaw",18)); pitch=float(a.get("pitch",-6)); dist=float(a.get("d",1.1)); 
v=fwd.copy(); v.rotate(mathutils.Quaternion(up,math.radians(yaw))); v.rotate(mathutils.Quaternion(side,math.radians(pitch)))
wu=Vector((0,0,1))
cam=bpy.data.cameras.new("c"); cam.lens=float(a.get("lens",60)); co=bpy.data.objects.new("c",cam); co.location=c+v*dist; sc.collection.objects.link(co); sc.camera=co
co.rotation_euler=(c-co.location).to_track_quat('-Z','Y').to_euler()
if "roll" in a: co.rotation_euler.rotate_axis('Z',math.radians(float(a["roll"])))
right=(co.matrix_basis.to_3x3() if False else co.rotation_euler.to_matrix())@Vector((1,0,0)); upc=co.rotation_euler.to_matrix()@Vector((0,1,0)); vc=v
K=float(a.get("key",18))
light('AREA',c+vc*0.9+right*-0.5+upc*0.7,(1.0,0.86,0.66),K,0.35)            # əsas: isti
light('AREA',c-vc*0.55+right*0.75+upc*0.25,(1.0,0.10,0.05),float(a.get("rim",70)),0.3)       # qırmızı kənar
light('AREA',c-vc*0.55-right*0.8+upc*0.35,(0.25,0.75,0.55),float(a.get("rim2",30)),0.3)        # yaşılımtıl kənar
light('AREA',c+vc*0.6-upc*0.8,(1.0,0.2,0.1),float(a.get("under",5)),0.4)
w=bpy.data.worlds.new("w"); sc.world=w; w.use_nodes=True; w.node_tree.nodes["Background"].inputs[0].default_value=(0.02,0.03,0.03,1); w.node_tree.nodes["Background"].inputs[1].default_value=0.4
sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=smp; sc.cycles.use_denoising=True; sc.cycles.use_adaptive_sampling=True
sc.render.resolution_x=sc.render.resolution_y=res; sc.render.film_transparent=True
sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - High Contrast' if 'AgX - High Contrast' in [l.name for l in type(sc.view_settings).bl_rna.properties['look'].enum_items] else 'None'
import os; sc.render.filepath=os.path.abspath(out); sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'
bpy.ops.render.render(write_still=True)
