import bpy, os, math, json
from mathutils import Vector

ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
OUT=os.path.join(ROOT,'output','pool_room_recording')
os.makedirs(OUT,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT,'output','pool_room_whitebox','PoolRoom_Editable.blend'))
scene=bpy.context.scene
scene.cycles.samples=16
scene.render.resolution_x=1600;scene.render.resolution_y=1000
architecture=[o for o in scene.objects if o.type=='MESH']

def select(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]

def mat(name,color,rough=.7,metal=0,alpha=1):
    m=bpy.data.materials.new(name);m.use_nodes=True;m.node_tree.nodes.clear()
    p=m.node_tree.nodes.new('ShaderNodeBsdfPrincipled');q=m.node_tree.nodes.new('ShaderNodeOutputMaterial')
    m.node_tree.links.new(p.outputs['BSDF'],q.inputs['Surface'])
    p.inputs['Base Color'].default_value=(*color,1);p.inputs['Roughness'].default_value=rough
    p.inputs['Metallic'].default_value=metal;p.inputs['Alpha'].default_value=alpha
    m.diffuse_color=(*color,alpha)
    return m,p

# Subtle actual-size tile pattern; baked below, no procedural shader required at runtime.
for name,scale,c1,c2 in [('MAT_Deck_SHARED',1.4,(.52,.56,.58,1),(.56,.59,.61,1)),('MAT_PoolAndRamp_SHARED',4,(.39,.59,.63,1),(.46,.65,.68,1))]:
    m=bpy.data.materials[name];nt=m.node_tree;p=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
    tex=nt.nodes.new('ShaderNodeTexBrick');tex.inputs['Color1'].default_value=c1;tex.inputs['Color2'].default_value=c2
    tex.inputs['Mortar'].default_value=(.44,.49,.5,1);tex.inputs['Scale'].default_value=scale
    tex.inputs['Mortar Size'].default_value=.008;tex.inputs['Brick Width'].default_value=1;tex.inputs['Row Height'].default_value=1
    tex.offset=0
    coord=nt.nodes.new('ShaderNodeTexCoord')
    # World-aligned planar coordinates for floors/ramp; pool walls get dedicated mapping below.
    nt.links.new(coord.outputs['Object'],tex.inputs['Vector']);nt.links.new(tex.outputs['Color'],p.inputs['Base Color'])

# Opaque white window panels avoid imported lighting dependencies / outside sky leakage.
wm,wp=mat('MAT_Window_Diffuser',(.92,.96,1))
wp.inputs['Emission Color'].default_value=(.82,.9,1,1);wp.inputs['Emission Strength'].default_value=.5
for i,(a,b) in enumerate([(1,7.9),(8.1,15.9),(16.1,23)]):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(8.22,(a+b)/2,4))
    o=bpy.context.object;o.name='Window_Diffuser_%d'%i;o.dimensions=(.03,b-a,1)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(wm)
    architecture.append(o)

props=[]
ringmat,_=mat('MAT_Ring_IceBlue',(.39,.66,.72),.28)
metalmat,_=mat('MAT_Sphere_Silver',(.75,.8,.85),.2,.95)
chairmat,_=mat('MAT_Chair_FrostedBlue',(.48,.66,.71),.32,.12)
def smooth(o,m):
    o.data.materials.append(m)
    for p in o.data.polygons:p.use_smooth=True
    props.append(o)
    return o
bpy.ops.mesh.primitive_torus_add(major_radius=.48,minor_radius=.14,major_segments=48,minor_segments=16,location=(-.2,10,-.07))
smooth(bpy.context.object,ringmat).name='Prop_SwimRing'
bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=24,radius=.8,location=(3.4,14,.25))
smooth(bpy.context.object,metalmat).name='Prop_MetalSphere'

# A continuous curved shell: seat flows into a rounded back, on four curved tubular legs.
profile=[(-.32,.49),(-.22,.44),(0,.43),(.16,.46),(.26,.56),(.30,.74),(.31,.92),(.29,1.04)]
verts=[];faces=[];nx=12
for j,(y,z) in enumerate(profile):
    for i in range(nx+1):
        u=i/nx*2-1
        width=.34*(1-.1*(j/(len(profile)-1)))
        verts.append((u*width,y,z+.055*u*u))
for j in range(len(profile)-1):
    for i in range(nx):
        a=j*(nx+1)+i;faces.append((a,a+1,a+nx+2,a+nx+1))
mesh=bpy.data.meshes.new('ChairShell');mesh.from_pydata(verts,[],faces);mesh.update()
shell=bpy.data.objects.new('ChairShell',mesh);scene.collection.objects.link(shell)
select([shell])
mod=shell.modifiers.new('ShellThickness','SOLIDIFY');mod.thickness=.045;bpy.ops.object.modifier_apply(modifier=mod.name)
mod=shell.modifiers.new('SoftEdges','BEVEL');mod.width=.025;mod.segments=3;bpy.ops.object.modifier_apply(modifier=mod.name)
parts=[shell]
for x in [-.25,.25]:
    for y in [-.22,.2]:
        curve=bpy.data.curves.new('ChairLeg','CURVE');curve.dimensions='3D';curve.bevel_depth=.032;curve.bevel_resolution=3
        s=curve.splines.new('BEZIER');s.bezier_points.add(2)
        for pt,co in zip(s.bezier_points,[(x*1.15,y*1.2,.035),(x*1.05,y*1.1,.22),(x,y,.46)]):
            pt.co=co;pt.handle_left_type='AUTO';pt.handle_right_type='AUTO'
        ob=bpy.data.objects.new('Leg',curve);scene.collection.objects.link(ob);select([ob]);bpy.ops.object.convert(target='MESH');parts.append(bpy.context.object)
select(parts);bpy.context.view_layer.objects.active=shell;bpy.ops.object.join();smooth(shell,chairmat)
shell.name='Prop_Chair_01';shell.location=(-6.9,7,0);shell.rotation_euler[2]=math.radians(105)
for i,y in enumerate([13,20],2):
    ob=shell.copy();ob.data=shell.data;scene.collection.objects.link(ob);ob.name='Prop_Chair_%02d'%i;ob.location=(-6.9,y,0);props.append(ob)

# Simple portable water texture with restrained ripples, transparent standard PBR surface.
import numpy as np
N=512
yy,xx=np.mgrid[0:N,0:N]/N
w=.5+.22*np.sin(xx*math.tau*13+1.1*np.sin(yy*math.tau*5))+.14*np.cos(yy*math.tau*17+np.sin(xx*math.tau*7))
pix=np.zeros((N,N,4),dtype=np.float32)
for k,(base,amp) in enumerate([(0.34,.045),(.62,.045),(.68,.04)]):pix[:,:,k]=base+amp*w
pix[:,:,3]=1
im=bpy.data.images.new('Water_Static_Ripples',width=N,height=N);im.pixels.foreach_set(pix.ravel());im.pack()
watermat,wp=mat('MAT_Water_Static_Prototype',(.3,.6,.66),.28,.08,.58)
tex=watermat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im
watermat.node_tree.links.new(tex.outputs['Color'],wp.inputs['Base Color'])
# Match ramp immersion at Z=-.16: ramp starts at y=3, slope -.15, so wet region begins y=4.067.
v=[(-1,3,-.16),(6,3,-.16),(6,20,-.16),(-4,20,-.16),(-4,4.067,-.16),(-1,4.067,-.16)]
me=bpy.data.meshes.new('WaterSurface');me.from_pydata(v,[],[(0,1,2,3,4,5)]);me.update()
water=bpy.data.objects.new('Water_StaticSurface',me);scene.collection.objects.link(water);water.data.materials.append(watermat)
uv=me.uv_layers.new(name='UVMap')
for poly in me.polygons:
    for li in poly.loop_indices:
        co=me.vertices[me.loops[li].vertex_index].co;uv.data[li].uv=((co.x+4)/10,(co.y-3)/17)

# Bake diffuse color + lighting to a single 2K atlas while keeping all architecture separate.
select(architecture)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.012)
bpy.ops.object.mode_set(mode='OBJECT')
atlas=bpy.data.images.new('Architecture_Baked_2K',width=2048,height=2048,alpha=False)
for m in set(m for o in architecture for m in o.data.materials):
    node=m.node_tree.nodes.new('ShaderNodeTexImage');node.image=atlas;m.node_tree.nodes.active=node
scene.render.engine='CYCLES';scene.cycles.samples=12
scene.render.bake.use_clear=False;scene.render.bake.margin=8
scene.render.bake.use_pass_direct=True;scene.render.bake.use_pass_indirect=True;scene.render.bake.use_pass_color=True
water.hide_render=True
print('BAKE_START',flush=True)
bpy.ops.object.bake(type='DIFFUSE')
atlas.filepath_raw=os.path.join(OUT,'Architecture_Baked_2K.png');atlas.file_format='PNG';atlas.save();atlas.pack()
water.hide_render=False
# An emission-only surface exports as KHR_materials_unlit. It carries baked lighting.
baked=bpy.data.materials.new('MAT_Architecture_Baked_Unlit_SHARED');baked.use_nodes=True;baked.node_tree.nodes.clear()
t=baked.node_tree.nodes.new('ShaderNodeTexImage');t.image=atlas
e=baked.node_tree.nodes.new('ShaderNodeEmission');out=baked.node_tree.nodes.new('ShaderNodeOutputMaterial')
baked.node_tree.links.new(t.outputs['Color'],e.inputs['Color']);baked.node_tree.links.new(e.outputs[0],out.inputs['Surface'])
for ob in architecture:ob.data.materials.clear();ob.data.materials.append(baked)
assets=architecture+props+[water]
select(assets)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,'PoolRoom_ReadyToImport.glb'),export_format='GLB',use_selection=True,export_yup=True)
# Separate practical modules retain assembled coordinates, matching the full import.
os.makedirs(os.path.join(OUT,'optional_modules'),exist_ok=True)
for name,objects in [('Architecture',architecture),('Water',[water]),('Props',props)]:
    select(objects);bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,'optional_modules',name+'.glb'),export_format='GLB',use_selection=True)
select(assets)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'PoolRoom_Recording_Editable.blend'))
scene.cycles.samples=24
scene.camera.location=(-5.5,2.2,1.65)
scene.camera.rotation_euler=(Vector((1.2,14,.9))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
scene.camera.data.lens=21
scene.render.filepath=os.path.join(OUT,'preview_blender.png');bpy.ops.render.render(write_still=True)
print('PROTOTYPE_COMPLETE',len(assets),'objects',flush=True)
