"""One-object static ShapesXR room: inverted pool and suspended mycelium."""
import bpy, math, os, json, struct, random
import numpy as np
from mathutils import Vector

ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT=os.path.join(ROOT,'output','pool_room_overhead')
os.makedirs(OUT,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT,'output','pool_room_recording','PoolRoom_Recording_Editable.blend'))
scene=bpy.context.scene;random.seed(71)

def select(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]

def material(name,color,rough=.75,metal=0,alpha=1,image=None,unlit=False):
    m=bpy.data.materials.new(name);m.use_nodes=True;m.node_tree.nodes.clear();m.diffuse_color=(*color,alpha)
    nt=m.node_tree;p=nt.nodes.new('ShaderNodeEmission' if unlit else 'ShaderNodeBsdfPrincipled');q=nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(p.outputs[0],q.inputs['Surface'])
    key='Color' if unlit else 'Base Color';p.inputs[key].default_value=(*color,1)
    if not unlit:
        p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal;p.inputs['Alpha'].default_value=alpha
    if image:
        t=nt.nodes.new('ShaderNodeTexImage');t.image=image;nt.links.new(t.outputs['Color'],p.inputs[key])
    m.use_backface_culling=False
    return m

atlas=bpy.data.images.load(os.path.join(ROOT,'output','pool_room_mold','Room3_Mold_Atlas_4K.png'),check_existing=False);atlas.pack()
baked=material('Room4_Architecture_Unlit',(1,1,1),image=atlas,unlit=True)
for ob in list(scene.objects):
    if ob.type=='MESH' and (ob.name.startswith(('Water','Ramp','Ceiling')) or
       (ob.name.startswith('Prop_') and not ob.name.startswith(('Prop_Chair','Prop_SwimRing','Prop_OpeningBanner')))):
        bpy.data.objects.remove(ob,do_unlink=True)
architecture=[o for o in scene.objects if o.type=='MESH' and not o.name.startswith('Prop_')]
for ob in architecture:
    ob.data.materials.clear();ob.data.materials.append(baked)
    if ob.name.startswith('Pool'):
        # Reflect the pool through a horizontal plane; repair reversed winding.
        select([ob]);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
        for vert in ob.data.vertices:vert.co.z=4.1-vert.co.z
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.flip_normals();bpy.ops.object.mode_set(mode='OBJECT')

# A second floor slab closes the old pool footprint and gives a continuous dry floor.
floor=bpy.data.objects['Pool_Floor'].copy();floor.data=floor.data.copy();scene.collection.objects.link(floor);floor.name='DryFloor_FormerPoolFootprint'
for v in floor.data.vertices:v.co.z=5.3-v.co.z
select([floor]);bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.flip_normals();bpy.ops.object.mode_set(mode='OBJECT')

def box(name,loc,size,mat):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(mat);return o

ceilingmat=material('Ceiling_CoolGrey',(.25,.31,.32),unlit=True)
# Four soffit strips surround the inverted basin without occluding it.
for name,loc,size in [('Left',(-6,12,4.95),(4,24,.1)),('Right',(7,12,4.95),(2,24,.1)),('Entry',(1,1.5,4.95),(10,3,.1)),('Far',(1,22,4.95),(10,4,.1))]:
    box('Ceiling_'+name,loc,size,ceilingmat)
# Visible outer fascia connects the ceiling to the hanging rim.
fascia=material('Rim_OuterPorcelain',(.27,.36,.36),unlit=True)
for name,loc,size in [('Left',(-4.16,11.5,4.65),(.12,17,1.1)),('Right',(6.16,11.5,4.65),(.12,17,1.1)),('Front',(1,2.86,4.65),(10.4,.12,1.1)),('Back',(1,20.16,4.65),(10.4,.12,1.1))]:
    box('OuterFascia_'+name,loc,size,fascia)

# An embedded static caustic pattern; no external shaders or simulation required.
N=1024;yy,xx=np.mgrid[0:N,0:N]/N
u=xx*24+.95*np.sin(yy*math.tau*7+xx*math.tau*3)+.42*np.sin(xx*math.tau*13+yy*math.tau*8)
v=yy*39+.85*np.sin(xx*math.tau*9+yy*math.tau*3)+.36*np.cos(yy*math.tau*16+xx*math.tau*5)
ix=np.floor(u);iy=np.floor(v);d1=np.full_like(u,100);d2=d1.copy()
for dx in [-1,0,1]:
    for dy in [-1,0,1]:
        gx=ix+dx;gy=iy+dy
        rx=np.mod(np.sin(gx*127.1+gy*311.7)*43758.5453,1)
        ry=np.mod(np.sin(gx*269.5+gy*183.3)*43758.5453,1)
        d=(u-gx-rx)**2+(v-gy-ry)**2
        take=d<d1;d2=np.where(take,d1,np.minimum(d2,d));d1=np.minimum(d1,d)
delta=np.maximum(np.sqrt(d2)-np.sqrt(d1),0)
edge=(.72*np.exp(-delta*32)+.28*np.exp(-delta*8))*(.7+.3*np.sin(u*3+v*2)**2)
wav=.5+.5*np.sin(u*.7+v*.9)
pix=np.ones((N,N,4),dtype=np.float32)
for c,(base,amp) in enumerate([(.045,.25),(.24,.4),(.32,.43)]):pix[:,:,c]=base+edge*amp+.035*wav
waterimage=bpy.data.images.new('CeilingWater_StaticCaustics',width=N,height=N,alpha=False)
waterimage.pixels.foreach_set(pix.ravel());waterimage.filepath_raw=os.path.join(OUT,'CeilingWater_StaticCaustics.png');waterimage.file_format='PNG';waterimage.save()
waterimage=bpy.data.images.load(waterimage.filepath_raw,check_existing=False);waterimage.pack()
watermat=material('Room4_Water_Unlit',(1,1,1),image=waterimage,unlit=True)

# Neutral dry tile infill, with a distinct pattern from the overhead water.
T=2048;fy,fx=np.mgrid[0:T,0:T]/T;X=fx*10;Y=fy*17
stain=(np.sin(X*2.7+np.sin(Y*3.1))*np.sin(Y*2.2+np.cos(X*4.1))+.4*np.sin(X*23+Y*19))
grime=np.clip((stain-.15)*.14,0,.18)
du=np.mod(X,.5);dv=np.mod(Y,.5);grout=(np.minimum(du,.5-du)<.007)|(np.minimum(dv,.5-dv)<.007)
fpix=np.ones((T,T,4),dtype=np.float32)
for c,base in enumerate([.28,.32,.32]):fpix[:,:,c]=base-grime-grout*.075+.008*np.sin(X*87+Y*59)
fi=bpy.data.images.new('DryFloor_GrimyTiles',width=T,height=T,alpha=False);fi.pixels.foreach_set(fpix.ravel())
fi.filepath_raw=os.path.join(OUT,'DryFloor_GrimyTiles.png');fi.file_format='PNG';fi.save()
fi=bpy.data.images.load(fi.filepath_raw,check_existing=False);fi.pack()
fm=material('Room4_DryFloor_Unlit',(1,1,1),image=fi,unlit=True)
floor.data.materials.clear();floor.data.materials.append(fm)
fuv=floor.data.uv_layers.active
for poly in floor.data.polygons:
    for li in poly.loop_indices:
        co=floor.data.vertices[floor.data.loops[li].vertex_index].co;fuv.data[li].uv=((co.x+4)/10,(co.y-3)/17)

def surface(name,verts,faces,mat,uvs=None):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);me.materials.append(mat)
    if uvs:
        layer=me.uv_layers.new(name='UVMap')
        for poly in me.polygons:
            for li in poly.loop_indices:layer.data[li].uv=uvs[me.loops[li].vertex_index]
    return o
verts=[];faces=[];uvs=[];nx=48;ny=64
for j in range(ny+1):
    for i in range(nx+1):
        u=i/nx;v=j/ny;verts.append((-3.98+9.96*u,3.02+16.96*v,4.91+.025*math.sin(u*20+v*35)));uvs.append((u,v))
for j in range(ny):
    for i in range(nx):
        a=j*(nx+1)+i;faces.append((a,a+nx+1,a+nx+2,a+1))
surface('OverheadWater',verts,faces,watermat,uvs)

ring=bpy.data.objects['Prop_SwimRing'];ring.location=(-1.4,10.5,3.2);ring.scale=(1.2,1.2,1.2);ring.rotation_euler=(.13,.08,0)
ringmat=material('Ring_SmokyIceBlue',(.20,.46,.55),.25,.16)
ring.data.materials.clear();ring.data.materials.append(ringmat)
r=ring.copy();r.data=ring.data.copy();scene.collection.objects.link(r);r.name='Prop_SwimRing_02';r.location=(3.5,15,2.65);r.scale=(1.5,1.5,1.5);r.rotation_euler=(-.15,.21,0)
chairmat=material('Chair_MutedBlue',(.13,.26,.30),.37,.12)
for o in scene.objects:
    if o.name.startswith('Prop_Chair'):o.data.materials.clear();o.data.materials.append(chairmat)
banner=bpy.data.objects['Prop_OpeningBanner']
for vert in banner.data.vertices:
    x,y,z=vert.co;u=(x+5)/6;t=(z-3.15)/.95
    vert.co=(x,y-.12-.25*u*u,3.05+.85*t-.95*u**2-.18*math.sin(u*math.pi))

# Long gravity-following threads, branched near the underside of the pool edge.
threadmat=material('Mycelium_MutedIvory',(.33,.40,.36),.7)
tipmat=material('Mycelium_PearlTips',(.33,.42,.46),.38,.22)
verts=[];faces=[];matids=[]
def tube(points,radius,mi=0):
    start=len(verts);n=6
    for i,p in enumerate(points):
        tangent=(Vector(points[min(i+1,len(points)-1)])-Vector(points[max(i-1,0)])).normalized()
        right=tangent.cross(Vector((1,0,0)))
        if right.length<.01:right=tangent.cross(Vector((0,1,0)))
        right.normalize();up=tangent.cross(right).normalized();rad=radius*(1-.7*i/(len(points)-1))
        for j in range(n):verts.append(Vector(p)+rad*(right*math.cos(j*math.tau/n)+up*math.sin(j*math.tau/n)))
    for i in range(len(points)-1):
        for j in range(n):
            a=start+i*n+j;b=start+i*n+(j+1)%n;faces.append((a,b,b+n,a+n));matids.append(mi)
anchors=[]
for side in [-4.03,6.03]:
    for k in range(40):anchors.append((side,3.4+k*.405+random.uniform(-.12,.12),4.12))
for k in range(26):anchors.append((-3.8+k*.38,3.0,4.12))
for x,y,z in anchors:
    length=random.uniform(.3,1.5);phase=random.random()*math.tau
    points=[(x+.045*math.sin(t*5+phase)*t,y+.055*math.sin(t*7+phase)*t,z-length*t) for t in np.linspace(0,1,12)]
    tube(points,random.uniform(.009,.021))
    if random.random()<.55:
        for sign in [-1,1]:
            p=Vector(points[3]);tube([p,p+Vector((sign*.10,.035,-.15)),p+Vector((sign*.17,.08,-.4))],.009,1)

# Three translucent, gently folded membranes stretch between pairs of threads.
for k,(x,y,width,drop) in enumerate([(-4.02,7.2,2.5,1.05),(6.02,12,2.7,1.25),(-1.6,3.0,2.2,.95)]):
    col=[(.33,.51,.56),(.48,.36,.52),(.40,.52,.44)][k]
    film=material('Membrane_Translucent_%d'%k,col,.4,.12,.24)
    vs=[];fs=[];steps=20
    def point(u,t):
        sag=drop*(.25+.75*math.sin(math.pi*u))
        cross=.10*math.sin(math.pi*u)*math.sin(t*math.pi*3)
        return (x+cross,y+(u-.5)*width,4.12-t*sag) if k<2 else (x+(u-.5)*width,y+cross,4.12-t*sag)
    for j in range(steps+1):
        for i in range(steps+1):vs.append(point(i/steps,j/steps))
    for j in range(steps):
        for i in range(steps):
            a=j*(steps+1)+i;fs.append((a,a+1,a+steps+2,a+steps+1))
    surface('Translucent_FungalFilm_%d'%k,vs,fs,film)
    tube([point(u,1) for u in np.linspace(0,1,24)],.012,1)
    for u in [.12,.32,.53,.72,.9]:tube([point(u,t) for t in np.linspace(0,1,12)],.006,1)
o=surface('Hanging_Mycelium',verts,faces,threadmat);o.data.materials.append(tipmat)
for poly,mi in zip(o.data.polygons,matids):poly.material_index=mi;poly.use_smooth=True

assets=[o for o in scene.objects if o.type=='MESH']
for obj in assets:
    layers=obj.data.uv_layers;active=layers.active
    if active:
        for layer in list(layers):
            if layer!=active:layers.remove(layer)
        active.name='UVMap'
select(assets);bpy.context.view_layer.objects.active=architecture[0];bpy.ops.object.join()
whole=bpy.context.object;whole.name='Room04_OverheadPool_COMPLETE';scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR');bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
whole['description']='Inverted ceiling pool, dry continuous floor, hanging mycelium, translucent membranes and floating rings. Single-object static prototype.'
path=os.path.join(OUT,'Room04_OverheadPool_ReadyToImport.glb')
bpy.ops.export_scene.gltf(filepath=path,export_format='GLB',use_selection=True,export_cameras=False,export_lights=False)
raw=open(path,'rb').read();n=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+n]);tail=raw[20+n:]
for m in doc['materials']:
    m['doubleSided']=True
    if m['name'] in ['Room4_Architecture_Unlit','Room4_Water_Unlit','Room4_DryFloor_Unlit']:
        tex=m.pop('emissiveTexture');m.pop('emissiveFactor',None);m['pbrMetallicRoughness']={'baseColorTexture':tex,'metallicFactor':0,'roughnessFactor':1}
        m.setdefault('extensions',{})['KHR_materials_unlit']={}
        doc['extensionsUsed']=sorted(set(doc.get('extensionsUsed',[])+['KHR_materials_unlit']))
    if m['name'].startswith('Membrane_'):m['alphaMode']='BLEND'
j=json.dumps(doc,separators=(',',':')).encode();j+=b' '*((-len(j))%4)
open(path,'wb').write(struct.pack('<III',0x46546c67,2,20+len(j)+len(tail))+struct.pack('<II',len(j),0x4e4f534a)+j+tail)
scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
scene.render.resolution_x=1440;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'
for light in [o for o in scene.objects if o.type=='LIGHT']:light.data.energy*=.28
scene.camera.location=(-5.35,1.8,1.65);scene.camera.rotation_euler=(Vector((1.2,12,2.9))-scene.camera.location).to_track_quat('-Z','Y').to_euler();scene.camera.data.lens=18
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'Room04_OverheadPool.blend'))
bpy.ops.object.delete(use_global=False);bpy.ops.import_scene.gltf(filepath=path)
meshes=[o for o in scene.objects if o.type=='MESH'];assert len(meshes)==1
assert all('bufferView' in im and 'uri' not in im for im in doc.get('images',[]))
assert len([m for m in doc['materials'] if m.get('alphaMode')=='BLEND'])==3
report={'file':os.path.basename(path),'mesh_objects':1,'triangles':sum(len(p.vertices)-2 for o in meshes for p in o.data.polygons),'materials':len(doc['materials']),'size_mb':round(os.path.getsize(path)/1024**2,2),'embedded_images':len(doc.get('images',[])),'transparent_membranes':3,'validation':'GLB reimported and rendered; one mesh, embedded textures and transparent film materials verified. Not tested in ShapesXR headset.'}
with open(os.path.join(OUT,'model_check.json'),'w',encoding='utf8') as f:json.dump(report,f,ensure_ascii=False,indent=2)
scene.render.filepath=os.path.join(OUT,'preview_room.png');bpy.ops.render.render(write_still=True)
scene.camera.location=(-2,7,1.65);scene.camera.rotation_euler=(Vector((2,13,4.5))-scene.camera.location).to_track_quat('-Z','Y').to_euler();scene.camera.data.lens=19
scene.render.filepath=os.path.join(OUT,'preview_ceiling.png');bpy.ops.render.render(write_still=True)
print('ROOM4_COMPLETE',json.dumps(report),flush=True)
