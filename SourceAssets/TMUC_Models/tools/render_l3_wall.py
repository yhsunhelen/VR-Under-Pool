"""Extra level-3 previews of the wall growth around chair 2 (the figure, branch fan and lichen walls).
blender -b --factory-startup --disable-autoexec --python tools/render_l3_wall.py
Uses the lighting saved in output/03_Pool_Inverted/PoolHall_03_Inverted.blend; writes preview_07/08/09."""
import bpy, os
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'output', '03_Pool_Inverted')
bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT, 'PoolHall_03_Inverted.blend'))
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 96
scene.cycles.use_denoising = True
scene.cycles.transparent_max_bounces = 64   # many overlapping alpha cards; the default turns them black
try:
    pref = bpy.context.preferences.addons['cycles'].preferences
    pref.compute_device_type = 'OPTIX'; pref.get_devices()
    for d in pref.devices:
        d.use = d.type == 'OPTIX'
    scene.cycles.device = 'GPU'
except Exception as e:
    print('GPU fallback:', e)

shots = [
    ('preview_07_wall_figure.png', (-4.55, 11.7, 1.35), (-6.85, 13.55, .95), 30, (1600, 1000)),   # figure + fan close
    ('preview_08_wall_growth.png', (-2.6, 7.4, 1.7), (-7.0, 14.5, 2.2), 24, (1600, 1000)),         # long wall, lichen
    ('preview_09_wall_detail.png', (-5.6, 14.6, 1.25), (-7.0, 13.1, 1.15), 40, (1400, 1000)),       # fan and wall up close
]
for name, loc, target, lens, res in shots:
    cam_data = bpy.data.cameras.new(name); cam_data.lens = lens
    cam = bpy.data.objects.new(name, cam_data); scene.collection.objects.link(cam)
    cam.location = loc
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.filepath = os.path.join(OUT, name)
    bpy.ops.render.render(write_still=True)
    print('WALL_RENDER', name, flush=True)
