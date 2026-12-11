"""Build a single-object, self-contained ShapesXR room from the existing pool."""
import bpy, os, math, random, json, struct
import numpy as np
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'output', 'pool_room_mold')
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, 'output', 'pool_room_recording', 'PoolRoom_Recording_Editable.blend'))
scene = bpy.context.scene
random.seed(37)

def select(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]

# Preserve the room shell and a restrained set of props.
for ob in list(scene.objects):
    if ob.type == 'MESH' and (ob.name.startswith('Water') or
        (ob.name.startswith('Prop_') and not ob.name.startswith(('Prop_Chair', 'Prop_SwimRing', 'Prop_Duck', 'Prop_OpeningBanner')))):
        bpy.data.objects.remove(ob, do_unlink=True)
architecture = [o for o in scene.objects if o.type == 'MESH' and not o.name.startswith('Prop_')]

def hash3(x,y,z):
    return np.mod(np.sin(x*127.1+y*311.7+z*74.7)*43758.5453,1)

def noise(x,y,z):
    ix,iy,iz=np.floor(x),np.floor(y),np.floor(z)
    fx,fy,fz=x-ix,y-iy,z-iz
    fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);fz=fz*fz*(3-2*fz)
    out=np.zeros_like(x)
    for a in (0,1):
        for b in (0,1):
            for c in (0,1):
                out+=hash3(ix+a,iy+b,iz+c)*(fx if a else 1-fx)*(fy if b else 1-fy)*(fz if c else 1-fz)
    return out

def field(x,y,z):
    return .52*noise(x,y,z)+.27*noise(x*2.13+13,y*2.13,z*2.13)+.14*noise(x*5.4,y*5.4+27,z*5.4)+.07*noise(x*15.1,y*15.1,z*15.1)

print('BUILD: mold atlas', flush=True)
N=4096
reuse_atlas=os.path.exists(os.path.join(OUT,'Room3_Mold_Atlas_4K.png'))
pixels=np.ones((N,N,4),dtype=np.float32);pixels[:,:,:3]=.35
mask=np.zeros((N,N),dtype=bool)
for ob in ([] if reuse_atlas else architecture):
    me=ob.data;me.calc_loop_triangles();uv=me.uv_layers.active.data
    for tri in me.loop_triangles:
        uvp=np.array([uv[l].uv[:] for l in tri.loops])*N
        world=np.array([(ob.matrix_world@me.vertices[i].co)[:] for i in tri.vertices])
        lo=np.maximum(np.floor(uvp.min(0)).astype(int),0);hi=np.minimum(np.ceil(uvp.max(0)).astype(int),N-1)
        if np.any(hi<lo):continue
        yy,xx=np.mgrid[lo[1]:hi[1]+1,lo[0]:hi[0]+1];x=xx+.5;y=yy+.5
        a,b,c=uvp;den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(den)<1e-9:continue
        w0=((b[1]-c[1])*(x-c[0])+(c[0]-b[0])*(y-c[1]))/den
        w1=((c[1]-a[1])*(x-c[0])+(a[0]-c[0])*(y-c[1]))/den;w2=1-w0-w1
        inside=(w0>=0)&(w1>=0)&(w2>=0)
        if not inside.any():continue
        co=w0[...,None]*world[0]+w1[...,None]*world[1]+w2[...,None]*world[2]
        X,Y,Z=co[...,0],co[...,1],co[...,2];name=ob.name
        normal=np.abs(np.cross(world[1]-world[0],world[2]-world[0]));axis=normal.argmax()
        u,v=(X,Y) if axis==2 else ((Y,Z) if axis==0 else (X,Z))
        base=np.array([.58,.62,.63]);size=.38
        if name.startswith('Deck'):base=np.array([.42,.47,.48]);size=.6
        if name.startswith(('Pool','Ramp')):base=np.array([.32,.48,.53]);size=.25
        if name.startswith('Ceiling'):base=np.array([.43,.47,.49]);size=0
        shade=.83+.15*(X+8)/16
        shade-=.09*np.exp(-np.abs(Z)*2)
        shade-=.07*(np.exp(-np.abs(Y)*.8)+np.exp(-np.abs(24-Y)*.8))
        f=field(X*1.9,Y*1.9,Z*1.9);fine=noise(X*48,Y*48,Z*48)
        col=np.broadcast_to(base,(*X.shape,3)).copy()*shade[...,None]
        col+=(f-.5)[...,None]*.045
        if size:
            fu=np.mod(u,size);fv=np.mod(v,size)
            grout=(np.minimum(fu,size-fu)<.005)|(np.minimum(fv,size-fv)<.005)
            col-=grout[...,None]*.065
        # Humid tide line, floor edges, and vertical trails below high windows.
        if name.startswith(('Pool','Ramp')):
            wet=np.exp(-((Z+.32)/.33)**2) if axis!=2 else .5+.3*np.exp(-np.minimum.reduce([abs(X+4),abs(X-6),abs(Y-20)])*2)
            streak=noise(u*14,u*0,Z*.65)
            wet=wet+(.5+.5*streak)*np.exp(-((Z+.7)/.58)**2)
        elif name.startswith('Deck'):
            edge=np.minimum.reduce([abs(X+8),abs(X-8),abs(Y-24),abs(X+4),abs(X-6)])
            wet=.25+.75*np.exp(-edge*1.4)
        else:
            wet=np.exp(-np.maximum(Z,0)*1.1)
            wet+=.5*np.exp(-abs(Z-3.5)*3)*(name.startswith('Wall_Window'))
            wet+=.23*np.exp(-abs(Z-5)*4)
        colony=np.clip((f-.39)*4.5,0,1)*np.clip(wet,0,1)
        colony*=.6+.4*fine
        fungus=np.stack([.13+.07*f,.16+.08*f,.12+.07*f],axis=-1)
        col=col*(1-colony[...,None]*.85)+fungus*colony[...,None]*.85
        if axis!=2 and not name.startswith('Window'):
            drip=noise(u*20,u*0,Z*.3)
            drip=np.clip((drip-.59)*4,0,.65)
            drip*=np.exp(-abs(Z-(-.35 if name.startswith('Pool') else .5))*.85)
            col*=1-drip[...,None]*.6
        if name.startswith('Window'):col=np.ones_like(col)*np.array([.63,.71,.76])
        region=pixels[lo[1]:hi[1]+1,lo[0]:hi[0]+1,:3];region[inside]=np.clip(col[inside],.035,1)
        mask[lo[1]:hi[1]+1,lo[0]:hi[0]+1]|=inside
for it in range(0 if reuse_atlas else 8):
    old=mask.copy();rgb=pixels[:,:,:3].copy()
    for axis,shift in [(0,1),(0,-1),(1,1),(1,-1)]:
        take=(~mask)&np.roll(old,shift,axis)
        pixels[:,:,:3][take]=np.roll(rgb,shift,axis)[take];mask[take]=True
atlas=bpy.data.images.new('Room3_Mold_Atlas_4K',width=N,height=N,alpha=False)
atlas.filepath_raw=os.path.join(OUT,'Room3_Mold_Atlas_4K.png');atlas.file_format='PNG'
if not reuse_atlas:
    atlas.pixels.foreach_set(pixels.ravel());atlas.update();atlas.save()
atlas=bpy.data.images.load(atlas.filepath_raw,check_existing=False);atlas.pack()
m=bpy.data.materials.new('MoldRoom_BakedAmbient');m.use_nodes=True;m.node_tree.nodes.clear()
t=m.node_tree.nodes.new('ShaderNodeTexImage');t.image=atlas
e=m.node_tree.nodes.new('ShaderNodeEmission');q=m.node_tree.nodes.new('ShaderNodeOutputMaterial')
m.node_tree.links.new(t.outputs['Color'],e.inputs['Color']);m.node_tree.links.new(e.outputs[0],q.inputs['Surface'])
for ob in architecture:ob.data.materials.clear();ob.data.materials.append(m)
del pixels,mask

# Float on a waterline which has no visible water surface.
for ob in scene.objects:
    if ob.name.startswith('Prop_Duck'):
        ob.location=Vector((2.7,11.6,-.65))+(ob.location-Vector((4.6,6.4,-.12)))*3.0
        ob.scale*=3.0
    elif ob.name.startswith('Prop_SwimRing'):ob.location=(-.7,12.6,-.65)
    elif ob.name.startswith('Prop_OpeningBanner'):
        # A detached banner folded against the far wall, text facing the pool.
        for vert in ob.data.vertices:
            x,y,z=vert.co;u=(x+5)/6
            vert.co=(x,y-.35-.16*math.sin(u*math.tau*3),.08+(z-3.095)*(.25+.45*abs(math.cos(u*math.pi))))
        ob.data.materials[0].use_backface_culling=False

def material(name,color,rough=.85,metal=0):
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
    m.node_tree.nodes.clear()
    p=m.node_tree.nodes.new('ShaderNodeBsdfPrincipled');q=m.node_tree.nodes.new('ShaderNodeOutputMaterial')
    m.node_tree.links.new(p.outputs['BSDF'],q.inputs['Surface']);p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    return m
rootm=material('Fungus_AshenSage',(.23,.31,.25))
tipm=material('Fungus_PearlescentTips',(.31,.4,.43),.48,.25)
darkm=material('Drain_DarkMetal',(.055,.075,.077),.8,.55)

# Build a few sparse three-dimensional colonies in one mesh rather than hundreds of objects.
verts=[];faces=[];mids=[]
def tube(points,radius,mi=0):
    offset=len(verts);sides=6
    for i,point in enumerate(points):
        tangent=Vector(points[min(i+1,len(points)-1)])-Vector(points[max(0,i-1)])
        tangent.normalize();right=tangent.cross(Vector((0,1,0)))
        if right.length<.01:right=tangent.cross(Vector((1,0,0)))
        right.normalize();up=tangent.cross(right).normalized();r=radius*(1-.77*i/(len(points)-1))
        for j in range(sides):verts.append(Vector(point)+r*(right*math.cos(j*math.tau/sides)+up*math.sin(j*math.tau/sides)))
    for i in range(len(points)-1):
        for j in range(sides):
            a=offset+i*sides+j;b=offset+i*sides+(j+1)%sides
            faces.append((a,b,b+sides,a+sides));mids.append(mi)
def branch(start,direction,length,radius,depth):
    p=Vector(start);d=Vector(direction).normalized();points=[p.copy()]
    for k in range(5):
        d=(d+Vector((random.uniform(-.22,.22),random.uniform(-.1,.1),random.uniform(-.12,.23)))).normalized()
        p=p+d*length/5;points.append(p.copy())
    tube(points,radius,0 if depth>1 else 1)
    if depth:
        for sign in (-1,1):
            newdir=d+Vector((sign*random.uniform(.45,.95),random.uniform(-.15,.15),random.uniform(-.15,.5)))
            branch(points[random.choice([3,4,5])],newdir,length*.6,radius*.64,depth-1)
for center in [(-2,23.5,.05),(7.7,15,.05),(-7.7,18,.03)]:
    for i in range(9):
        branch(Vector(center)+Vector((random.uniform(-.5,.5),random.uniform(-.2,.2),0)),(random.uniform(-.6,.6),-.1,1),random.uniform(.55,.95),random.uniform(.025,.055),3)
me=bpy.data.meshes.new('SparseBranchingColonies');me.from_pydata(verts,[],faces);me.update()
ob=bpy.data.objects.new('SparseBranchingColonies',me);scene.collection.objects.link(ob)
me.materials.append(rootm);me.materials.append(tipm)
for p,mi in zip(me.polygons,mids):p.material_index=mi;p.use_smooth=True

def box(name,loc,dim,mat):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.dimensions=dim
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(mat);return o
# Dry drains anchor the missing-water illusion.
for x,y in [(1,9),(1,17)]:
    box('Drain recess',(x,y,-1.194),(.45,.32,.008),darkm)
    for i in range(8):box('Drain grate',(x-.19+i*.054,y,-1.181),(.017,.30,.014),tipm)
for y in [6,12,18]:
    box('Wall drain',(5.985,y,-.42),(.018,.32,.15),darkm)
    for z in [-.46,-.42,-.38]:box('Wall drain grille',(5.97,y,z),(.017,.30,.009),tipm)

# Shadow patches baked into small opaque floor surfaces make the suspended props readable.
# These are static model details, not water planes or physics.
shadowmat=material('SoftContact_Shadow',(.10,.14,.13))
# Keep floors genuinely dry: no transparent ripple planes.

assets=[o for o in scene.objects if o.type=='MESH']
# Join preserves differently named UV layers as separate sets. Consolidate the
# active coordinates first so each material samples its own correct mapping.
for obj in assets:
    layers=obj.data.uv_layers
    active=layers.active
    if active:
        for layer in list(layers):
            if layer!=active:layers.remove(layer)
        active.name='UVMap'
select(assets)
bpy.context.view_layer.objects.active=architecture[0]
bpy.ops.object.join();whole=bpy.context.object;whole.name='Room03_EmptyPool_Mold_COMPLETE'
scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
whole['description']='Dry pool, mold and tide marks, three-dimensional fungal colonies, floating duck and ring. Single-object static VR prototype.'
whole['units']='meters'
path=os.path.join(OUT,'Room03_Mold_ReadyToImport.glb')
bpy.ops.export_scene.gltf(filepath=path,export_format='GLB',use_selection=True,export_yup=True,export_cameras=False,export_lights=False)
# Carry the atlas as glTF unlit base color for stable lighting in the headset.
raw=open(path,'rb').read();ln=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+ln]);tail=raw[20+ln:]
for mat in doc['materials']:
    mat['doubleSided']=True
    if mat['name']=='MoldRoom_BakedAmbient':
        tex=mat.pop('emissiveTexture');mat.pop('emissiveFactor',None)
        mat['pbrMetallicRoughness']={'baseColorTexture':tex,'metallicFactor':0,'roughnessFactor':1}
        mat.setdefault('extensions',{})['KHR_materials_unlit']={}
        doc['extensionsUsed']=sorted(set(doc.get('extensionsUsed',[])+['KHR_materials_unlit']))
j=json.dumps(doc,separators=(',',':')).encode();j+=b' '*((-len(j))%4)
open(path,'wb').write(struct.pack('<III',0x46546c67,2,20+len(j)+len(tail))+struct.pack('<II',len(j),0x4e4f534a)+j+tail)
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.resolution_x=1440;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'
for light in [o for o in scene.objects if o.type=='LIGHT']:
    light.data.energy*=.22
scene.camera.location=(-5.4,2.1,1.65)
scene.camera.rotation_euler=(Vector((.8,14,.5))-scene.camera.location).to_track_quat('-Z','Y').to_euler();scene.camera.data.lens=20
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'Room03_Mold.blend'))
print('BUILD: exported, checking actual GLB',flush=True)
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=path)
meshes=[o for o in scene.objects if o.type=='MESH']
assert len(meshes)==1, len(meshes)
triangles=sum(len(p.vertices)-2 for o in meshes for p in o.data.polygons)
report={'file':os.path.basename(path),'mesh_objects':len(meshes),'triangles':triangles,'materials':len(doc['materials']),'size_mb':round(os.path.getsize(path)/1024**2,2),'embedded_images':len(doc.get('images',[])),'dimensions_m':list(meshes[0].dimensions),'water_surface':False,'validation':'Exported GLB reimported into Blender; single mesh confirmed. ShapesXR not tested on headset.'}
with open(os.path.join(OUT,'model_check.json'),'w',encoding='utf8') as f:json.dump(report,f,ensure_ascii=False,indent=2)
scene.render.filepath=os.path.join(OUT,'preview_room.png');bpy.ops.render.render(write_still=True)
scene.camera.location=(-3.2,7.5,1.4)
scene.camera.rotation_euler=(Vector((1,12.4,-.6))-scene.camera.location).to_track_quat('-Z','Y').to_euler();scene.camera.data.lens=25
scene.render.filepath=os.path.join(OUT,'preview_pool.png');bpy.ops.render.render(write_still=True)
print('ROOM3_COMPLETE',json.dumps(report),flush=True)
