import bpy, math, json, os
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
OUT = os.path.join(ROOT, 'output', 'pool_room_whitebox')
os.makedirs(os.path.join(OUT, 'parts'), exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
for m in list(bpy.data.materials):
    bpy.data.materials.remove(m)

def material(name, value):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*value, 1)
    m.use_nodes = True
    m.node_tree.nodes.clear()
    p = m.node_tree.nodes.new('ShaderNodeBsdfPrincipled')
    output = m.node_tree.nodes.new('ShaderNodeOutputMaterial')
    m.node_tree.links.new(p.outputs['BSDF'], output.inputs['Surface'])
    p.inputs['Base Color'].default_value = (*value, 1)
    p.inputs['Roughness'].default_value = .85
    return m

mats = {
 'wall': material('MAT_Wall_SHARED', (.74,.75,.76)),
 'deck': material('MAT_Deck_SHARED', (.55,.57,.59)),
 'pool': material('MAT_PoolAndRamp_SHARED', (.67,.69,.71)),
 'ceiling': material('MAT_Ceiling_SHARED', (.8,.8,.8)),
}
groups = {}
def collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    groups[name] = c
    return c
walls=collection('01_Walls')
deck=collection('02_Deck')
pool=collection('03_PoolShell')
ramp=collection('04_EntryRamp')
roof=collection('05_Ceiling')
preview=collection('90_Preview_ONLY')

def put(obj, col, mat):
    for c in list(obj.users_collection): c.objects.unlink(obj)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    obj['units'] = 'meters'
    return obj

def box(name, lo, hi, col, mat):
    bpy.ops.mesh.primitive_cube_add(size=1, location=[(a+b)/2 for a,b in zip(lo,hi)])
    o=bpy.context.object; o.name=name
    o.dimensions=[b-a for a,b in zip(lo,hi)]
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return put(o,col,mat)

# Blender uses Z up; GLB export converts to Y up. All dimensions are meters.
# Interior bounds X [-8,8], Y [0,24], deck top Z=0.
box('Wall_Left',(-8.2,-.2,0),(-8,24.2,5),walls,mats['wall'])
box('Wall_Entry_Left',(-8,-.2,0),(-6,0,5),walls,mats['wall'])
box('Wall_Entry_Right',(-4,-.2,0),(8,0,5),walls,mats['wall'])
box('Wall_Entry_Header',(-6,-.2,2.7),(-4,0,5),walls,mats['wall'])
box('Wall_End_Left',(-8,24,0),(4,24.2,5),walls,mats['wall'])
box('Wall_End_Right',(6,24,0),(8,24.2,5),walls,mats['wall'])
box('Wall_End_Header',(4,24,2.7),(6,24.2,5),walls,mats['wall'])
# High window is a real opening, no glass in whitebox.
box('Wall_Window_Lower',(8,0,0),(8.2,24,3.5),walls,mats['wall'])
box('Wall_Window_Upper',(8,0,4.5),(8.2,24,5),walls,mats['wall'])
for i,(a,b) in enumerate([(0,1),(7.9,8.1),(15.9,16.1),(23,24)]):
    box('Wall_Window_Pier_%02d'%i,(8,a,3.5),(8.2,b,4.5),walls,mats['wall'])

# Pool opening X[-4,6], Y[3,20]; surrounding slabs never cover the opening.
box('Deck_Left',(-8,0,-.25),(-4,24,0),deck,mats['deck'])
box('Deck_Right',(6,0,-.25),(8,24,0),deck,mats['deck'])
box('Deck_Entry',(-4,0,-.25),(6,3,0),deck,mats['deck'])
box('Deck_Far',(-4,20,-.25),(6,24,0),deck,mats['deck'])
box('Pool_Floor',(-4,3,-1.4),(6,20,-1.2),pool,mats['pool'])
box('Pool_Wall_Left',(-4.2,3,-1.4),(-4,20,-.25),pool,mats['pool'])
box('Pool_Wall_Right',(6,3,-1.4),(6.2,20,-.25),pool,mats['pool'])
box('Pool_Wall_Entry',(-4,2.8,-1.4),(6,3,-.25),pool,mats['pool'])
box('Pool_Wall_Far',(-4,20,-1.4),(6,20.2,-.25),pool,mats['pool'])
# Solid wedge: ramp runs from deck at Y=3,Z=0 to pool floor Y=11,Z=-1.2.
v=[(-4,3,-1.2),(-1,3,-1.2),(-1,11,-1.2),(-4,11,-1.2),(-4,3,0),(-1,3,0)]
f=[(0,3,2,1),(0,1,5,4),(0,4,3),(1,2,5),(4,5,2,3)]
me=bpy.data.meshes.new('Ramp_SolidWedge_Mesh');me.from_pydata(v,[],f);me.update()
o=bpy.data.objects.new('Ramp_Entry_3m_x_8m',me);ramp.objects.link(o);o.data.materials.append(mats['pool'])
o['slope']='1.2m drop over 8m run; visual prototype, not a construction specification'
box('Ceiling_Main',(-8.2,-.2,5),(8.2,24.2,5.2),roof,mats['ceiling'])

scene=bpy.context.scene
scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
assets=[o for c in [walls,deck,pool,ramp,roof] for o in c.objects]
manifest=[]
def select(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
select(assets)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,'PoolRoom_Assembly.glb'),use_selection=True,export_format='GLB',export_yup=True)
for o in assets:
    select([o])
    # Individual exports retain assembled coordinates for exact reassembly.
    path='parts/'+o.name+'.glb'
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,path),use_selection=True,export_format='GLB',export_yup=True)
    manifest.append({'name':o.name,'file':path,'material':o.data.materials[0].name,'blender_location_m':list(o.location),'dimensions_m':list(o.dimensions)})
with open(os.path.join(OUT,'parts_manifest.json'),'w',encoding='utf8') as fp:
    json.dump({'units':'meters','blender_axes':'Z up','glb_axes':'Y up','parts_retain_assembly_coordinates':True,'parts':manifest},fp,indent=2)

# Lighting and cameras are preview-only, excluded from GLB exports above.
world=bpy.data.worlds.new('NeutralPreviewWorld');scene.world=world;world.use_nodes=True
world.node_tree.nodes.clear()
bg=world.node_tree.nodes.new('ShaderNodeBackground')
wo=world.node_tree.nodes.new('ShaderNodeOutputWorld')
world.node_tree.links.new(bg.outputs[0],wo.inputs['Surface'])
bg.inputs[0].default_value=(.8,.85,1,1)
bg.inputs[1].default_value=.35
def area(name,loc,power,size,target):
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size
    ob=bpy.data.objects.new(name,d);preview.objects.link(ob);ob.location=loc
    ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
for y in [4,12,20]:area('WindowFill', (9,y,4),1600,7,(0,y,0))
area('SoftFill',(0,10,4.7),700,12,(0,10,0))
def camera(name,loc,target,lens=23):
    d=bpy.data.cameras.new(name);ob=bpy.data.objects.new(name,d);preview.objects.link(ob)
    ob.location=loc;ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler();d.lens=lens;d.clip_end=200
    return ob
cam=camera('Camera_EyeLevel',(-5.7,1.5,1.65),(1,15,1.8),20)
scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=32
scene.cycles.use_denoising=True
scene.render.resolution_x=1440;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
select(assets)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'PoolRoom_Editable.blend'))
scene.render.filepath=os.path.join(OUT,'preview_eye_level.png');bpy.ops.render.render(write_still=True)
for o in roof.objects:o.hide_render=True
for o in walls.objects:
    if o.name.startswith('Wall_Entry') or o.name=='Wall_Left':o.hide_render=True
scene.camera=camera('Camera_Cutaway',(-22,-15,22),(0,12,-.1),38)
area('CutawayFill',(-8,5,15),3000,15,(0,12,0))
scene.render.filepath=os.path.join(OUT,'preview_cutaway.png');bpy.ops.render.render(write_still=True)
print('WHITEBOX_COMPLETE',OUT,len(assets),'independent meshes')
