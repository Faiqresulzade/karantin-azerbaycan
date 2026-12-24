import bpy, sys, os, math, mathutils
A="/tmp/pw/Assets/Imported/Mixamo/"
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=6; s.cycles.use_denoising=False; s.cycles.max_bounces=2
    s.render.resolution_x=200; s.render.resolution_y=230; s.render.film_transparent=False
    w=bpy.data.worlds.new("w"); s.world=w; w.use_nodes=True; w.node_tree.nodes["Background"].inputs[0].default_value=(.5,.55,.6,1)
    s.view_settings.view_transform='Standard'
    s.render.image_settings.file_format='JPEG'
    return s
def imp(p):
    b=set(bpy.data.objects); a=set(bpy.data.actions); bpy.ops.import_scene.fbx(filepath=p); return [o for o in bpy.data.objects if o not in b],[x for x in bpy.data.actions if x not in a]
def run(char, clips, out, fr=(0.05,0.2,0.35,0.5,0.65,0.8,0.95)):
    s=reset(); objs,_=imp(A+"Characters/"+char); arm=[o for o in objs if o.type=='ARMATURE'][0]
    m=bpy.data.materials.new("g"); m.use_nodes=True; m.node_tree.nodes["Principled BSDF"].inputs[0].default_value=(.45,.42,.4,1)
    for o in objs:
        if o.type=='MESH':
            o.data.materials.clear(); o.data.materials.append(m)
    l=bpy.data.objects.new("S",bpy.data.lights.new("S",'SUN')); l.data.energy=3; l.rotation_euler=(0.9,0.2,0.6); s.collection.objects.link(l)
    c=bpy.data.objects.new("C",bpy.data.cameras.new("C")); s.collection.objects.link(c); s.camera=c; c.data.lens=50
    if arm.animation_data is None: arm.animation_data_create()
    for cl in clips:
        ob,ac=imp(A+"Anims/"+cl); act=ac[0]
        for o in ob: bpy.data.objects.remove(o,do_unlink=True)
        arm.animation_data.action=act
        try: arm.animation_data.action_slot=act.slots[0]
        except Exception as e: print("slot",e)
        f0,f1=act.frame_range
        for i,f in enumerate(fr):
            s.frame_set(int(f0+(f1-f0)*f)); bpy.context.view_layer.update()
            hip=arm.matrix_world@arm.pose.bones[[b.name for b in arm.pose.bones if b.name.endswith("Hips")][0]].head
            t=mathutils.Vector((hip.x,hip.y,1.0)); p=t+mathutils.Vector((2.2,-4.0,0.6)); c.location=p; c.rotation_euler=(t-p).to_track_quat('-Z','Y').to_euler()
            n=os.path.basename(cl).split('@')[1][:-4]; s.render.filepath=f"{out}/{os.path.basename(cl).split('@')[0]}_{n}_{int(f*100):02d}.jpg"; bpy.ops.render.render(write_still=True)
        print("OK",cl,f1-f0,flush=True)
if __name__=="__main__":
    k=sys.argv[1]; out="/home/claude/pose/"+k; os.makedirs(out,exist_ok=True)
    if k=="z": run("Zombie_Parasite.fbx",["Zombie/Zombie@"+n+".fbx" for n in "Attack Attack_B Run Running Scream Walking Punching Punching_2 Biting NeckBite Headbutt RunningCrawl Crawl StandUp_3 ReactionHit Dying Death Stumbling".split()]+["Boss/Mutant@Run.fbx"],out)
    if k=="b": run("Boss_FortressGuard_CastleGuard01.fbx",["Boss/Mutant@"+n+".fbx" for n in "JumpAttack Swiping Roaring Punch Run Walking".split()],out)
    if k=="p": run("Player_Kamran_SwatGuy.fbx",["Player/Rifle@"+n+".fbx" for n in "IdleAiming Idle RunForward WalkForward IdleCrouching SprintForward".split()]+["Player/Pistol@Idle.fbx","Player/Pistol@KneelingIdle.fbx"],out,(0.1,0.4,0.7))
