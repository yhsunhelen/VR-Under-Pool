import bpy, os, math, json, struct
from mathutils import Vector
ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'));OUT=os.path.join(ROOT,'output','pool_room_recording')
bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT,'PoolRoom_Recording_Editable.blend'))
scene=bpy.context.scene
for o in list(scene.objects):
    if o.get('room1_v2'):bpy.data.objects.remove(o,do_unlink=True)
new=[]
def select(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]
def mat(name,c,rough=.65,metal=0,texture=None):
    m=bpy.data.materials.get(name) or bpy.data.materials.new(name);m.use_nodes=True;m.node_tree.nodes.clear()
    n=m.node_tree.nodes;p=n.new('ShaderNodeBsdfPrincipled');q=n.new('ShaderNodeOutputMaterial');m.node_tree.links.new(p.outputs['BSDF'],q.inputs['Surface'])
    p.inputs['Base Color'].default_value=(*c,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if texture:
        im=bpy.data.images.load(os.path.join(OUT,'textures',texture),check_existing=False);im.pack();t=n.new('ShaderNodeTexImage');t.image=im;m.node_tree.links.new(t.outputs['Color'],p.inputs['Base Color'])
    return m
white=mat('MAT_Cabinet_SHARED',(.68,.73,.74));blue=mat('MAT_Kickboard_Blue_SHARED',(.21,.56,.67));mint=mat('MAT_Kickboard_Mint_SHARED',(.39,.67,.57));towel=mat('MAT_Towel_SHARED',(.84,.87,.86))
cloth=mat('MAT_Curtain_SHARED',(.48,.64,.66),.95);chrome=mat('MAT_Rod_SHARED',(.6,.65,.68),.28,.8)
yellow=mat('MAT_Duck_Yellow',(.95,.64,.03),.35);orange=mat('MAT_Duck_Beak',(.95,.24,.015),.4);black=mat('MAT_Duck_Eyes',(.018,.025,.025),.3)
banner=mat('MAT_OpeningBanner',(.8,.2,.2),texture='opening_banner.png');flyer=mat('MAT_Flyer_SHARED',(.9,.9,.9),texture='opening_flyer.png')
def add(o,name,m):
    o.name=name;o['room1_v2']=True;o.data.materials.append(m);new.append(o);return o
def box(name,loc,dim,m,bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.dimensions=dim;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=o.modifiers.new('Rounded','BEVEL');mod.width=bevel;mod.segments=3;bpy.ops.object.modifier_apply(modifier=mod.name)
        for p in o.data.polygons:p.use_smooth=True
    return add(o,name,m)
def surface(name,verts,faces,uvs,m):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(name,me);scene.collection.objects.link(o)
    layer=me.uv_layers.new()
    for poly in me.polygons:
        for li in poly.loop_indices:layer.data[li].uv=uvs[me.loops[li].vertex_index]
    return add(o,name,m)
def sphere(name,loc,scale,m):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=12,location=loc);o=bpy.context.object;o.scale=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    for p in o.data.polygons:p.use_smooth=True
    return add(o,name,m)
# Tall open cabinet against west wall, opening toward pool (+X).
box('Prop_Cabinet_Back',(-7.83,10,1.05),(.08,1.35,2.1),white)
for y in [9.325,10.675]:box('Prop_Cabinet_Side',(-7.55,y,1.05),(.64,.06,2.1),white)
for z in [.08,.94,1.5,2.08]:box('Prop_Cabinet_Shelf',(-7.54,10,z),(.65,1.35,.06),white)
for i in range(4):
    ob=box('Prop_Kickboard_%02d'%i,(-7.42,9.55+i*.27,.48),(.09,.23,.68),blue if i%2==0 else mint,.065);ob.rotation_euler[1]=-.12
for i in range(3):box('Prop_FoldedTowel_%02d'%i,(-7.48,10.1,1.6+i*.10),(.42,.72,.085),towel,.025)
for i in range(2):box('Prop_SpareFloat_%02d'%i,(-7.48,10.1,1.04+i*.10),(.4,.68,.07),blue,.03)
# Banner: wave along depth, readable from room interior facing +Y.
v=[];uv=[];f=[];nx=40;ny=6
for j in range(ny+1):
    for i in range(nx+1):
        u=i/nx;t=j/ny;v.append((-5+6*u,23.91+.022*math.sin(u*math.tau*4)*math.sin(t*math.pi),3.15+.95*t-.055*math.sin(math.pi*u)));uv.append((u,t))
for j in range(ny):
    for i in range(nx):
        a=j*(nx+1)+i;f.append((a,a+1,a+nx+2,a+nx+1))
surface('Prop_OpeningBanner',v,f,uv,banner)
# Two pleated panels frame far door; center remains open for passage.
for k,(x0,x1) in enumerate([(4.01,4.53),(5.47,5.99)]):
    v=[];uv=[];f=[];nx=36;ny=12
    for j in range(ny+1):
        for i in range(nx+1):
            u=i/nx;t=j/ny;v.append((x0+(x1-x0)*u,23.84+.07*math.cos(u*math.tau*5),.1+2.48*t+.015*math.sin(u*math.tau*5)*(1-t)));uv.append((u,t))
    for j in range(ny):
        for i in range(nx):
            a=j*(nx+1)+i;f.append((a,a+1,a+nx+2,a+nx+1))
    ob=surface('Prop_Curtain_%02d'%k,v,f,uv,cloth)
    for p in ob.data.polygons:p.use_smooth=True
bpy.ops.mesh.primitive_cylinder_add(vertices=20,radius=.025,depth=2.15,location=(5,23.84,2.63),rotation=(0,math.pi/2,0));add(bpy.context.object,'Prop_CurtainRod',chrome)
for x in [4.06,4.17,4.28,4.39,4.50,5.50,5.61,5.72,5.83,5.94]:
    bpy.ops.mesh.primitive_torus_add(major_radius=.035,minor_radius=.008,major_segments=12,minor_segments=6,location=(x,23.84,2.61),rotation=(0,math.pi/2,0));add(bpy.context.object,'Prop_CurtainRing',chrome)
# Six physically small curved sheets, three dry + three floating just above water Z=-.16.
locations=[(-5.8,3.8,.008,.3),(-5.2,7.6,.008,-.5),(-6.1,10.5,.008,.8),(2.8,5.1,-.147,-.2),(.7,8.0,-.147,.45),(4.2,11,-.147,-.6)]
for k,(x,y,z,angle) in enumerate(locations):
    v=[];uv=[];f=[];nx=6;ny=8
    for j in range(ny+1):
        for i in range(nx+1):
            u=i/nx;t=j/ny;v.append(((u-.5)*.21,(t-.5)*.297,.007*abs(u-.5)**3*8+.002*math.sin(t*math.pi)));uv.append((u,t))
    for j in range(ny):
        for i in range(nx):
            a=j*(nx+1)+i;f.append((a,a+1,a+nx+2,a+nx+1))
    ob=surface('Prop_Flyer_%02d'%k,v,f,uv,flyer);ob.location=(x,y,z);ob.rotation_euler[2]=angle
# Small yellow duck, long axis along Y, roughly 20cm body length.
x,y,z=4.6,6.4,-.12
sphere('Prop_Duck_Body',(x,y,z),(.078,.11,.061),yellow)
sphere('Prop_Duck_Head',(x,y-.07,z+.075),(.052,.052,.055),yellow)
sphere('Prop_Duck_Beak',(x,y-.12,z+.055),(.039,.041,.017),orange)
for sign in [-1,1]:
    sphere('Prop_Duck_Eye',(x+sign*.043,y-.095,z+.09),(.007,.007,.007),black)
    sphere('Prop_Duck_Wing',(x+sign*.064,y+.012,z+.021),(.019,.057,.03),yellow)
sphere('Prop_Duck_Tail',(x,y+.093,z+.025),(.035,.038,.035),yellow)

def portable_unlit(path):
    b=open(path,'rb').read();n=struct.unpack_from('<I',b,12)[0];doc=json.loads(b[20:20+n]);tail=b[20+n:]
    for m in doc.get('materials',[]):
        if m['name'].startswith('MAT_Architecture') and 'emissiveTexture' in m:
            t=m.pop('emissiveTexture');m.pop('emissiveFactor',None);m['pbrMetallicRoughness']={'baseColorTexture':t,'metallicFactor':0,'roughnessFactor':1};m.setdefault('extensions',{})['KHR_materials_unlit']={};doc['extensionsUsed']=sorted(set(doc.get('extensionsUsed',[])+['KHR_materials_unlit']))
    j=json.dumps(doc,separators=(',',':')).encode();j+=b' '*((-len(j))%4)
    open(path,'wb').write(struct.pack('<III',0x46546c67,2,20+len(j)+len(tail))+struct.pack('<II',len(j),0x4e4f534a)+j+tail)
assets=[o for o in scene.objects if o.type=='MESH']
def export(path,obs):
    select(obs);bpy.ops.export_scene.gltf(filepath=path,export_format='GLB',use_selection=True);portable_unlit(path)
export(os.path.join(OUT,'PoolRoom_ReadyToImport.glb'),assets)
for name,obs in [('Architecture',[o for o in assets if not o.name.startswith(('Prop_','Water_'))]),('Water',[o for o in assets if o.name.startswith('Water_')]),('Props',[o for o in assets if o.name.startswith('Prop_')])]:export(os.path.join(OUT,'optional_modules',name+'.glb'),obs)
scene.cycles.samples=24;scene.render.resolution_x=1600;scene.render.resolution_y=1000
scene.camera.location=(-5.4,2.1,1.65);scene.camera.rotation_euler=(Vector((.6,14,1))-scene.camera.location).to_track_quat('-Z','Y').to_euler();scene.camera.data.lens=20
select(assets);bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'PoolRoom_Recording_Editable.blend'))
# Inspect actual exported GLB via round-trip, keeping preview camera and lights.
bpy.ops.object.delete(use_global=False);bpy.ops.import_scene.gltf(filepath=os.path.join(OUT,'PoolRoom_ReadyToImport.glb'))
scene.render.filepath=os.path.join(OUT,'preview_blender.png');bpy.ops.render.render(write_still=True)
scene.camera.location=(-5.7,6.7,1.7);scene.camera.rotation_euler=(Vector((-7.45,10,1.1))-scene.camera.location).to_track_quat('-Z','Y').to_euler();scene.camera.data.lens=35
scene.render.filepath=os.path.join(OUT,'preview_cabinet.png');bpy.ops.render.render(write_still=True)
print('ROOM1_UPDATED',len(assets),'meshes',flush=True)
