"""Close-up previews of level-1 props (chairs, cabinet and kickboards, lifeguard chair, swim ring).
blender -b --factory-startup --disable-autoexec --python tools/render_props.py
Uses the lighting saved in output/01_Pool_Normal/PoolHall_01_Normal.blend; writes output/_renders/Props_*.png."""
import bpy, os
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'output', '_renders')
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, 'output', '01_Pool_Normal', 'PoolHall_01_Normal.blend'))
scene = bpy.context.scene
scene.render.engine = 'CYCLES'; scene.cycles.samples = 96; scene.cycles.use_denoising = True
scene.cycles.transparent_max_bounces = 64
try:
    pref = bpy.context.preferences.addons['cycles'].preferences; pref.compute_device_type = 'OPTIX'; pref.get_devices()
    for d in pref.devices:
        d.use = d.type == 'OPTIX'
    scene.cycles.device = 'GPU'
except Exception as e:
    print('GPU fallback:', e)


def at(name):
    o = bpy.data.objects[name]
    return o.matrix_world @ (sum((Vector(c) for c in o.bound_box), Vector()) / 8)


shots = [('Props_Chairs.png', at('Chair_02'), (1.3, -1.0, .75), 35),
         ('Props_Cabinet.png', at('Cabinet_Kickboard'), (1.3, -1.1, .35), 32),
         ('Props_Lifeguard.png', at('Prop_LifeguardChair'), (-1.6, -1.4, .2), 30),
         ('Props_SwimRing.png', at('Item_SwimRing'), (.7, -.8, .55), 40)]
for name, target, off, lens in shots:
    cd = bpy.data.cameras.new(name); cd.lens = lens
    cam = bpy.data.objects.new(name, cd); scene.collection.objects.link(cam)
    cam.location = target + Vector(off)
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1400, 950, 100
    scene.render.filepath = os.path.join(OUT, name)
    bpy.ops.render.render(write_still=True)
    print('PROP_RENDER', name, flush=True)
