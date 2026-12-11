import bpy, os, numpy as np, json, struct
from mathutils import Vector
ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
OUT=os.path.join(ROOT,'output','pool_room_recording')
bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT,'PoolRoom_Recording_Editable.blend'))
scene=bpy.context.scene
architecture=[o for o in scene.objects if o.type=='MESH' and not o.name.startswith(('Prop_','Water_'))]
atlas=bpy.data.images['Architecture_Baked_2K'];N=2048
# Deterministic soft spatial shading atlas replaces noisy low-sample GI.
# The image carries tile color and restrained depth cues, not dynamic lighting.
pixels=np.ones((N,N,4),dtype=np.float32);pixels[:,:,:3]=.73
mask=np.zeros((N,N),dtype=bool)
for ob in architecture:
    mesh=ob.data;mesh.calc_loop_triangles();uv=mesh.uv_layers.active.data
    for tri in mesh.loop_triangles:
        uvp=np.array([uv[l].uv[:] for l in tri.loops])*N
        world=np.array([(ob.matrix_world@mesh.vertices[i].co)[:] for i in tri.vertices])
        lo=np.maximum(np.floor(uvp.min(axis=0)).astype(int),0);hi=np.minimum(np.ceil(uvp.max(axis=0)).astype(int),N-1)
        if np.any(hi<lo):continue
        yy,xx=np.mgrid[lo[1]:hi[1]+1,lo[0]:hi[0]+1];x=xx+.5;y=yy+.5
        a,b,c=uvp;den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(den)<1e-9:continue
        w0=((b[1]-c[1])*(x-c[0])+(c[0]-b[0])*(y-c[1]))/den
        w1=((c[1]-a[1])*(x-c[0])+(a[0]-c[0])*(y-c[1]))/den;w2=1-w0-w1
        inside=(w0>=0)&(w1>=0)&(w2>=0)
        if not inside.any():continue
        co=w0[...,None]*world[0]+w1[...,None]*world[1]+w2[...,None]*world[2]
        X,Y,Z=co[...,0],co[...,1],co[...,2]
        name=ob.name
        base=np.array([.80,.815,.825])
        if name.startswith('Deck'):base=np.array([.66,.69,.71])
        if name.startswith(('Pool','Ramp')):base=np.array([.48,.66,.70])
        if name.startswith('Ceiling'):base=np.array([.78,.80,.82])
        shade=.92+.065*(X+8)/16
        shade-=.065*np.exp(-np.maximum(Z,0)*2.2)
        shade-=.035*(np.exp(-np.abs(Y)*2)+np.exp(-np.abs(24-Y)*2))
        col=base[None,None,:]*shade[...,None]
        if name.startswith(('Deck','Pool','Ramp')):
            normal=np.abs(np.cross(world[1]-world[0],world[2]-world[0]));axis=normal.argmax()
            u,v=(X,Y) if axis==2 else ((Y,Z) if axis==0 else (X,Z))
            size=.75 if name.startswith('Deck') else .25
            fu=np.mod(u,size);fv=np.mod(v,size)
            grout=(np.minimum(fu,size-fu)<.004)|(np.minimum(fv,size-fv)<.004)
            col-=grout[...,None]*.07
        if name.startswith('Window'):col=np.ones_like(col)*np.array([.94,.97,1])
        region=pixels[lo[1]:hi[1]+1,lo[0]:hi[0]+1,:3];region[inside]=col[inside]
        mask[lo[1]:hi[1]+1,lo[0]:hi[0]+1]|=inside
# Pad atlas islands, preventing edge seams under texture filtering.
for iteration in range(6):
    old=mask.copy();rgb=pixels[:,:,:3].copy()
    for axis,shift in [(0,1),(0,-1),(1,1),(1,-1)]:
        source=np.roll(old,shift,axis);take=(~mask)&source
        pixels[:,:,:3][take]=np.roll(rgb,shift,axis)[take];mask[take]=True
atlas.pixels.foreach_set(pixels.ravel());atlas.update()
atlas.filepath_raw=os.path.join(OUT,'Architecture_Baked_2K.png');atlas.save();atlas.pack()
# Reload saved pixels to invalidate Blender's previously packed image bytes.
clean=bpy.data.images.load(atlas.filepath_raw,check_existing=False);clean.pack()
for m in bpy.data.materials:
    if m.use_nodes:
        for node in m.node_tree.nodes:
            if node.type=='TEX_IMAGE' and node.image==atlas:node.image=clean
def portable_unlit(path):
    data=open(path,'rb').read();length=struct.unpack_from('<I',data,12)[0]
    doc=json.loads(data[20:20+length]);tail=data[20+length:]
    for m in doc.get('materials',[]):
        if m['name'].startswith('MAT_Architecture'):
            tex=m.pop('emissiveTexture');m.pop('emissiveFactor',None)
            m['pbrMetallicRoughness']={'baseColorTexture':tex,'metallicFactor':0,'roughnessFactor':1}
            m.setdefault('extensions',{})['KHR_materials_unlit']={}
            doc['extensionsUsed']=sorted(set(doc.get('extensionsUsed',[])+['KHR_materials_unlit']))
    j=json.dumps(doc,separators=(',',':')).encode();j+=b' '*((-len(j))%4)
    open(path,'wb').write(struct.pack('<III',0x46546c67,2,20+len(j)+len(tail))+struct.pack('<II',len(j),0x4e4f534a)+j+tail)
assets=[o for o in scene.objects if o.type=='MESH']
def select(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]
select(assets)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,'PoolRoom_ReadyToImport.glb'),export_format='GLB',use_selection=True)
for name,obs in [('Architecture',architecture),('Water',[o for o in assets if o.name.startswith('Water')]),('Props',[o for o in assets if o.name.startswith('Prop_')])]:
    select(obs);bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,'optional_modules',name+'.glb'),export_format='GLB',use_selection=True)
portable_unlit(os.path.join(OUT,'PoolRoom_ReadyToImport.glb'))
portable_unlit(os.path.join(OUT,'optional_modules','Architecture.glb'))
scene.camera.location=(-5.5,2.2,1.65)
scene.camera.rotation_euler=(Vector((1.2,14,.9))-scene.camera.location).to_track_quat('-Z','Y').to_euler();scene.camera.data.lens=21
scene.render.resolution_x=1440;scene.render.resolution_y=900;scene.cycles.samples=24
select(assets);bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'PoolRoom_Recording_Editable.blend'))
# Round-trip the actual delivery GLB, keeping only inspection camera/lights.
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=os.path.join(OUT,'PoolRoom_ReadyToImport.glb'))
scene.render.filepath=os.path.join(OUT,'preview_blender.png');bpy.ops.render.render(write_still=True)
print('ROUNDTRIP_RENDER_COMPLETE',flush=True)
