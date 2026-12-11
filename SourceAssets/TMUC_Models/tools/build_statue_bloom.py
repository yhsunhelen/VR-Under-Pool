"""Statue Bloom v1: the lichen-covered stone child on chair 2 (level 3, colour version).

Replaces the overgrown skeleton. A child-sized marble figure sits slumped on the chair, head bowed over
the goggles in its lap, bare feet dangling above the slippers. It is broken: the crown and the right side
of the head have split open on a hollow, dark inside that flowers grow out of; the left arm has snapped
above the elbow and the forearm lies on the floor. Stone pigeons share the room with it: one perched on
the chair back, three loose ones (one headless) that the level script places around the hall.

Modelling: metaball sculpting (smooth, statue-like masses) -> mesh -> decimate -> exact booleans for the
breaks (the cutters' faces become broken stone and the hollow) -> UV unwrap -> a procedural marble and
lichen shader plus AO baked into one 2048 texture. Three materials: MAT_ST_StoneBaked (statue, arm,
pigeons), MAT_ST_Swatch (moss, goggles, sprout; 256 px swatches) and MAT_ST_Growth (alpha-clipped plant
cards, the Skeleton Bloom v2 atlas). Blender Z up, metres, the figure faces -Y, origin on the floor under
chair 2 (same frame as Skeleton Bloom v2). Baking runs Cycles, so a build takes a few minutes.
Run:  python tools/make_skeleton_bloom_textures.py; python tools/make_statue_textures.py
      blender -b --factory-startup --disable-autoexec --python tools/build_statue_bloom.py
"""
import bpy, bmesh, math, random, os, json
from math import sin, cos, pi, radians
from mathutils import Vector, Matrix, noise

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'output', 'Statue_Bloom_v1')
TEX = os.path.join(OUT, 'textures')
rnd = random.Random(7)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
ASSET = bpy.data.collections.new('01_ASSET_Export'); scene.collection.children.link(ASSET)
STAGE = bpy.data.collections.new('90_PREVIEW_DoNotExport'); scene.collection.children.link(STAGE)
WORK = bpy.data.collections.new('99_WORK'); scene.collection.children.link(WORK)
root = bpy.data.objects.new('StatueBloom_v1', None); ASSET.objects.link(root)
root['tmuc_role'] = 'decor'


# ---------------------------------------------------------------- materials
def img(name):
    return bpy.data.images.load(os.path.join(TEX, name), check_existing=True)


STONE = bpy.data.materials.new('MAT_ST_Swatch'); STONE.use_nodes = True
_nt = STONE.node_tree; _p = _nt.nodes['Principled BSDF']
_t = _nt.nodes.new('ShaderNodeTexImage'); _t.image = img('T_ST_Swatch.png'); _t.interpolation = 'Closest'
_e = _nt.nodes.new('ShaderNodeTexImage'); _e.image = img('T_ST_SwatchEmit.png'); _e.interpolation = 'Closest'
_nt.links.new(_t.outputs['Color'], _p.inputs['Base Color']); _nt.links.new(_e.outputs['Color'], _p.inputs['Emission Color'])
_p.inputs['Emission Strength'].default_value = 4.0; _p.inputs['Roughness'].default_value = .58

GROWTH = bpy.data.materials.new('MAT_ST_Growth'); GROWTH.use_nodes = True
_nt = GROWTH.node_tree; _p = _nt.nodes['Principled BSDF']
_t = _nt.nodes.new('ShaderNodeTexImage'); _t.image = img('T_ST_Growth.png')
_nt.links.new(_t.outputs['Color'], _p.inputs['Base Color']); _nt.links.new(_t.outputs['Alpha'], _p.inputs['Alpha'])
_p.inputs['Roughness'].default_value = .8; GROWTH.use_backface_culling = False

CUT_BROKEN = bpy.data.materials.new('CUT_Broken')     # boolean cutter tags, read by the bake shaders
CUT_VOID = bpy.data.materials.new('CUT_Void')

# Swatch numbers in T_ST_Swatch.png (4 x 4, row-major from the top).
CAV, CAV2, MOSS = 0, 1, (2, 3, 4, 5)
SPROUT, GLOW = 8, 9


def sw_uv(k):
    return (((k % 4) + .5) / 4, 1 - ((k // 4) + .5) / 4)


def cell_uv(i):
    """(u0, v0, u1, v1) of plant-atlas cell i (4 x 2 cells, same as Skeleton Bloom v2)."""
    u0 = (i % 4) * .25
    v1 = 1. if i < 4 else .5
    return u0 + .004, v1 - .5 + .004, u0 + .25 - .004, v1 - .004


# ---------------------------------------------------------------- metaball sculpting
def to_mesh(ob):
    deps = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(deps))
    return me


def meta(name, elems, res=.011):
    """elems: ('ball', co, r) / ('ell', co, (rx, ry, rz), rot3x3) / ('neg', co, r). Returns a mesh object."""
    mb = bpy.data.metaballs.new(name + 'MB'); mb.resolution = res; mb.render_resolution = res; mb.threshold = .6
    ob = bpy.data.objects.new(name + 'MB', mb); WORK.objects.link(ob)
    for e in elems:
        el = mb.elements.new()
        el.co = e[1]; el.stiffness = 2.
        if e[0] in ('ball', 'neg'):
            el.type = 'BALL'; el.radius = e[2] / CAL
            el.use_negative = e[0] == 'neg'
        else:
            el.type = 'ELLIPSOID'; el.radius = 1. / CAL
            el.size_x, el.size_y, el.size_z = e[2]
            el.rotation = e[3].to_quaternion() if len(e) > 3 else (1, 0, 0, 0)
    me = to_mesh(ob); me.name = name
    mo = bpy.data.objects.new(name, me); WORK.objects.link(mo)
    bpy.data.objects.remove(ob)
    return mo


CAL = 1.
_t = meta('Cal', [('ball', (0, 0, 0), 1.)], .05)
CAL = max(v.co.x for v in _t.data.vertices)           # surface radius of a lone ball of radius 1
bpy.data.objects.remove(_t)
print('METABALL_CAL', CAL)


def limb(elems, a, b, ra, rb, step=.45):
    a, b = Vector(a), Vector(b); n = max(2, int((b - a).length / (min(ra, rb) * step)) + 1)
    for i in range(n):
        t = i / (n - 1)
        elems.append(('ball', tuple(a.lerp(b, t)), ra + (rb - ra) * t))


def ell(elems, c, r, rot=None):
    elems.append(('ell', tuple(c), r, rot if rot is not None else Matrix.Identity(3)))


def along(a, b):
    """Rotation whose X axis runs a -> b (for ellipsoids lying along a limb)."""
    d = (Vector(b) - Vector(a)).normalized()
    return Vector((1, 0, 0)).rotation_difference(d).to_matrix()


# ---------------------------------------------------------------- pose (chair 2: seat ~0.43, front edge y -0.30)
PIVOT = Vector((0, .04, .50))
TILT = Matrix.Rotation(radians(24), 3, 'X')             # torso leans forwards (-Y)


def tor(p):
    return PIVOT + TILT @ (Vector(p) - PIVOT)


neck_top = tor((0, -.005, .95))
HEADR = TILT @ Matrix.Rotation(radians(24), 3, 'X') @ Matrix.Rotation(radians(-11), 3, 'Y')   # bowed, tipped to one side
HEAD_C = neck_top + HEADR @ Vector((0, -.012, .085))


def hp(p):
    return HEAD_C + HEADR @ Vector(p)


E = []
# Torso and pelvis.
ell(E, (0, .03, .505), (.115, .095, .075))
ell(E, tor((0, .02, .62)), (.105, .08, .09), TILT)
ell(E, tor((0, .015, .73)), (.12, .078, .085), TILT)
for s in (-1, 1):
    E.append(('ball', tuple(tor((s * .105, .02, .815))), .055))                   # shoulders
E.append(('ball', tuple(tor((0, .01, .83))), .06))
limb(E, tor((0, .01, .86)), neck_top, .036, .03)
# Head: cranium, face, chin, nose, ears; shallow eye sockets.
ell(E, hp((0, .012, .012)), (.074, .082, .086), HEADR)
ell(E, hp((0, -.045, -.032)), (.056, .04, .05), HEADR)
E.append(('ball', tuple(hp((0, -.058, -.075))), .028))
E.append(('ball', tuple(hp((0, -.088, -.02))), .011))
for s in (-1, 1):
    ell(E, hp((s * .073, .005, -.005)), (.01, .018, .024), HEADR)
    E.append(('neg', tuple(hp((s * .03, -.094, .002))), .02))
# Legs: thighs on the seat, shins hanging, feet dangling (they do not reach the floor).
KNEE, ANKLE, TOE = {}, {}, {}
for s in (-1, 1):
    hip = Vector((s * .068, .0, .5)); KNEE[s] = Vector((s * .085, -.305, .485))
    ANKLE[s] = Vector((s * (.09 + .01 * s), -.345, .215)); TOE[s] = ANKLE[s] + Vector((s * .01, -.12, -.06))
    limb(E, hip, KNEE[s], .06, .045)
    limb(E, KNEE[s], ANKLE[s], .04, .027)
    E.append(('ball', tuple(KNEE[s] + Vector((0, -.012, .005))), .043))
    ell(E, ANKLE[s].lerp(TOE[s], .55), (.075, .032, .022), along(ANKLE[s], TOE[s]))
    E.append(('ball', tuple(ANKLE[s] + Vector((0, .015, -.01))), .03))
# Right arm (-X side) folds into the lap, the hand cupped over the goggles. Left arm hangs (cut later).
SH = {s: tor((s * .135, .02, .80)) for s in (-1, 1)}
EL_R = Vector((-.15, -.10, .62)); HAND_R = Vector((-.03, -.20, .565))
limb(E, SH[-1], EL_R, .036, .029); limb(E, EL_R, HAND_R, .028, .023)
ell(E, HAND_R + Vector((.02, -.01, -.005)), (.045, .032, .016), along(EL_R, HAND_R) @ Matrix.Rotation(radians(-20), 3, 'X'))
EL_L = Vector((.17, -.03, .60))
limb(E, SH[1], EL_L, .036, .029)
body = meta('ST_Statue', E, .0105)

# The left forearm, broken off and lying on the floor beside the chair.
FA0, FA1 = Vector((.30, -.36, .032)), Vector((.46, -.52, .03))
F = []
limb(F, FA0, FA1, .03, .025)
ell(F, FA1 + (FA1 - FA0).normalized() * .055, (.05, .034, .016), along(FA0, FA1))
frag = meta('ST_ArmFragment', F, .0105)


# ---------------------------------------------------------------- stone pigeons
def bird(name, headless=False, head_yaw=0., wing_up=False):
    B = []
    body_r = Matrix.Rotation(radians(-18), 3, 'X')
    ell(B, (0, 0, .075), (.034, .07, .04), body_r)
    B.append(('ball', (0, -.04, .088), .035))                                           # breast
    ell(B, (0, .085, .06), (.026, .05, .009), Matrix.Rotation(radians(14), 3, 'X'))      # tail
    for s in (-1, 1):
        ell(B, (s * .036, .02, .088 + (.02 if wing_up else 0)), (.012, .06, .032),
            Matrix.Rotation(radians(-12), 3, 'X') @ Matrix.Rotation(radians(s * (35 if wing_up else 8)), 3, 'Y'))
        limb(B, (s * .016, -.005, .04), (s * .018, -.01, .008), .007, .006)
        ell(B, (s * .018, -.025, .006), (.009, .022, .004))
    hy = Matrix.Rotation(radians(head_yaw), 3, 'Z')
    if not headless:
        limb(B, (0, -.05, .11), tuple(Vector((0, -.062, .14)) + hy @ Vector((0, -.008, 0))), .022, .018)
        B.append(('ball', tuple(Vector((0, -.062, .152)) + hy @ Vector((0, -.012, 0))), .026))
    else:
        limb(B, (0, -.045, .11), (0, -.055, .128), .03, .028)                            # neck stump
    ob = meta(name, B, .0075)
    if not headless:                                                                     # beak: a small cone
        bm = bmesh.new(); bm.from_mesh(ob.data)
        tip = Vector((0, -.062, .147)) + hy @ Vector((0, -.07, -.004))
        base = Vector((0, -.062, .152)) + hy @ Vector((0, -.034, -.004))
        d = (tip - base).normalized(); u = d.orthogonal().normalized(); w = d.cross(u)
        ring = [bm.verts.new(base + .006 * (u * cos(a) + w * sin(a))) for a in [k * pi / 3 for k in range(6)]]
        t = bm.verts.new(tip)
        for k in range(6):
            bm.faces.new((ring[k], ring[(k + 1) % 6], t))
        bm.to_mesh(ob.data); bm.free()
    return ob


birds = [bird('ST_Bird_A', head_yaw=25), bird('ST_Bird_B', head_yaw=-150), bird('ST_Bird_C', headless=True),
         bird('ST_Bird_D', head_yaw=60, wing_up=True)]


# ---------------------------------------------------------------- decimate and break
def decimate(ob, target):
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if tris > target:
        m = ob.modifiers.new('dec', 'DECIMATE'); m.ratio = target / tris
        me = to_mesh(ob); ob.modifiers.clear(); old = ob.data; ob.data = me; bpy.data.meshes.remove(old)


def cutter(name, c, r, seed, mat, squash=(1, 1, 1), rough=.35, rot=None):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.)
    for v in bm.verts:
        n = v.co.normalized()
        k = 1 + rough * noise.noise(n * 2.2 + Vector((seed, 0, 0))) + rough * .5 * noise.noise(n * 5 + Vector((0, seed, 0)))
        v.co = Vector((n.x * squash[0], n.y * squash[1], n.z * squash[2])) * r * k
        if rot is not None:
            v.co = rot @ v.co
        v.co += Vector(c)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me); WORK.objects.link(o); o.hide_render = True
    return o


def subtract(ob, cut):
    if not ob.data.materials:
        ob.data.materials.append(STONE)
    m = ob.modifiers.new('cut', 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.solver = 'EXACT'
    m.object = cut; m.material_mode = 'TRANSFER'
    me = to_mesh(ob); ob.modifiers.clear(); old = ob.data; ob.data = me; bpy.data.meshes.remove(old)


decimate(body, 5200)
decimate(frag, 420)
for b in birds:
    decimate(b, 420)
# Hollow head opened at the crown and the right temple/eye; the void is lined dark.
subtract(body, cutter('Void', hp((0, .01, .012)), .056, 3, CUT_VOID, (1., 1.08, 1.1), .12))
subtract(body, cutter('Crown', hp((-.05, .02, .085)), .072, 5, CUT_BROKEN, (1.15, .9, .8), .45))
# Left arm snapped above the elbow; a chip off the right knee.
stump = SH[1].lerp(EL_L, .55)
subtract(body, cutter('ArmBreak', stump + Vector((.02, -.04, -.06)), .075, 8, CUT_BROKEN, (1, 1, 1), .3))
subtract(body, cutter('KneeChip', KNEE[-1] + Vector((-.04, -.05, .03)), .03, 11, CUT_BROKEN, (1, 1, 1), .4))
subtract(frag, cutter('FragBreak', FA0 + Vector((-.04, .04, .0)), .05, 13, CUT_BROKEN, (1, 1, 1), .3))
subtract(birds[2], cutter('BirdNeck', (0, -.07, .155), .035, 17, CUT_BROKEN, (1, 1, 1), .3))
subtract(birds[3], cutter('BirdWing', (.07, .03, .1), .04, 19, CUT_BROKEN, (1, 1, 1), .4))


# ---------------------------------------------------------------- unwrap and bake: marble, lichen and AO in one texture
# Every stone piece gets its own UV islands in one 2048 atlas (statue 0.75 x 0.75, the small pieces in
# 0.25 cells). A procedural shader (veined marble, lobed lichen islands that gather on upward faces, fruiting
# dots, fresh breaks, the dark hollow) and a short-range AO pass are baked and multiplied together, so the
# lichen edges follow the surface instead of the faces and Unity only needs one plain texture.
BAKE_RES = 2048
CELLS = {body.name: (0, 0, .75), frag.name: (.75, 0, .25), birds[0].name: (.75, .25, .25), birds[1].name: (.75, .5, .25),
         birds[2].name: (.75, .75, .25), birds[3].name: (0, .75, .25)}


def srgb(c):
    return tuple(x ** 2.2 for x in c) + (1,)


def bake_material(kind, image):
    m = bpy.data.materials.new('BAKE_' + kind); m.use_nodes = True
    nt = m.node_tree; N, L = nt.nodes, nt.links; p = N['Principled BSDF']
    im = N.new('ShaderNodeTexImage'); im.image = image; N.active = im

    def node(t, **kw):
        n = N.new(t)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def ramp(inp, stops, interp='LINEAR'):
        r = node('ShaderNodeValToRGB'); r.color_ramp.interpolation = interp
        els = r.color_ramp.elements
        while len(els) < len(stops):
            els.new(0)
        for e, (pos, col) in zip(els, stops):
            e.position = pos; e.color = col
        L.new(inp, r.inputs['Fac']); return r

    def op(o, a, b=None, clamp=False):
        n = node('ShaderNodeMath', operation=o, use_clamp=clamp)
        for i, x in enumerate((a, b)):
            if x is None:
                continue
            if isinstance(x, (int, float)):
                n.inputs[i].default_value = x
            else:
                L.new(x, n.inputs[i])
        return n.outputs[0]

    def warp(src, scale, amount, detail=2):
        n = node('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
        L.new(src, n.inputs['Vector'])
        o = node('ShaderNodeVectorMath', operation='SUBTRACT'); L.new(n.outputs['Color'], o.inputs[0]); o.inputs[1].default_value = (.5, .5, .5)
        s_ = node('ShaderNodeVectorMath', operation='SCALE'); L.new(o.outputs[0], s_.inputs[0]); s_.inputs['Scale'].default_value = amount
        v = node('ShaderNodeVectorMath', operation='ADD'); L.new(src, v.inputs[0]); L.new(s_.outputs[0], v.inputs[1])
        return v.outputs[0]

    tc = node('ShaderNodeTexCoord')
    if kind == 'Void':
        p.inputs['Base Color'].default_value = srgb((.09, .09, .08)); return m
    if kind == 'Broken':
        g = node('ShaderNodeTexNoise'); g.inputs['Scale'].default_value = 260; L.new(tc.outputs['Object'], g.inputs['Vector'])
        r = ramp(g.outputs['Fac'], [(.35, srgb((.8, .79, .76))), (.65, srgb((.95, .94, .9)))])
        L.new(r.outputs['Color'], p.inputs['Base Color']); return m
    vec = warp(tc.outputs['Object'], 3, .12, 4)
    # Marble: veins from a distorted wave, cloudy mottling.
    wv = node('ShaderNodeTexWave', wave_type='BANDS'); wv.inputs['Scale'].default_value = 2.4
    wv.inputs['Distortion'].default_value = 9; wv.inputs['Detail'].default_value = 5; L.new(vec, wv.inputs['Vector'])
    vr = ramp(wv.outputs['Fac'], [(0., srgb((.72, .72, .71))), (.022, srgb((.86, .84, .8))), (1., srgb((.88, .86, .82)))])
    mo = node('ShaderNodeTexNoise'); mo.inputs['Scale'].default_value = 7; L.new(vec, mo.inputs['Vector'])
    mr = ramp(mo.outputs['Fac'], [(.3, srgb((.88, .88, .86))), (.7, srgb((1., .99, .96)))])
    marble = node('ShaderNodeMix', data_type='RGBA', blend_type='MULTIPLY'); marble.inputs['Factor'].default_value = 1
    L.new(vr.outputs['Color'], marble.inputs[6]); L.new(mr.outputs['Color'], marble.inputs[7])
    # Coverage: patchy at large scale, more on faces that look up, less underneath.
    cn = node('ShaderNodeTexNoise'); cn.inputs['Scale'].default_value = 2.2; L.new(tc.outputs['Object'], cn.inputs['Vector'])
    nz = node('ShaderNodeSeparateXYZ'); L.new(tc.outputs['Normal'], nz.inputs[0])
    cov = op('ADD', op('MULTIPLY', op('SUBTRACT', cn.outputs['Fac'], .5), 1.6), op('MULTIPLY', nz.outputs['Z'], .32))
    cov = op('ADD', cov, .62, clamp=True)
    v2 = warp(vec, 40, .035)                                                 # lobed island edges
    PAL = [srgb(c) for c in ((.42, .52, .48), (.66, .54, .25), (.52, .27, .16), (.6, .48, .47), (.33, .4, .5), (.52, .52, .38))]
    col = marble.outputs[2]
    for scale, thr in ((6, .62), (18, .42)):
        vo = node('ShaderNodeTexVoronoi'); vo.inputs['Scale'].default_value = scale; L.new(v2, vo.inputs['Vector'])
        inside = op('SUBTRACT', op('MULTIPLY', cov, thr), vo.outputs['Distance'])     # > 0 inside an island
        mask = op('MULTIPLY', inside, 400, clamp=True)
        rim = op('SUBTRACT', 1, op('MULTIPLY', inside, 28, clamp=True))
        cs = node('ShaderNodeSeparateColor'); L.new(vo.outputs['Color'], cs.inputs[0])
        pr = ramp(cs.outputs['Red'], [(i / len(PAL), c) for i, c in enumerate(PAL)], 'CONSTANT')
        cream = node('ShaderNodeMix', data_type='RGBA'); L.new(op('MULTIPLY', rim, .55), cream.inputs['Factor'])
        L.new(pr.outputs['Color'], cream.inputs[6]); cream.inputs[7].default_value = srgb((.86, .83, .74))
        # Fruiting dots: tiny dark cups inside the islands.
        dv = node('ShaderNodeTexVoronoi'); dv.inputs['Scale'].default_value = 140; L.new(tc.outputs['Object'], dv.inputs['Vector'])
        dots = op('MULTIPLY', op('SUBTRACT', .14, dv.outputs['Distance']), 60, clamp=True)
        dots = op('MULTIPLY', dots, op('MULTIPLY', inside, 20, clamp=True))
        dm = node('ShaderNodeMix', data_type='RGBA'); L.new(dots, dm.inputs['Factor'])
        L.new(cream.outputs[2], dm.inputs[6]); dm.inputs[7].default_value = srgb((.25, .1, .08))
        mix = node('ShaderNodeMix', data_type='RGBA'); L.new(mask, mix.inputs['Factor'])
        L.new(col, mix.inputs[6]); L.new(dm.outputs[2], mix.inputs[7]); col = mix.outputs[2]
    L.new(col, p.inputs['Base Color'])
    return m


DIFF = bpy.data.images.new('ST_Diffuse', BAKE_RES, BAKE_RES); AO = bpy.data.images.new('ST_AO', BAKE_RES, BAKE_RES)
STONE_OBJS = [body, frag] + birds
for k, b in enumerate(birds):
    b.location = (5 + k, 0, 0)                         # out of each other's way while baking
world0 = bpy.data.worlds.new('BakeWorld'); scene.world = world0; world0.light_settings.distance = .14
scene.render.engine = 'CYCLES'; scene.cycles.samples = 48
try:
    pref = bpy.context.preferences.addons['cycles'].preferences; pref.compute_device_type = 'OPTIX'; pref.get_devices()
    for d in pref.devices:
        d.use = d.type == 'OPTIX'
    scene.cycles.device = 'GPU'
except Exception as e:
    print('GPU fallback:', e)
for ob in STONE_OBJS:
    if not ob.data.materials:
        ob.data.materials.append(STONE)
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=radians(60), island_margin=.006)
    bpy.ops.object.mode_set(mode='OBJECT')
    u0, v0, sz = CELLS[ob.name]
    for d in ob.data.uv_layers.active.data:
        d.uv = (u0 + .004 + d.uv.x * (sz - .008), v0 + .004 + d.uv.y * (sz - .008))
    for p in ob.data.polygons:
        p.use_smooth = True
for img_, btype in ((DIFF, 'DIFFUSE'), (AO, 'AO')):
    mats = {n: bake_material(n, img_) for n in ('Stone', 'Broken', 'Void')}
    for ob in STONE_OBJS:
        for i, slot in enumerate(ob.material_slots):
            nm = slot.material.name if slot.material else ''
            slot.material = mats['Void' if 'Void' in nm else 'Broken' if 'Broken' in nm else 'Stone']
    bpy.ops.object.select_all(action='DESELECT')
    for ob in STONE_OBJS:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.bake(type=btype, pass_filter={'COLOR'} if btype == 'DIFFUSE' else set(), margin=8, use_clear=True)
    print('ST_BAKED', btype, flush=True)
import numpy as np
dpx = np.empty(BAKE_RES * BAKE_RES * 4, np.float32); DIFF.pixels.foreach_get(dpx)
apx = np.empty(BAKE_RES * BAKE_RES * 4, np.float32); AO.pixels.foreach_get(apx)
dpx = dpx.reshape(-1, 4); apx = apx.reshape(-1, 4)
dpx[:, :3] *= (.45 + .55 * apx[:, :1])
OUTIMG = bpy.data.images.new('T_ST_StoneBake', BAKE_RES, BAKE_RES)
OUTIMG.pixels.foreach_set(dpx.ravel())
OUTIMG.filepath_raw = os.path.join(TEX, 'T_ST_StoneBake.png'); OUTIMG.file_format = 'PNG'; OUTIMG.save()
# The final stone material is the baked texture; the swatch atlas stays on the moss and goggles.
BAKED = bpy.data.materials.new('MAT_ST_StoneBaked'); BAKED.use_nodes = True
_nt = BAKED.node_tree; _p = _nt.nodes['Principled BSDF']
_t = _nt.nodes.new('ShaderNodeTexImage'); _t.image = img('T_ST_StoneBake.png')
_nt.links.new(_t.outputs['Color'], _p.inputs['Base Color']); _p.inputs['Roughness'].default_value = .55
for ob in STONE_OBJS:
    ob.data.materials.clear(); ob.data.materials.append(BAKED)
    for p in ob.data.polygons:
        p.material_index = 0
    for o in list(ob.users_collection):
        o.objects.unlink(ob)
    ASSET.objects.link(ob); ob.parent = root; ob['tmuc_role'] = 'decor'
# Bird A perches on the chair-back top edge (chair 2 profile ends at y .27, z .98); the others are set
# out on the preview floor here and placed in the hall by build_pool_hall.py.
birds[0].location = (.16, .265, .985); birds[0].rotation_euler = (0, 0, radians(-25))
for b, loc, yaw in zip(birds[1:], ((-.75, -.55, 0), (.85, -.95, 0), (-.95, -1.25, 0)), (30, -20, 140)):
    b.location = loc; b.rotation_euler = (0, 0, radians(yaw))


# ---------------------------------------------------------------- moss (solid) and plant cards
class MB:
    def __init__(self, name, material):
        self.name, self.mat = name, material
        self.v, self.f, self.uv = [], [], []

    def faces(self, verts, faces, swatch=None, uvs=None):
        n = len(self.v); self.v += [Vector(p) for p in verts]
        for k, f in enumerate(faces):
            self.f.append(tuple(n + i for i in f))
            if uvs is not None:
                self.uv.append(uvs[k])
            else:
                s = rnd.choice(swatch) if isinstance(swatch, tuple) else swatch
                self.uv.append([sw_uv(s)] * len(f))

    def sphere(self, c, r, swatch, seg=8, rings=4, m=None):
        c = Vector(c); v = []
        for j in range(rings + 1):
            t = pi * j / rings
            for i in range(seg):
                a = 2 * pi * i / seg
                p = Vector((r[0] * sin(t) * cos(a), r[1] * sin(t) * sin(a), r[2] * cos(t)))
                v.append(c + (m @ p if m is not None else p))
        f = [tuple(reversed((j * seg + i, j * seg + (i + 1) % seg, (j + 1) * seg + (i + 1) % seg, (j + 1) * seg + i)))
             for j in range(rings) for i in range(seg)]
        self.faces(v, f, swatch)

    def tube(self, pts, r, swatch, sides=5):
        pts = [Vector(p) for p in pts]; v = []
        for j, p in enumerate(pts):
            d = (pts[min(j + 1, len(pts) - 1)] - pts[max(0, j - 1)]).normalized()
            ref = Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))
            u = d.cross(ref).normalized(); w = d.cross(u).normalized()
            rad = r[j] if isinstance(r, (list, tuple)) else r
            v += [p + rad * (u * cos(2 * pi * i / sides) + w * sin(2 * pi * i / sides)) for i in range(sides)]
        f = [(j * sides + i, j * sides + (i + 1) % sides, (j + 1) * sides + (i + 1) % sides, (j + 1) * sides + i)
             for j in range(len(pts) - 1) for i in range(sides)]
        self.faces(v, f, swatch)

    def card(self, base, right, up, w, h, cell):
        base, right, up = Vector(base), Vector(right).normalized(), Vector(up).normalized()
        u0, v0, u1, v1 = cell_uv(cell)
        q = [base - right * w / 2, base + right * w / 2, base + right * w / 2 + up * h, base - right * w / 2 + up * h]
        self.faces(q, [(0, 1, 2, 3)], uvs=[[(u0, v0), (u1, v0), (u1, v1), (u0, v1)]])

    def tuft(self, base, h, cell, up=(0, 0, 1), w=None):
        up = Vector(up).normalized(); a = rnd.uniform(0, pi)
        for k in (0, 1):
            ang = a + k * pi / 2
            right = Vector((cos(ang), sin(ang), 0)); right = (right - up * right.dot(up)).normalized()
            self.card(base, right, up, w or h * .5, h, cell)

    def hang(self, top, length, cell, w=None, face=Vector((0, -1, 0))):
        right = Matrix.Rotation(rnd.uniform(-.5, .5), 3, 'Z') @ face.cross(Vector((0, 0, 1))).normalized()
        self.card(Vector(top) - Vector((0, 0, length)), right, (0, 0, 1), w or length * .5, length, cell)

    def build(self, role='decor'):
        me = bpy.data.meshes.new(self.name); me.from_pydata([tuple(p) for p in self.v], [], self.f)
        uvl = me.uv_layers.new(name='UVMap')
        for poly, fuv in zip(me.polygons, self.uv):
            for li, uv in zip(poly.loop_indices, fuv):
                uvl.data[li].uv = uv
        me.materials.append(self.mat)
        for p in me.polygons:
            p.use_smooth = self.mat is STONE
        me.update()
        ob = bpy.data.objects.new(self.name, me); ASSET.objects.link(ob); ob.parent = root; ob['tmuc_role'] = role
        return ob


moss = MB('ST_Moss', STONE)
cards = MB('ST_GrowthCards', GROWTH)


def mound(c, r, h, up=(0, 0, 1), fringe=3, colours=MOSS):
    c = Vector(c); up = Vector(up).normalized(); m = up.to_track_quat('Z', 'Y').to_matrix()
    seg, rings = 9, 6; v = []
    for j in range(rings // 2 + 1):
        t = pi * j / rings
        for i in range(seg):
            a = 2 * pi * i / seg; n = 1 + rnd.uniform(-.22, .22) * (j > 0)
            v.append(c + m @ Vector((r * n * sin(t) * cos(a), r * n * .85 * sin(t) * sin(a), h * cos(t) * n)))
    f = [tuple(reversed((j * seg + i, j * seg + (i + 1) % seg, (j + 1) * seg + (i + 1) % seg, (j + 1) * seg + i)))
         for j in range(rings // 2) for i in range(seg)]
    moss.faces(v, f, colours)
    for k in range(fringe):
        a = rnd.uniform(0, 2 * pi)
        edge = c + m @ Vector((r * .85 * cos(a), r * .7 * sin(a), 0)); out = m @ Vector((cos(a), sin(a), 0))
        cards.card(edge - up * h * .1, out.cross(up), up + out * .4, r * 1.2, h * 2.2, 3)


# Flowers bursting out of the open head; strands spilling over the broken eye and down the face.
hole = hp((-.035, .0, .045))
mound(hole, .045, .02, (HEADR @ Vector((-.4, .1, 1))).normalized(), fringe=4, colours=MOSS[:3])
for k in range(14):
    off = HEADR @ Vector((rnd.uniform(-.045, .01), rnd.uniform(-.03, .04), rnd.uniform(-.01, .03)))
    cards.tuft(hole + off, rnd.uniform(.12, .24), (0, 2, 1, 2, 0)[k % 5], up=Vector((rnd.uniform(-.4, .1), rnd.uniform(-.2, .3), 1)))
for k in range(4):
    p = hp((rnd.uniform(-.07, -.03), rnd.uniform(-.09, -.05), rnd.uniform(-.02, .03)))
    cards.hang(p, rnd.uniform(.1, .26), 4 + k % 2, w=rnd.uniform(.025, .045))
# The arm stump flowers; moss and goggles in the lap; a few tufts on the shoulders and knees.
st = stump + Vector((.01, -.02, -.03))
mound(st, .03, .015, (.4, -.2, -.6), fringe=2, colours=MOSS[:3])
for k in range(5):
    cards.tuft(st + Vector((rnd.uniform(-.02, .02), rnd.uniform(-.02, .02), -.01)), rnd.uniform(.07, .13), (2, 0, 1)[k % 3], up=(.5, -.2, -.3 + k * .25))
for k in range(2):
    cards.hang(st, rnd.uniform(.12, .22), 4, w=.035)
mound((.02, -.13, .575), .07, .025, fringe=4, colours=MOSS[:3])
for k in range(6):
    cards.tuft(Vector((rnd.uniform(-.06, .08), rnd.uniform(-.2, -.06), .585)), rnd.uniform(.07, .13), (1, 0, 2)[k % 3])
for s in (-1, 1):
    mound(tor((s * .12, .03, .83)), .035, .015, (s * .3, .1, 1), fringe=2, colours=MOSS[:3])
    mound(KNEE[s] + Vector((0, -.01, .045)), .03, .012, fringe=1)
    cards.hang(KNEE[s] + Vector((0, -.04, 0)), rnd.uniform(.12, .2), 5, w=.06)

# Stone goggles in the right hand: two lenses and a strap hanging between the fingers.
for s in (-1, 1):
    c = HAND_R + Vector((.035 + s * .028, -.035, .02))
    moss.tube([c + Vector((.018 * cos(a), .012 * sin(a) * .4, .012 * sin(a))) for a in [k * pi / 4 for k in range(9)]], .0045, 13, 4)
moss.tube([HAND_R + Vector((.0, -.035, .02)), HAND_R + Vector((-.02, -.05, -.03)), HAND_R + Vector((.02, -.06, -.07)),
           HAND_R + Vector((.065, -.04, -.03)), HAND_R + Vector((.065, -.035, .02))], .004, 11, 4)

# Floor: moss round the chair legs and over the fallen forearm, flowers, the glowing sprout.
for c, r in (((-.32, -.22, 0), .15), ((.36, -.08, 0), .12), ((.42, -.45, 0), .14), ((-.1, -.6, 0), .08), ((.62, -.62, 0), .17)):
    mound(c, r, r * .35, fringe=5, colours=MOSS[:3])
    for k in range(5):
        cards.tuft(Vector(c) + Vector((rnd.uniform(-r, r) * .6, rnd.uniform(-r, r) * .6, r * .15)), rnd.uniform(.07, .16), rnd.choice((0, 1, 2, 1)))
sprout = Vector((.62, -.62, .05))
for k in range(5):
    a = k / 5 * 2 * pi + .3
    tip = sprout + Vector((cos(a) * .12, sin(a) * .08, .22 + .08 * (k % 2)))
    mid = sprout.lerp(tip, .5) + Vector((cos(a) * .03, sin(a) * .03, 0))
    moss.tube([sprout, mid, tip], [.012, .008, .005], SPROUT, 5)
    for j in range(3):
        moss.sphere(tip + Vector((rnd.uniform(-.02, .02), rnd.uniform(-.02, .02), .01 + j * .006)), (.012, .012, .006), GLOW, 6, 3)
# Bird C's broken neck sprouts a tuft (in bird-local coordinates, parented below).
neck = MB('ST_Bird_C_Growth', GROWTH)
for k in range(3):
    neck.tuft((rnd.uniform(-.01, .01), -.06, .14), rnd.uniform(.07, .11), (0, 2, 1)[k], up=(0, -.3, 1))

objs = [body, frag] + birds + [moss.build(), cards.build('growth_cards')]
ng = neck.build('growth_cards'); ng.parent = birds[2]; objs.append(ng)

# ---------------------------------------------------------------- preview stage
bpy.data.collections.remove(WORK)
TILEW = bpy.data.materials.new('PREVIEW_TileWhite'); TILEB = bpy.data.materials.new('PREVIEW_TileBlue')
FLOOR = bpy.data.materials.new('PREVIEW_Floor'); CHAIRM = bpy.data.materials.new('PREVIEW_Chair')
for m, c, r in ((TILEW, (.72, .78, .80), .25), (TILEB, (.38, .55, .64), .25), (FLOOR, (.55, .60, .62), .12), (CHAIRM, (.55, .6, .62), .4)):
    m.use_nodes = True; p = m.node_tree.nodes['Principled BSDF']
    p.inputs['Base Color'].default_value = (*c, 1); p.inputs['Roughness'].default_value = r


def tiles(name, origin, du, dv, nu, nv, size, mat_fn):
    v = []; f = []; mats = []
    for i in range(nu):
        for j in range(nv):
            p = Vector(origin) + Vector(du) * i * size + Vector(dv) * j * size; a = len(v); g = size * .04
            v += [p + Vector(du) * g + Vector(dv) * g, p + Vector(du) * (size - g) + Vector(dv) * g,
                  p + Vector(du) * (size - g) + Vector(dv) * (size - g), p + Vector(du) * g + Vector(dv) * (size - g)]
            f.append((a, a + 1, a + 2, a + 3)); mats.append(mat_fn(i, j))
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f)
    for m in (TILEW, TILEB, FLOOR):
        me.materials.append(m)
    for p, mi in zip(me.polygons, mats):
        p.material_index = mi
    STAGE.objects.link(bpy.data.objects.new(name, me))


tiles('Preview_Wall', (-2.5, .44, 0), (1, 0, 0), (0, 0, 1), 34, 18, .15, lambda i, j: 1 if j < 5 else 0)
tiles('Preview_Floor', (-2.5, -3, 0), (1, 0, 0), (0, 1, 0), 17, 23, .30, lambda i, j: 2)
grout = bpy.data.materials.new('PREVIEW_Grout'); grout.use_nodes = True
grout.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.25, .28, .29, 1)
for nm, loc, sc in (('Preview_GroutWall', (0, .455, 1.35), (5.2, .01, 2.7)), ('Preview_GroutFloor', (0, -1.5, -.006), (5.2, 7, .01))):
    me = bpy.data.meshes.new(nm); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(nm, me); o.location = loc; o.scale = sc; me.materials.append(grout); STAGE.objects.link(o)
# Chair 2's shell (same profile as build_pool_hall.chair) so the pose can be judged.
prof = [(-.30, .45), (-.20, .42), (0, .41), (.15, .44), (.24, .54), (.28, .72), (.29, .88), (.27, .98)]
bm = bmesh.new(); rows = []
for j, (y, z) in enumerate(prof):
    width = .25 * (1 - .12 * j / (len(prof) - 1))
    rows.append([bm.verts.new((u * width, y, z + .05 * u * u)) for u in [i / 5 - 1 for i in range(11)]])
fs = [bm.faces.new((rows[j][i], rows[j + 1][i], rows[j + 1][i + 1], rows[j][i + 1])) for j in range(len(prof) - 1) for i in range(10)]
bmesh.ops.solidify(bm, geom=fs, thickness=.035)
for x in (-.22, .22):
    for y in (-.22, .19):
        r = bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=.022, radius2=.022, depth=.44)
        bmesh.ops.translate(bm, verts=r['verts'], vec=(x, y, .22))
me = bpy.data.meshes.new('Preview_Chair'); bm.to_mesh(me); bm.free(); me.materials.append(CHAIRM)
STAGE.objects.link(bpy.data.objects.new('Preview_Chair', me))
for x in (-.06, .06):                                                     # stand-ins for the level's slippers
    me = bpy.data.meshes.new('Preview_Slipper'); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new('Preview_Slipper', me); o.location = (x, -.52, .009); o.scale = (.07, .18, .018)
    sm = bpy.data.materials.new('PREVIEW_Slipper'); sm.use_nodes = True
    sm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.85, .3, .35, 1)
    me.materials.append(sm); STAGE.objects.link(o)

world = bpy.data.worlds.new('PreviewWorld'); world.use_nodes = True
world.node_tree.nodes['Background'].inputs[0].default_value = (.55, .68, .75, 1)
world.node_tree.nodes['Background'].inputs[1].default_value = .35
scene.world = world
sun = bpy.data.lights.new('Sun', 'SUN'); sun.energy = 3.2; sun.angle = radians(2); sun.color = (1, .96, .9)
so = bpy.data.objects.new('Sun', sun); STAGE.objects.link(so); so.rotation_euler = (radians(52), 0, radians(-140))
gobo = bpy.data.lights.new('CausticSpot', 'SPOT'); gobo.energy = 900; gobo.spot_size = radians(70); gobo.color = (.85, .95, 1)
gobo.use_nodes = True
gn = gobo.node_tree; em = gn.nodes['Emission']
vor = gn.nodes.new('ShaderNodeTexVoronoi'); vor.feature = 'DISTANCE_TO_EDGE'; vor.inputs['Scale'].default_value = 9
ramp = gn.nodes.new('ShaderNodeValToRGB'); ramp.color_ramp.elements[0].color = (1, 1, 1, 1)
ramp.color_ramp.elements[1].position = .06; ramp.color_ramp.elements[1].color = (.25, .25, .25, 1)
gn.links.new(vor.outputs['Distance'], ramp.inputs['Fac']); gn.links.new(ramp.outputs['Color'], em.inputs['Strength'])
go = bpy.data.objects.new('CausticSpot', gobo); STAGE.objects.link(go); go.location = (1.6, -2.2, 3.2)
go.rotation_euler = (Vector((0, -.2, .6)) - go.location).to_track_quat('-Z', 'Y').to_euler()


def camera(name, loc, target, lens):
    d = bpy.data.cameras.new(name); d.lens = lens
    o = bpy.data.objects.new(name, d); STAGE.objects.link(o); o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); return o


SHOTS = [(camera('Camera_Hero', (1.25, -2.2, 1.35), (.0, -.25, .55), 35), 'preview_hero.png', (1600, 950)),
         (camera('Camera_Head', (-.45, -.85, 1.25), (-.02, -.1, .82), 45), 'preview_head.png', (1200, 1000)),
         (camera('Camera_Front', (0, -1.6, .75), (0, -.2, .6), 40), 'preview_front.png', (1200, 1000)),
         (camera('Camera_Birds', (-.3, -2.4, .55), (-.4, -.9, .12), 40), 'preview_birds.png', (1400, 900))]
scene.render.engine = 'CYCLES'; scene.cycles.samples = 64; scene.cycles.use_denoising = True
scene.cycles.transparent_max_bounces = 64
try:
    pref = bpy.context.preferences.addons['cycles'].preferences; pref.compute_device_type = 'OPTIX'; pref.get_devices()
    for d in pref.devices:
        d.use = d.type == 'OPTIX'
    scene.cycles.device = 'GPU'
except Exception as e:
    print('GPU fallback:', e)
scene.view_settings.view_transform = 'AgX'

# ---------------------------------------------------------------- export (same FBX settings as the level script)
os.makedirs(OUT, exist_ok=True)
bpy.ops.object.select_all(action='DESELECT')
for o in ASSET.objects:
    o.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Statue_Bloom_v1.fbx'), use_selection=True,
                         object_types={'EMPTY', 'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE',
                         add_leaf_bones=False, use_custom_props=True, path_mode='COPY', embed_textures=True)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, 'Statue_Bloom_v1.glb'), export_format='GLB', use_selection=True,
                          export_apply=True, export_animations=False, export_cameras=False, export_lights=False)
stats = {}
for o in objs:
    o.data.calc_loop_triangles(); stats[o.name] = len(o.data.loop_triangles)
stats['TOTAL'] = sum(stats.values())
json.dump({'units': 'metres', 'blender_forward': '-Y', 'materials': ['MAT_ST_StoneBaked', 'MAT_ST_Swatch', 'MAT_ST_Growth'], 'triangles': stats},
          open(os.path.join(OUT, 'model_stats.json'), 'w'), indent=2)
print('ST_STATS', json.dumps(stats), flush=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Statue_Bloom_v1.blend'))
only = [a for a in os.environ.get('ST_SHOTS', '').split(',') if a]
for cam, name, res in SHOTS:
    if only and name not in only:
        continue
    scene.camera = cam; scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)
    print('ST_RENDER', name, flush=True)
print('ST_DONE', flush=True)
