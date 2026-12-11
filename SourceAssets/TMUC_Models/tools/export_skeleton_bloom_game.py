"""Create a lighter static export and verify both export formats by round-trip import."""
import bpy,bmesh,os,json
from mathutils import Vector
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT=os.path.join(ROOT,'output','Skeleton_Bloom_v1')
bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT,'Skeleton_Bloom.blend'))
asset=bpy.data.collections['01_ASSET_Export']
targets={'Skeleton_Body':14500,'Skull_Cranium':11000,'Skull_JawAndTeeth':2400,'Chair_CurvedShell':2600,'Chair_TaperedLegs':176,'Flowers_PetalsAndPollen':13000,'Flowers_StemsAndLeaves':4500,'Growth_MossAndLichen':14000,'Growth_HangingMycelium':6500,'Slippers_Pair':1200}
before={};after={}
for o in asset.objects:
 if o.type!='MESH':continue
 o.data.calc_loop_triangles();n=len(o.data.loop_triangles);before[o.name]=n
 if n>targets[o.name]:
  bpy.context.view_layer.objects.active=o
  mod=o.modifiers.new('Game mesh simplification','DECIMATE');mod.ratio=targets[o.name]/n
  mod.use_collapse_triangulate=True
  bpy.ops.object.modifier_apply(modifier=mod.name)
 o.data.calc_loop_triangles();after[o.name]=len(o.data.loop_triangles)
bpy.ops.object.select_all(action='DESELECT')
for o in asset.objects:o.select_set(True)
bpy.context.view_layer.objects.active=bpy.data.objects['Skeleton_Body']
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,'Skeleton_Bloom_Game.glb'),export_format='GLB',use_selection=True,export_apply=True,export_animations=False,export_cameras=False,export_lights=False)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT,'Skeleton_Bloom_Game.fbx'),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False,mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'Skeleton_Bloom_Game.blend'))
scene=bpy.context.scene;scene.camera=bpy.data.objects['Camera_Hero'];scene.cycles.samples=40
scene.render.resolution_x=1000;scene.render.resolution_y=1200;scene.render.filepath=os.path.join(OUT,'preview_game.png')
bpy.ops.render.render(write_still=True)

# A material-colored botanical component can be reused independently from the figure.
# Keep the assembled prop hierarchy and positions unchanged in the main exports.
report={'detailed_triangles':sum(before.values()),'game_triangles':sum(after.values()),'game_components':after,'roundtrip':{}}
for fmt in ['glb','fbx']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 path=os.path.join(OUT,'Skeleton_Bloom_Game.'+fmt)
 if fmt=='glb':bpy.ops.import_scene.gltf(filepath=path)
 else:bpy.ops.import_scene.fbx(filepath=path)
 obs=[o for o in bpy.context.scene.objects if o.type=='MESH']
 bounds=[o.matrix_world@Vector(c) for o in obs for c in o.bound_box]
 size=[max(v[i] for v in bounds)-min(v[i] for v in bounds) for i in range(3)]
 counts={}
 for o in obs:o.data.calc_loop_triangles();counts[o.name]=len(o.data.loop_triangles)
 report['roundtrip'][fmt]={'mesh_objects':len(obs),'triangles':sum(counts.values()),'bounds_metres':size,'material_count':len({m.name for o in obs for m in o.data.materials if m}),'no_cameras_or_lights':not any(o.type in {'CAMERA','LIGHT'} for o in bpy.context.scene.objects),'no_armature':not any(o.type=='ARMATURE' for o in bpy.context.scene.objects)}
 assert len(obs)==10, 'Missing model components in '+fmt
 assert report['roundtrip'][fmt]['no_cameras_or_lights'], 'Preview leaked into '+fmt
 assert 1.3<size[2]<1.7, 'Unexpected units or orientation in '+fmt
 assert not any(o.type=='MESH' and not len(o.data.vertices) for o in obs)
with open(os.path.join(OUT,'validation.json'),'w') as f:json.dump(report,f,indent=2)
print('ROUNDTRIP_VALIDATED',json.dumps(report),flush=True)
