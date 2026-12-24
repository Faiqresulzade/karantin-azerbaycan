import bpy,json,sys,os,math,mathutils
from scenes_poses import reset,imp,A
F={"z0":"Zombie_Romero","z1":"Zombie_Prisoner","z2":"Zombie_Parasite","z3":"Zombie_Zombiegirl","z4":"Zombie_Copzombie","z5":"Zombie_Yaku","fortress_guard":"Boss_FortressGuard_CastleGuard01","kamran":"Player_Kamran_SwatGuy","leyla":"Player_Leyla_Suzie","elchin":"Player_Elchin_Joe","tural":"Player_Tural_Pete","rauf":"Player_Rauf_Swat"}
SC={"z0":.994,"z1":.867,"z2":.867,"z3":.802,"z4":.863,"z5":.854,"fortress_guard":1.11}
V=mathutils.Vector
want=sys.argv[1:]
for sc in json.load(open(os.environ.get("BQ_SCENES","ci/store_scenes.json")))["scenes"]:
    if want and sc["name"] not in want: continue
    s=reset(); s.render.resolution_x=640; s.render.resolution_y=360; s.cycles.samples=10; s.world.node_tree.nodes["Background"].inputs[0].default_value=(.10,.14,.24,1)
    bpy.ops.mesh.primitive_plane_add(size=60); acts={}; tmpl={}
    for a in sc["actors"]:
        objs,_=imp(A+"Characters/"+F[a["k"]]+".fbx"); arm=[o for o in objs if o.type=='ARMATURE'][0]
        for b in arm.pose.bones:
            if ":" in b.name and not b.name.startswith("mixamorig:"): b.name="mixamorig:"+b.name.split(":",1)[1]
        if a["clip"] not in acts:
            grp=a["clip"].split("@")[0]; d={"Zombie":"Zombie","Mutant":"Boss"}.get(grp,"Player")
            ob,ac=imp(A+f"Anims/{d}/{a['clip']}.fbx"); acts[a["clip"]]=ac[0]; ac[0].use_fake_user=True
            for o in ob: bpy.data.objects.remove(o,do_unlink=True)
        act=acts[a["clip"]]; arm.animation_data_create() if arm.animation_data is None else None
        arm.animation_data.action=act; arm.animation_data.action_slot=act.slots[0]
        f0,f1=act.frame_range; s.frame_set(int(f0+(f1-f0)*a["t"])); bpy.context.view_layer.update()
        # poza dondurulur
        pose={b.name:b.matrix_basis.copy() for b in arm.pose.bones}; arm.animation_data_clear()
        for b in arm.pose.bones: b.matrix_basis=pose[b.name]
        bpy.context.view_layer.update(); hb=[b for b in arm.pose.bones if b.name.endswith("Hips")][0]
        hip=arm.matrix_world@hb.head
        e=bpy.data.objects.new("R",None); s.collection.objects.link(e); k=SC.get(a["k"],1)*a.get("s",1)
        yaw=a["yaw"]
        if "gun" in a:      # silahın istiqaməti = yaw (Unity-də də belə düzəldilir)
            P=lambda n:[arm.matrix_world@b.head for b in arm.pose.bones if b.name.endswith(n)][0]
            r,l=P("RightHandMiddle1"),P("LeftHandMiddle1"); g=l-r; cur=math.degrees(math.atan2(g.x,g.y))-180    # Blenderdə model -Y-ə baxır
            cur=math.degrees(math.atan2(-g.x,-g.y)); yaw=yaw-cur
            bpy.ops.mesh.primitive_cylinder_add(radius=.025,depth=1.0,location=r+g*.8,rotation=g.to_track_quat('Z','Y').to_euler()); cy=bpy.context.object; cy.parent=e; cy.matrix_parent_inverse=mathutils.Matrix.Translation(-V((hip.x,hip.y,0)))
        arm.parent=e; arm.matrix_parent_inverse=mathutils.Matrix.Translation(-V((hip.x,hip.y,0)))
        e.scale=(k,k,k); e.rotation_mode='XYZ'
        e.rotation_euler=(math.radians(-a.get("pitch",0)),math.radians(a.get("roll",0)),math.radians(180-yaw)); e.location=(a["x"],a["z"],a.get("y",0))
    for l in sc["lights"]:
        o=bpy.data.objects.new("L",bpy.data.lights.new("L",'POINT')); o.data.energy=l["i"]*18; o.data.color=(l["r"],l["g"],l["b"]); o.location=(l["x"],l["z"],l["y"]); s.collection.objects.link(o)
    sun=bpy.data.objects.new("S",bpy.data.lights.new("S",'SUN')); sun.data.energy=.6; sun.data.color=(.6,.75,1); sun.rotation_euler=(0.7,0.3,0.4); s.collection.objects.link(sun)
    for c in sc["cams"]:
        o=bpy.data.objects.new("C",bpy.data.cameras.new("C")); s.collection.objects.link(o); s.camera=o; o.data.sensor_fit='VERTICAL'
        p,t=V((c["x"],c["z"],c["y"])),V((c["lx"],c["lz"],c["ly"])); fov=c["fov"]
        if sc.get("fp"): p,t,fov=V((0,0,1.65)),V((0,5,1.5)),50
        o.data.angle=math.radians(fov); o.data.clip_start=.03; o.location=p; o.rotation_euler=(t-p).to_track_quat('-Z','Y').to_euler()
        s.render.filepath=f"/tmp/bq_prev/{sc['name']}_{c['n']}.jpg"; bpy.ops.render.render(write_still=True)
    print("PREV",sc["name"],flush=True)
