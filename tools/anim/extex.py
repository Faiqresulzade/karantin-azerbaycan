import bpy,sys,os
src,out=sys.argv[-2:]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src,use_anim=False)
for m in bpy.data.materials:
    if m.node_tree:
        for n in m.node_tree.nodes:
            if n.type=='TEX_IMAGE' and n.image: print('MAT',m.name,n.image.name,n.image.size[:],[l.to_socket.name for l in n.outputs[0].links]+[l.to_node.type for l in n.outputs[0].links])
for i in bpy.data.images:
    if i.size[0]: 
        i.filepath_raw=os.path.join(out,os.path.basename(src)[7:-4]+'__'+i.name.replace('/','_').split('.')[0]+'.png'); i.file_format='PNG'; i.save()
