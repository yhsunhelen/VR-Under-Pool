"""Skeleton Bloom v2: Quest 2 version of the seated, overgrown skeleton (level 3, chair 2).

Follows the reference stills: slumped forward, head bowed, hands resting on the knees, feet flat;
a flower crown on the skull, moss in the lap and on the shoulders, strands hanging from the rib cage,
moss and flowers on the floor, a dark branch fan on the wall behind, a small glowing sprout.

Budget: ~11k triangles, 2 materials (one opaque palette texture, one alpha-clipped plant atlas).
Flowers, strands and the wall fan are alpha cards; v1 (output/Skeleton_Bloom_v1) used real geometry
(~70k triangles in its game version). Blender Z up, metres, figure faces -Y, chair back towards +Y.
Run:  python tools/make_skeleton_bloom_textures.py
      blender -b --factory-startup --disable-autoexec --python tools/build_skeleton_bloom_v2.py
"""
import bpy, bmesh, math, random, os, json
from math import sin, cos, pi, radians
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'output', 'Skeleton_Bloom_v2')
TEX = os.path.join(OUT, 'textures')
rnd = random.Random(23)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
ASSET = bpy.data.collections.new('01_ASSET_Export'); scene.collection.children.link(ASSET)
STAGE = bpy.data.collections.new('90_PREVIEW_DoNotExport'); scene.collection.children.link(STAGE)
root = bpy.data.objects.new('SkeletonBloom_v2', None); ASSET.objects.link(root)
root['tmuc_role'] = 'decor'


# ---------------------------------------------------------------- materials
def img(name, closest=False):
    i = bpy.data.images.load(os.path.join(TEX, name), check_existing=True)
    return i


def solid_material():
    m = bpy.data.materials.new('MAT_SB_Solid'); m.use_nodes = True
    nt = m.node_tree; p = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img('T_SB_Palette.png'); t.interpolation = 'Closest'
    e = nt.nodes.new('ShaderNodeTexImage'); e.image = img('T_SB_PaletteEmit.png'); e.interpolation = 'Closest'
    nt.links.new(t.outputs['Color'], p.inputs['Base Color'])
    nt.links.new(e.outputs['Color'], p.inputs['Emission Color'])
    p.inputs['Emission Strength'].default_value = 4.0
    p.inputs['Roughness'].default_value = .62
    return m


def growth_material():
    m = bpy.data.materials.new('MAT_SB_Growth'); m.use_nodes = True
    nt = m.node_tree; p = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img('T_SB_Growth.png')
    nt.links.new(t.outputs['Color'], p.inputs['Base Color'])
    nt.links.new(t.outputs['Alpha'], p.inputs['Alpha'])
    p.inputs['Roughness'].default_value = .8
    m.use_backface_culling = False
    return m


SOLID, GROWTH = solid_material(), growth_material()

# Palette swatch indices (same as make_skeleton_bloom_textures.py).
BONE = (0, 1, 2); CREVICE, CAVITY, TEETH = 3, 4, 5
CHAIR, CHAIR_DARK, LEGS, SLIPPER = 8, 9, 10, 11
MOSS = (16, 17, 18, 19, 20); LICHEN = (21, 22); SPROUT, GLOW = 24, 25


def sw_uv(i):
    return (((i % 8) * 16 + 8) / 128, 1 - ((i // 8) * 16 + 8) / 128)


def cell_uv(i):
    """(u0, v0, u1, v1) of growth-atlas cell i (4 x 2 cells; 6 = the 512 px wall fan)."""
    if i == 6:
        return .5, 0., 1., .5
    u0 = (i % 4) * .25
    v1 = 1. if i < 4 else .5
    return u0 + .004, v1 - .5 + .004, u0 + .25 - .004, v1 - .004


class MB:
    """Mesh builder: per-face UVs, either a palette swatch (solid) or an atlas rectangle (cards)."""

    def __init__(self, name, material):
        self.name, self.mat = name, material
        self.v, self.f, self.uv = [], [], []

    def faces(self, verts, faces, swatch=None, uvs=None):
        n = len(self.v)
        self.v += [Vector(p) for p in verts]
        for k, f in enumerate(faces):
            self.f.append(tuple(n + i for i in f))
            if uvs is not None:
                self.uv.append(uvs[k])
            else:
                s = swatch[k % len(swatch)] if isinstance(swatch, (list, tuple)) else swatch
                if isinstance(swatch, tuple):                      # tuple = choose at random per face
                    s = rnd.choice(swatch)
                self.uv.append([sw_uv(s)] * len(f))

    def sphere(self, c, r, swatch, seg=10, rings=6, m=None, top_only=False):
        c = Vector(c); v = []
        rr = rings // 2 if top_only else rings
        for j in range(rr + 1):
            t = pi * j / rings
            for i in range(seg):
                a = 2 * pi * i / seg
                p = Vector((r[0] * sin(t) * cos(a), r[1] * sin(t) * sin(a), r[2] * cos(t)))
                v.append(c + (m @ p if m is not None else p))
        f = [(j * seg + i, j * seg + (i + 1) % seg, (j + 1) * seg + (i + 1) % seg, (j + 1) * seg + i)
             for j in range(rr) for i in range(seg)]
        f = [tuple(reversed(q)) for q in f]
        self.faces(v, f, swatch)
        return v

    def tube(self, pts, r, swatch, sides=6, caps=True):
        pts = [Vector(p) for p in pts]; v = []
        for j, p in enumerate(pts):
            d = (pts[min(j + 1, len(pts) - 1)] - pts[max(0, j - 1)]).normalized()
            ref = Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))
            u = d.cross(ref).normalized(); w = d.cross(u).normalized()
            rad = r[j] if isinstance(r, (list, tuple)) else r
            v += [p + rad * (u * cos(2 * pi * i / sides) + w * sin(2 * pi * i / sides)) for i in range(sides)]
        f = [(j * sides + i, j * sides + (i + 1) % sides, (j + 1) * sides + (i + 1) % sides, (j + 1) * sides + i)
             for j in range(len(pts) - 1) for i in range(sides)]
        if caps:
            f += [tuple(range(sides - 1, -1, -1)), tuple((len(pts) - 1) * sides + i for i in range(sides))]
        self.faces(v, f, swatch)

    def card(self, base, right, up, w, h, cell, sway=0.):
        """Quad standing on `base` (bottom centre), `h` along `up`; optional sideways bend for strands."""
        base, right, up = Vector(base), Vector(right).normalized(), Vector(up).normalized()
        u0, v0, u1, v1 = cell_uv(cell)
        if not sway:
            q = [base - right * w / 2, base + right * w / 2, base + right * w / 2 + up * h, base - right * w / 2 + up * h]
            self.faces(q, [(0, 1, 2, 3)], uvs=[[(u0, v0), (u1, v0), (u1, v1), (u0, v1)]])
            return
        rows = 3; v = []; uvs = []
        for j in range(rows + 1):
            t = j / rows
            off = right * sway * t * t
            c = base + up * h * t + off
            v += [c - right * w / 2, c + right * w / 2]
        f = [(2 * j, 2 * j + 1, 2 * j + 3, 2 * j + 2) for j in range(rows)]
        uvs = [[(u0, v0 + (v1 - v0) * j / rows), (u1, v0 + (v1 - v0) * j / rows),
                (u1, v0 + (v1 - v0) * (j + 1) / rows), (u0, v0 + (v1 - v0) * (j + 1) / rows)] for j in range(rows)]
        self.faces(v, f, uvs=uvs)

    def tuft(self, base, h, cell, up=(0, 0, 1), w=None):
        """Two crossed cards: a plant bunch that reads from every side."""
        up = Vector(up).normalized()
        a = rnd.uniform(0, pi)
        for k in (0, 1):
            ang = a + k * pi / 2
            right = Vector((cos(ang), sin(ang), 0))
            right = (right - up * right.dot(up)).normalized()
            self.card(base, right, up, w or h * .5, h, cell)

    def hang(self, top, length, cell, w=None, face=Vector((0, -1, 0))):
        """Hanging strand card: top edge at `top`, hangs straight down, faces the viewer side."""
        right = face.cross(Vector((0, 0, 1))).normalized()
        right = Matrix.Rotation(rnd.uniform(-.5, .5), 3, 'Z') @ right
        top = Vector(top)
        # The atlas strand cells hang from the TOP of the cell, so the card is built upwards from its bottom.
        self.card(top - Vector((0, 0, length)), right, (0, 0, 1), w or length * .5, length, cell,
                  sway=0)

    def build(self, parent=root, role='decor'):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        uvl = me.uv_layers.new(name='UVMap')
        k = 0
        for poly, fuv in zip(me.polygons, self.uv):
            for li, uv in zip(poly.loop_indices, fuv):
                uvl.data[li].uv = uv
        me.materials.append(self.mat)
        for p in me.polygons:
            p.use_smooth = self.mat is SOLID
        me.update()
        ob = bpy.data.objects.new(self.name, me); ASSET.objects.link(ob); ob.parent = parent
        ob['tmuc_role'] = role
        return ob


def lerp(a, b, t):
    return Vector(a) + (Vector(b) - Vector(a)) * t


def long_bone(mb, a, b, r, sides=7, knob=1.25):
    a, b = Vector(a), Vector(b); d = b - a
    pts = [a + d * t for t in (0, .12, .35, .65, .88, 1)]
    mb.tube(pts, [r * x for x in (.9, 1.1, .7, .7, 1.1, .9)], BONE[rnd.randrange(3)], sides, caps=False)
    m = d.normalized().to_track_quat('Z', 'Y').to_matrix()
    for c in (a, b):
        mb.sphere(c, (r * knob, r * knob * .85, r * knob * .8), BONE[0], 8, 4, m)


def catmull(pts, steps=3):
    p = [Vector(q) for q in pts]; out = []
    for i in range(len(p) - 1):
        a, b, c, d = p[max(i - 1, 0)], p[i], p[i + 1], p[min(i + 2, len(p) - 1)]
        for j in range(steps):
            t = j / steps
            out.append(.5 * ((2 * b) + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3))
    out.append(p[-1]); return out


# ---------------------------------------------------------------- pose
# Torso pivots forward about the lower back; the head bows further from the top of the neck.
PIVOT = Vector((0, .05, .58))
TILT = Matrix.Rotation(radians(22), 3, 'X')          # +X rotation moves the top towards -Y (forwards)


def tor(p):
    return PIVOT + TILT @ (Vector(p) - PIVOT)


bones = MB('SB_Skeleton', SOLID)
ribpaths = []
for i in range(17):                                   # lumbar + thoracic vertebrae, upright frame
    z = .58 + i * .027; y = .064 + .02 * sin(i / 17 * pi)
    bones.sphere(tor((0, y, z)), (.024, .022, .012), BONE, 6, 4, TILT)
    bones.tube([tor((0, y + .012, z)), tor((0, y + .042, z - .012))], .0045, BONE[1], 4, caps=False)   # spinous process
for side in (-1, 1):
    for i in range(10):
        z = 1.02 - i * .026; w = (.12, .145, .165, .178, .182, .178, .168, .154, .136, .116)[i]
        pts = catmull([(side * .018, .072, z), (side * w * .66, .086, z + .008), (side * w, .004, z - .01),
                       (side * w * .76, -.102, z - .038), (side * .026, -.13, z - .05)], 3)
        if i > 7:
            pts = pts[:int(len(pts) * .8)]                                     # floating ribs
        pts = [tor(p) for p in pts]
        bones.tube(pts, .0062 if i < 7 else .0052, BONE[i % 3], 5, caps=False)
        ribpaths.append(pts)
    long_bone(bones, tor((side * .026, -.08, 1.045)), tor((side * .19, -.004, 1.035)), .010, 6)    # clavicle
    sc = [tor(p) for p in ((side * .05, .105, 1.015), (side * .165, .095, 1.005), (side * .11, .12, .885), (side * .10, .125, .975))]
    bones.faces(sc, [(0, 1, 3), (1, 2, 3), (2, 0, 3), (0, 2, 1)], BONE[1])                            # scapula
bones.tube([tor(p) for p in ((0, -.118, 1.03), (0, -.14, .98), (0, -.14, .91), (0, -.128, .845))], [.011, .009, .007, .005], BONE[0], 6)  # sternum

# Neck: four cervical vertebrae from the top of the spine forward to the skull base.
neck0 = tor((0, .07, 1.06)); neck1 = neck0 + Vector((0, -.06, .07))
for k in range(4):
    bones.sphere(lerp(neck0, neck1, (k + .5) / 4), (.016, .015, .010), BONE, 6, 4)

# Pelvis: two ilium shells and pubic/ischial rings, left open in the middle.
for side in (-1, 1):
    v = []; rows, cols = 5, 8
    for j in range(rows):
        t = j / (rows - 1)
        for k in range(cols):
            a = -1.25 + 2.5 * k / (cols - 1)
            v.append((side * (.038 + .09 * sin(t * pi * .65) + .017 * cos(a)), .028 + .065 * sin(a) * (1 - .22 * t), .515 + .13 * t + .012 * cos(a)))
    f = [(j * cols + k, j * cols + k + 1, (j + 1) * cols + k + 1, (j + 1) * cols + k) for j in range(rows - 1) for k in range(cols - 1)]
    bones.faces(v, f + [tuple(reversed(q)) for q in f], BONE[1])           # double-sided thin shell
    ring = catmull([(side * .09, .012, .555), (side * .112, -.045, .52), (side * .072, -.075, .487),
                    (side * .026, -.068, .501), (side * .025, -.053, .548), (side * .09, .012, .555)], 2)
    bones.tube(ring, .009, BONE[0], 5, caps=False)

    # Legs: thighs nearly level on the seat, shins vertical, feet flat and turned slightly out.
    hip, knee, ankle = Vector((side * .105, 0, .54)), Vector((side * .15, -.425, .485)), Vector((side * .162, -.468, .088))
    long_bone(bones, hip, knee, .022, 8)
    bones.sphere(knee + Vector((0, -.035, .01)), (.022, .012, .024), BONE[0], 8, 4)                  # kneecap
    long_bone(bones, knee + Vector((0, -.008, -.02)), ankle, .016, 7)                                   # tibia
    long_bone(bones, knee + Vector((side * .024, .01, -.03)), ankle + Vector((side * .022, .01, .01)), .007, 5)  # fibula
    heel = Vector((side * .16, -.44, .035))
    bones.sphere(heel, (.022, .036, .024), BONE[1], 8, 4)
    for j in range(5):
        x = side * (.128 + j * .014)
        splay = side * j * .006
        mt0 = Vector((x, -.475, .062)); mt1 = Vector((x + splay + side * .012, -.585 + .01 * j, .024))
        long_bone(bones, mt0, mt1, .0062, 5, 1.1)
        toe = mt1 + Vector((side * .006, -.042 + .004 * j, -.008))
        bones.tube([mt1, toe], [.0048, .0034], BONE[0], 4)

    # Arms hang from the slumped shoulders; forearms reach forward so the hands rest on the knees.
    shoulder = tor((side * .195, -.004, 1.03))
    elbow = Vector((side * .245, -.235, .715))
    wrist = Vector((side * .185, -.425, .582))
    bones.sphere(shoulder, (.026, .024, .024), BONE[0], 8, 4)
    long_bone(bones, shoulder, elbow, .016, 7)
    long_bone(bones, elbow + Vector((side * .008, 0, 0)), wrist + Vector((side * .01, 0, 0)), .0085, 6)   # radius
    long_bone(bones, elbow - Vector((side * .01, -.01, 0)), wrist - Vector((side * .01, 0, 0)), .0085, 6)  # ulna
    for j in range(4):                      # fingers drape over the front of the knee
        x = side * (.15 + j * .013)
        k0 = Vector((x, -.475, .56)); k1 = Vector((x, -.505, .53)); k2 = Vector((x, -.512, .49)); k3 = Vector((x, -.505, .462))
        bones.tube([wrist, k0], [.0058, .005], BONE[1], 5)
        bones.tube([k0, k1, k2, k3], [.0052, .0046, .004, .0032], BONE[0], 4)
    th0 = wrist + Vector((-side * .03, -.03, -.015))
    bones.tube([wrist, th0, th0 + Vector((-side * .015, -.03, -.03))], [.0058, .005, .0036], BONE[0], 4)        # thumb


# ---------------------------------------------------------------- skull (low poly, cavities as dark recesses)
HEAD = Matrix.Translation(neck1) @ Matrix.Rotation(radians(6), 4, 'Y') @ Matrix.Rotation(radians(40), 4, 'X')
HR = HEAD.to_3x3()


def hp(p):
    return HEAD @ Vector(p)


skull = MB('SB_Skull', SOLID)


def smooth(a, b, x):
    t = max(0., min(1., (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def skull_mesh(seg=36, rings=22):
    """One deformed ellipsoid: narrowed lower face, forward upper jaw, recessed eye sockets and nasal
    aperture, raised cheekbones. Recess faces take the dark cavity swatch, so it reads at Quest distance."""
    C = Vector((0, .012, .095)); v = []; tags = []
    for j in range(rings + 1):
        t = pi * j / rings
        for i in range(seg):
            a = 2 * pi * i / seg
            p = Vector((.070 * sin(t) * cos(a), .090 * sin(t) * sin(a), .084 * cos(t)))
            low = smooth(-.015, -.07, p.z)
            p.x *= 1 - .24 * low                                          # narrower face and jaw line
            if p.y < 0:
                p.y -= .022 * low * max(0., 1 - abs(p.x) / .05)           # upper jaw juts forward
            if p.y > 0 and p.z < -.03:
                p.z = -.03 + (p.z + .03) * .55                            # flatter skull base
            tag = BONE[0] if p.z > .02 else BONE[1]
            if p.y < -.03:
                eye = ((abs(p.x) - .034) / .019) ** 2 + ((p.z + .012) / .018) ** 2
                nose = (p.x / .010) ** 2 + ((p.z + .043) / .016) ** 2
                cheek = ((abs(p.x) - .052) / .02) ** 2 + ((p.z + .036) / .016) ** 2
                if eye < 1:
                    p.y += .024 * (1 - eye); tag = CAVITY if eye < .6 else CREVICE
                elif nose < 1:
                    p.y += .016 * (1 - nose); tag = CAVITY if nose < .7 else CREVICE
                if cheek < 1:
                    p.x += math.copysign(.007 * (1 - cheek), p.x); p.y -= .004 * (1 - cheek)
                brow = ((abs(p.x) - .03) / .03) ** 2 + ((p.z - .012) / .01) ** 2
                if brow < 1:
                    p.y -= .005 * (1 - brow)                              # brow ridge overhang
            v.append(hp(C + p)); tags.append(tag)
    f = []; sw = []
    for j in range(rings):
        for i in range(seg):
            q = (j * seg + i, j * seg + (i + 1) % seg, (j + 1) * seg + (i + 1) % seg, (j + 1) * seg + i)
            f.append(tuple(reversed(q)))
            ts = [tags[k] for k in q]
            sw.append(CAVITY if ts.count(CAVITY) >= 2 else CREVICE if CREVICE in ts or CAVITY in ts else ts[0])
    skull.faces(v, f, sw)


skull_mesh()
for k in range(2):                                                       # top of the neck, into the skull base
    skull.sphere(lerp(neck1, hp((0, .03, .03)), (k + 1) / 3), (.015, .014, .010), BONE, 6, 4, HR)
for j in range(8):                                                       # upper teeth under the jutting jaw
    a = -.95 + j * 1.9 / 7
    skull.sphere(hp((.03 * sin(a), -.046 - .02 * cos(a), .026)), (.0046, .004, .0062), TEETH, 5, 3, HR)
jaw = catmull([(-.05, .0, .045), (-.046, -.02, .008), (-.03, -.052, .0), (0, -.066, -.004),
               (.03, -.052, .0), (.046, -.02, .008), (.05, .0, .045)], 2)
skull.tube([hp(p) for p in jaw], [.009] * len(jaw), BONE[1], 6)
for j in range(8):                                                       # lower teeth, mouth just closed
    a = -.9 + j * 1.8 / 7
    skull.sphere(hp((.028 * sin(a), -.044 - .018 * cos(a), .015)), (.0042, .0038, .0056), TEETH, 5, 3, HR)

# ---------------------------------------------------------------- chair and slippers (from v1 layout, lighter)
chair = MB('SB_Chair', SOLID)
prof = catmull([(-.30, .455), (-.18, .427), (0, .43), (.15, .48), (.23, .64), (.26, .83), (.245, 1.035)], 3)
nx = 8; v = []
for j, p in enumerate(prof):
    width = .25 * (1 - .09 * j / (len(prof) - 1))
    for i in range(nx + 1):
        u = 2 * i / nx - 1
        v.append((u * width, p.x, p.y + .025 * u * u))
top = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i)
       for j in range(len(prof) - 1) for i in range(nx)]
off = len(v); v += [(x, y + .012, z - .012) for x, y, z in v]                                    # underside
chair.faces(v, top + [tuple(off + i for i in reversed(q)) for q in top], CHAIR)
chair.faces(v, [], CHAIR)
legs = MB('SB_ChairLegs', SOLID)
for x in (-.195, .195):
    for y in (-.18, .15):
        chair.tube([(x * 1.17, y * 1.35, .015), (x, y, .43)], [.010, .016], LEGS, 6)

slip = MB('SB_Slippers', SOLID)
for x, yaw in ((-.10, 8), (.13, -14)):
    R = Matrix.Rotation(radians(yaw), 3, 'Z')
    c = Vector((x, -.80, .012))
    slip.sphere(c, (.045, .10, .012), SLIPPER, 12, 4, R)
    v = []
    for j in range(4):
        y = -.04 + j * .018
        for i in range(9):
            t = pi * i / 8
            v.append(c + R @ Vector((.046 * cos(t), y, .010 + .034 * sin(t))))
    f = [(j * 9 + i, j * 9 + i + 1, (j + 1) * 9 + i + 1, (j + 1) * 9 + i) for j in range(3) for i in range(8)]
    slip.faces(v, f + [tuple(reversed(q)) for q in f], SLIPPER)

# ---------------------------------------------------------------- moss mounds (solid, low poly) and plant cards
moss = MB('SB_Moss', SOLID)
cards = MB('SB_GrowthCards', GROWTH)


def mound(c, r, h, up=(0, 0, 1), fringe=3, colours=MOSS):
    """Lumpy moss cushion: top half of a noisy ellipsoid, plus moss-fringe cards round its edge."""
    c = Vector(c); up = Vector(up).normalized()
    m = up.to_track_quat('Z', 'Y').to_matrix()
    seg, rings = 9, 6; v = []
    for j in range(rings // 2 + 1):
        t = pi * j / rings
        for i in range(seg):
            a = 2 * pi * i / seg
            n = 1 + rnd.uniform(-.22, .22) * (j > 0)
            v.append(c + m @ Vector((r * n * sin(t) * cos(a), r * n * .85 * sin(t) * sin(a), h * cos(t) * n)))
    f = [tuple(reversed((j * seg + i, j * seg + (i + 1) % seg, (j + 1) * seg + (i + 1) % seg, (j + 1) * seg + i)))
         for j in range(rings // 2) for i in range(seg)]
    moss.faces(v, f, colours)
    for k in range(fringe):
        a = rnd.uniform(0, 2 * pi)
        edge = c + m @ Vector((r * .85 * cos(a), r * .7 * sin(a), 0))
        out = m @ Vector((cos(a), sin(a), 0))
        cards.card(edge - up * h * .1, out.cross(up), up + out * .4, r * 1.2, h * 2.2, 3)


# Flower crown on the skull: a moss cap with a bunch of daisies and small flowers.
crown = hp((0, .0, .175)); crown_up = (HR @ Vector((0, .25, 1))).normalized()
mound(crown, .05, .018, crown_up, fringe=3)
for k in range(11):
    off = HR @ Vector((rnd.uniform(-.04, .04), rnd.uniform(-.035, .045), 0))
    cards.tuft(crown + off, rnd.uniform(.11, .2), (0, 2, 0, 1, 2)[k % 5], up=crown_up + Vector((0, 0, .6)))

# Shoulders, lap, rib cage and knees.
for side in (-1, 1):
    sh = tor((side * .17, -.03, 1.04))
    mound(sh, .045, .022, (side * .3, -.2, 1), fringe=3, colours=MOSS[:3])
    for k in range(3):
        cards.tuft(sh + Vector((rnd.uniform(-.02, .02), rnd.uniform(-.02, .02), .01)), rnd.uniform(.08, .13), (2, 0, 1)[k])
    cards.hang(sh + Vector((side * .03, -.01, 0)), rnd.uniform(.16, .26), 4, w=.06)
    kn = Vector((side * .15, -.44, .515))
    mound(kn + Vector((side * .02, .03, 0)), .035, .015, fringe=1)
mound((0, -.07, .56), .13, .05, fringe=8, colours=MOSS[:3])                                        # lap / pelvis cushion
for k in range(12):
    cards.tuft(Vector((rnd.uniform(-.11, .11), rnd.uniform(-.17, .02), .575)), rnd.uniform(.10, .18), (1, 0, 2)[k % 3])
for k in range(9):                                                                 # flowers growing out of the chest
    p = rnd.choice(ribpaths)[rnd.randrange(5, 10)]
    cards.tuft(p, rnd.uniform(.08, .14), (0, 2, 1)[k % 3], up=(0, -.3, 1))
    mound(p, .025, .012, fringe=0, colours=MOSS[:3])

# Hanging strands from the rib cage, the forearms, the knees and the seat edge.
for k in range(22):
    p = rnd.choice(ribpaths)[rnd.randrange(4, 12)]
    cards.hang(p, rnd.uniform(.16, .42), 4 + k % 2, w=rnd.uniform(.06, .11))
for side in (-1, 1):
    for t in (.35, .7):
        cards.hang(lerp((side * .245, -.235, .715), (side * .185, -.425, .582), t), rnd.uniform(.14, .26), 4, w=.06)
    cards.hang((side * .15, -.47, .5), rnd.uniform(.18, .3), 5, w=.07)
    cards.hang((side * .2, -.29, .45), .3, 4, w=.12)                              # moss curtain off the seat front

# Floor: moss cushions with flowers round the chair legs and feet, and the glowing sprout.
for c, r in (((-.30, -.20, 0), .16), ((.34, -.05, 0), .12), ((-.05, -.62, 0), .09), ((.55, -.55, 0), .2), ((-.55, -.70, 0), .13)):
    mound(c, r, r * .35, fringe=6, colours=MOSS * 3 + LICHEN)
    for k in range(5):
        cards.tuft(Vector(c) + Vector((rnd.uniform(-r, r) * .6, rnd.uniform(-r, r) * .6, r * .15)), rnd.uniform(.07, .16), rnd.choice((0, 1, 2, 1)))
sprout_base = Vector((.55, -.55, .05))
for k in range(5):
    a = k / 5 * 2 * pi + .3
    tip = sprout_base + Vector((cos(a) * .12, sin(a) * .08, .22 + .08 * (k % 2)))
    mid = lerp(sprout_base, tip, .5) + Vector((cos(a) * .03, sin(a) * .03, 0))
    moss.tube([sprout_base, mid, tip], [.012, .008, .005], SPROUT, 5)
    for j in range(3):
        moss.sphere(tip + Vector((rnd.uniform(-.02, .02), rnd.uniform(-.02, .02), .01 + j * .006)), (.012, .012, .006), GLOW, 6, 3)

# Wall fan: one card flat against the wall behind the chair (move it with the chair in the level).
fan = MB('SB_WallFan', GROWTH)
fan.card((-.62, .395, .5), (1, 0, 0), (0, 0, 1), 1.1, 1.1, 6)
fan.faces([], [])

objs = [b.build() for b in (bones, skull, chair, slip, moss)]
objs.append(cards.build(role='growth_cards'))
objs.append(fan.build(role='growth_cards'))
for o in objs:                                 # merge coincident verts of each solid piece only where exact
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces]) if o.data.materials[0] is SOLID else None
    bm.to_mesh(o.data); bm.free()

# ---------------------------------------------------------------- preview stage: tiled wall with blue band, sun through water
TILEW = bpy.data.materials.new('PREVIEW_TileWhite'); TILEW.use_nodes = True
TILEB = bpy.data.materials.new('PREVIEW_TileBlue'); TILEB.use_nodes = True
FLOOR = bpy.data.materials.new('PREVIEW_Floor'); FLOOR.use_nodes = True
for m, c, r in ((TILEW, (.72, .78, .80), .25), (TILEB, (.38, .55, .64), .25), (FLOOR, (.55, .60, .62), .12)):
    p = m.node_tree.nodes['Principled BSDF']; p.inputs['Base Color'].default_value = (*c, 1); p.inputs['Roughness'].default_value = r


def tiles(name, origin, du, dv, nu, nv, size, mat_fn):
    v = []; f = []; mats = []
    for i in range(nu):
        for j in range(nv):
            p = Vector(origin) + Vector(du) * i * size + Vector(dv) * j * size
            a = len(v); g = size * .04
            v += [p + Vector(du) * g + Vector(dv) * g, p + Vector(du) * (size - g) + Vector(dv) * g,
                  p + Vector(du) * (size - g) + Vector(dv) * (size - g), p + Vector(du) * g + Vector(dv) * (size - g)]
            f.append((a, a + 1, a + 2, a + 3)); mats.append(mat_fn(i, j))
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f)
    for m in (TILEW, TILEB, FLOOR):
        me.materials.append(m)
    for p, mi in zip(me.polygons, mats):
        p.material_index = mi
    o = bpy.data.objects.new(name, me); STAGE.objects.link(o)


tiles('Preview_Wall', (-2.5, .40, 0), (1, 0, 0), (0, 0, 1), 34, 18, .15, lambda i, j: 1 if j < 5 else 0)
tiles('Preview_Floor', (-2.5, -3, 0), (1, 0, 0), (0, 1, 0), 17, 23, .30, lambda i, j: 2)
grout = bpy.data.materials.new('PREVIEW_Grout'); grout.use_nodes = True
grout.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.25, .28, .29, 1)
for nm, loc, sc in (('Preview_GroutWall', (0, .405, 1.35), (5.2, .01, 2.7)), ('Preview_GroutFloor', (0, -1.5, -.006), (5.2, 7, .01))):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc); o = bpy.context.object; o.name = nm; o.scale = sc
    for c in list(o.users_collection):
        c.objects.unlink(o)
    STAGE.objects.link(o); o.data.materials.append(grout)

world = bpy.data.worlds.new('PreviewWorld'); world.use_nodes = True
world.node_tree.nodes['Background'].inputs[0].default_value = (.55, .68, .75, 1)
world.node_tree.nodes['Background'].inputs[1].default_value = .35
scene.world = world
sun = bpy.data.lights.new('Sun', 'SUN'); sun.energy = 3.2; sun.angle = radians(2); sun.color = (1, .96, .9)
so = bpy.data.objects.new('Sun', sun); STAGE.objects.link(so); so.rotation_euler = (radians(52), 0, radians(-140))
# A wavy caustic gobo over the scene, like light coming through the pool water overhead.
gobo = bpy.data.lights.new('CausticSpot', 'SPOT'); gobo.energy = 900; gobo.spot_size = radians(70); gobo.color = (.85, .95, 1)
gobo.use_nodes = True
gn = gobo.node_tree; em = gn.nodes['Emission']
vor = gn.nodes.new('ShaderNodeTexVoronoi'); vor.feature = 'DISTANCE_TO_EDGE'; vor.inputs['Scale'].default_value = 9
ramp = gn.nodes.new('ShaderNodeValToRGB'); ramp.color_ramp.elements[0].position = .0; ramp.color_ramp.elements[0].color = (1, 1, 1, 1)
ramp.color_ramp.elements[1].position = .06; ramp.color_ramp.elements[1].color = (.25, .25, .25, 1)
gn.links.new(vor.outputs['Distance'], ramp.inputs['Fac']); gn.links.new(ramp.outputs['Color'], em.inputs['Strength'])
go = bpy.data.objects.new('CausticSpot', gobo); STAGE.objects.link(go); go.location = (1.6, -2.2, 3.2)
go.rotation_euler = (Vector((0, -.2, .6)) - go.location).to_track_quat('-Z', 'Y').to_euler()


def camera(name, loc, target, lens):
    d = bpy.data.cameras.new(name); d.lens = lens
    o = bpy.data.objects.new(name, d); STAGE.objects.link(o); o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); return o


hero = camera('Camera_Hero', (1.35, -2.35, 1.3), (-.05, -.2, .62), 35)
head = camera('Camera_Head', (.5, -.95, 1.25), (0, -.2, .95), 45)
scene.render.engine = 'CYCLES'; scene.cycles.samples = 64; scene.cycles.use_denoising = True
try:
    pref = bpy.context.preferences.addons['cycles'].preferences; pref.compute_device_type = 'OPTIX'; pref.get_devices()
    for d in pref.devices:
        d.use = d.type == 'OPTIX'
    scene.cycles.device = 'GPU'
except Exception as e:
    print('GPU fallback:', e)
scene.view_settings.view_transform = 'AgX'
scene.render.image_settings.file_format = 'PNG'

# ---------------------------------------------------------------- export (same FBX settings as the level script)
os.makedirs(OUT, exist_ok=True)
bpy.ops.object.select_all(action='DESELECT')
for o in ASSET.objects:
    o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Skeleton_Bloom_v2.fbx'), use_selection=True,
                         object_types={'EMPTY', 'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE',
                         add_leaf_bones=False, use_custom_props=True, path_mode='COPY', embed_textures=True)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, 'Skeleton_Bloom_v2.glb'), export_format='GLB', use_selection=True,
                          export_apply=True, export_animations=False, export_cameras=False, export_lights=False)
stats = {}
for o in objs:
    o.data.calc_loop_triangles(); stats[o.name] = len(o.data.loop_triangles)
stats['TOTAL'] = sum(stats.values())
json.dump({'units': 'metres', 'blender_forward': '-Y', 'materials': ['MAT_SB_Solid', 'MAT_SB_Growth'], 'triangles': stats},
          open(os.path.join(OUT, 'model_stats.json'), 'w'), indent=2)
print('SB_V2_STATS', json.dumps(stats), flush=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Skeleton_Bloom_v2.blend'))
for cam, name, res in ((hero, 'preview_hero.png', (1600, 950)), (head, 'preview_head.png', (1200, 1000))):
    scene.camera = cam; scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)
print('SB_V2_DONE', flush=True)
