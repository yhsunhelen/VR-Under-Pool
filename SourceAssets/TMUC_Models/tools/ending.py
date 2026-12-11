"""05_Ending_Outside: the empty lot where the Dawn Aquatic Center stood, at dawn.

Run through build_pool_hall.py (exec'd in `ending` mode, sharing its materials and helpers):

    blender -b --disable-autoexec --python tools/build_pool_hall.py -- ending closed   -> Ending_Closed
    blender -b --disable-autoexec --python tools/build_pool_hall.py -- ending bloom    -> Ending_Bloom

Closed: the building is gone. Only the staff door you came through still stands, in a scrap of wall, with
nothing behind it; ahead is the broken pool basin with rainwater in it and the lifeguard chair beside it.
Bloom ("take it with you"): the same lot, everything overgrown with the level-3 growth under a rosy dawn;
only the item in the player's hand stays untouched (done in Unity).

Local coordinates (Z up, metres): origin = the door threshold; the player steps out facing +Y.
"""
r = random.Random(900 + (1 if BLOOM else 0))
POOL = (-3.5, 3.5, 6.0, 22.0)            # the basin: same 7 x 16 m footprint as inside
PD = 1.2                                 # remaining depth
LOT = (-20., 20., -8., 34.)              # inside the hoarding
LG2 = (5.4, 13.0)                        # lifeguard chair

M.update(
    gravel=mat('MAT_Ground_Gravel', tex='T_Ground_Gravel.png', size=2., rough=.95),
    concrete=mat('MAT_Concrete', tex='T_Concrete.png', size=2., rough=.9),
    hoarding=mat('MAT_Hoarding', tex='T_Hoarding.png', rough=.7),
    hoard_back=mat('MAT_Hoarding_Plain', (.55, .57, .56), .7),
    rebar=mat('MAT_Rebar', (.35, .2, .12), .6, .6),
    # Far blocks are tinted towards the horizon haze so they read as distance, not as walls.
    block=mat('MAT_DistantBlock', (.74, .66, .72) if BLOOM else (.66, .68, .72), .95),
    dry=mat('MAT_PoolMosaic_Dry', tex='T_PoolMosaic_Dry.png', size=1., rough=.7),
    rain=mat('MAT_RainWater', (.42, .5, .54), .02),
)
EXT = empty('Lot', parent=ROOT_E, size=.6)


def ground_h(x, y):
    """Gentle uneven ground, flat at the door threshold and along the basin's edge."""
    h = .12 * math.sin(x * .35 + 1.3) * math.sin(y * .28 + .4) + .06 * math.sin(x * 1.1 + y * .7)
    near_door = math.hypot(x, y) < 3.
    near_pool = POOL[0] - 1. < x < POOL[1] + 1. and POOL[2] - 1. < y < POOL[3] + 1.
    return 0. if near_door or near_pool else h


def grid_patch(mb, x0, x1, y0, y1, m, step=1.):
    nx, ny = max(1, int((x1 - x0) / step)), max(1, int((y1 - y0) / step))
    verts = [(x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny, 0) for j in range(ny + 1) for i in range(nx + 1)]
    verts = [(x, y, ground_h(x, y)) for x, y, _ in verts]
    faces = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i)
             for j in range(ny) for i in range(nx)]
    mb.mesh(verts, faces, m, smooth=True)


# ---------------------------------------------------------------- ground with the basin cut out
gr = MB('Lot_Ground')
x0, x1, y0, y1 = POOL
for (a0, a1, b0, b1) in [(-40, x0, -30, 60), (x1, 40, -30, 60), (x0, x1, -30, y0), (x0, x1, y1, 60)]:
    grid_patch(gr, a0, a1, b0, b1, M['moss'] if BLOOM else M['gravel'], 2.)   # bloom: the whole lot is moss
gr.build(EXT, role='static')

# The old deck tiles still lie around the door, broken off unevenly.
tl = MB('Lot_DeckRemnant')
for i in range(-3, 3):
    for j in range(0, 4):
        if math.hypot(i + .5, j) < 3.2 - r.random() * .9:
            tl.box((i * .6 + .01, j * .6 + .01, -.02), (i * .6 + .59, j * .6 + .59, .02), M['deck'])
tl.build(EXT, role='static')

# ---------------------------------------------------------------- the door that leads nowhere
H, BANDS = 2.3, [(0., .3, M['wall_blue']), (.3, 1.5, M['wall_white']), (1.5, 2.3, M['plaster'])]
fw = MB('Lot_DoorFragment')
wall(fw, 'X', -1.9, 1.9, -.25, 0., [(-.6, .6, 0, 2.2)])
xa, ph_ = -1.9, r.uniform(0, 6)                            # broken top: uneven widths, heights drift smoothly
while xa < 1.9:
    wd = min(r.uniform(.12, .32), 1.9 - xa)
    top = 2.3 + .45 + .3 * math.sin(xa * 2.1 + ph_) + r.uniform(-.12, .12) - .55 * max(0, abs(xa) - 1.4) / .5
    if top > 2.32:
        fw.box((xa, -.25, 2.3 - .01), (xa + wd, 0., top), M['plaster'])
    xa += wd
for k in range(5):
    cstrut_ = (r.uniform(-1.7, 1.7), -.12)
    p = Vector((cstrut_[0], cstrut_[1], 2.9))
    q = p + Vector((r.uniform(-.2, .2), r.uniform(-.1, .1), r.uniform(.3, .7)))
    fw.cylinder(.012, (q - p).length, M['rebar'],
                Matrix.Translation(p) @ (q - p).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4(), n=5)
for x in (-.68, .6):                                       # frame
    fw.box((x, -.27, 0), (x + .08, .02, 2.28), M['metal'])
fw.box((-.6, -.27, 2.2), (.6, .02, 2.28), M['metal'])
fw.box((-.45, .02, 2.32), (.45, .08, 2.6), M['metal'])
fw.quad((0, .08, 2.46), .9, .28, '+Y', M['sign_exit'], .002)  # STAFF EXIT, seen from outside
fw.build(EXT, role='static')
dr = MB('Lot_Door')
dr.box((0, 0, 0), (.05, 1.2, 2.2), M['door'])
dr.box((.05, 1.0, .95), (.1, 1.1, 1.05), M['metal'])
dr.box((-.001, .25, 1.35), (.051, .95, 1.75), M['frosted'])
dr.build(EXT, loc=(-.6, .02, 0), rot=(0, 0, math.radians(-8)), role='door_hinge_Z')   # standing open

# ---------------------------------------------------------------- the broken pool basin
bs = MB('Lot_PoolBasin')
bs.box((x0, y0, -PD - .2), (x1, y1, -PD), M['dry'])
for (a, b, c_, d_) in [(x0 - .25, x0, y0, y1), (x1, x1 + .25, y0, y1), (x0 - .25, x1 + .25, y0 - .25, y0),
                       (x0 - .25, x1 + .25, y1, y1 + .25)]:
    along_y = (d_ - c_) > (b - a)
    s0, s1 = (c_, d_) if along_y else (a, b)
    s, ph_ = s0, r.uniform(0, 6)
    while s < s1:                                          # the walls crumble: heights drift, pieces vary in width
        wd = min(r.uniform(.2, .6), s1 - s)
        top = min(-.01, -.25 - .22 * math.sin(s * .9 + ph_) - .15 * math.sin(s * 2.7) - r.uniform(0, .12))
        if along_y:
            bs.box((a, s, -PD - .2), (b, s + wd, top), M['dry'])
        else:
            bs.box((s, c_, -PD - .2), (s + wd, d_, top), M['dry'])
        s += wd
for k in range(int((x1 - x0 + .6) / .5)):                  # coping survives in pieces
    for yy in (y0 - .3, y1):
        if r.random() < .55:
            bs.box((x0 - .3 + k * .5, yy, -.03), (x0 - .3 + k * .5 + .48, yy + .3, .03), M['coping'])
rx1, ry1 = x0 + 2.4, y0 + PD * 8
bs.mesh([(x0, y0, -PD), (rx1, y0, -PD), (rx1, ry1, -PD), (x0, ry1, -PD), (x0, y0, 0), (rx1, y0, 0)],
        [(0, 3, 2, 1), (0, 1, 5, 4), (0, 4, 3), (1, 2, 5), (4, 5, 2, 3)], M['dry'])        # the ramp, still there
lx = (rx1 + x1) / 2
bs.box((lx - .125, y0 + 1.5, -PD), (lx + .125, y1 - 1.5, -PD + .004), M['lane'])
bs.build(EXT, role='static')
if not BLOOM:   # rainwater pooled in the deep end
    rw = MB('Lot_RainWater')
    rw.mesh([(rx1 - .2, ry1 - 1, -PD + .06), (x1, ry1 - 1, -PD + .06), (x1, y1, -PD + .06), (rx1 - .2, y1, -PD + .06)],
            [(0, 1, 2, 3)], M['rain'])
    rw.build(EXT, role='water')

# ---------------------------------------------------------------- rubble, chunks and rebar
rb = MB('Lot_Rubble')
RUBBLE = [(-8, 6, 3.2), (-12, 16, 4.0), (9, 4, 2.6), (11, 22, 3.6), (-6, 27, 3.0), (6, 30, 2.4), (-15, 4, 2.2),
          (15, 12, 2.8), (1.5, 15, 1.6)]
for i, (x, y, s) in enumerate(RUBBLE):
    z = -PD if (x0 < x < x1 and y0 < y < y1) else ground_h(x, y)
    mound_into(rb, (x, y, z), '+Z', s, s * .8, s * .25, r, M['concrete'], res=(10, 8), spin=r.uniform(0, 6))
for _ in range(55):
    x, y, s = r.uniform(-17, 17), r.uniform(-4, 31), r.uniform(.12, .42)
    if math.hypot(x, y) < 4 or (abs(x) < 3.5 and 0 < y < 6) or (x0 - .5 < x < x1 + .5 and y0 - .5 < y < y1 + .5):
        continue   # (keeps the first view out of the door clear)
    rb.box((-s, -s * .6, -s * .4), (s, s * .6, s * .4), M['concrete'],
           T((x, y, ground_h(x, y) + s * .2), rz=r.uniform(0, 6), rx=r.uniform(-.4, .4), ry=r.uniform(-.4, .4)))
for _ in range(16):
    x, y = r.choice(RUBBLE)[:2]
    p = Vector((x + r.uniform(-1, 1), y + r.uniform(-1, 1), ground_h(x, y) + .2))
    q = p + Vector((r.uniform(-.6, .6), r.uniform(-.6, .6), r.uniform(.4, 1.3)))
    rb.cylinder(.012, (q - p).length, M['rebar'],
                Matrix.Translation(p) @ (q - p).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4(), n=5)
rb.build(EXT, role='static')

# ---------------------------------------------------------------- the lifeguard chair, alone in the lot
lg = MB('Lot_LifeguardChair')


def lstrut(p, q, rad=.03, n=8):
    p, q = Vector(p), Vector(q)
    lg.cylinder(rad, (q - p).length, M['lifeguard'],
                Matrix.Translation(p) @ (q - p).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4(), n=n)


cxl, cyl = LG2
for sx in (-1, 1):
    for sy in (-1, 1):
        lstrut((cxl + sx * .45, cyl + sy * .45, 0), (cxl + sx * .3, cyl + sy * .3, 1.55))
lg.box((cxl - .32, cyl - .32, 1.55), (cxl + .32, cyl + .32, 1.6), M['lifeguard'])
lg.box((cxl + .27, cyl - .27, 1.6), (cxl + .32, cyl + .27, 2.15), M['lifeguard'])
lg.box((cxl - .58, cyl - .32, .95), (cxl - .44, cyl + .32, .98), M['lifeguard'])
for z in (.35, .7, 1.05, 1.38):
    lstrut((cxl + .45 - z * .1, cyl - .42 + z * .1, z), (cxl + .45 - z * .1, cyl + .42 - z * .1, z), .018, 6)
lg.build(EXT, role='decor')

# ---------------------------------------------------------------- site hoarding, the banner scrap, the city
hd = MB('Lot_Hoarding')
L0, L1_, B0, B1 = LOT


def panels(a0, a1, fixed, along, facing):
    n = int((a1 - a0) / 2.4)
    for k in range(n):
        if r.random() < .12:
            continue                                      # a gap where a panel has gone
        a = a0 + k * 2.4 + 1.2
        lean = r.uniform(-.06, .06)
        c = (fixed, a, 1.25) if along == 'Y' else (a, fixed, 1.25)
        lo = Vector((c[0] - (.04 if along == 'Y' else 1.18), c[1] - (1.18 if along == 'Y' else .04), .05))
        hi = Vector((c[0] + (.04 if along == 'Y' else 1.18), c[1] + (1.18 if along == 'Y' else .04), 2.45))
        hd.box(tuple(lo), tuple(hi), M['hoard_back'], T((0, 0, 0)) @ Matrix.Translation(Vector(c)) @
               Matrix.Rotation(lean, 4, 'X' if along == 'X' else 'Y') @ Matrix.Translation(-Vector(c)))
        if k % 3 == 1:
            hd.quad(c, 2.3, 2.3, facing, M['hoarding'], .045)


panels(L0, L1_, B0, 'X', '+Y')
panels(L0, L1_, B1, 'X', '-Y')
panels(B0, B1, L0, 'Y', '+X')
panels(B0, B1, L1_, 'Y', '-X')
hd.build(EXT, role='static')
bn = MB('Lot_BannerScrap')                                 # the GRAND OPENING banner, caught on the fence
bv = [(-9.2, B1 - .07, .9), (-6.6, B1 - .09, 1.2), (-6.6, B1 - .1, 1.75), (-9.2, B1 - .08, 1.55)]
bn.mesh(bv, [(0, 1, 2, 3)], M['banner'], uvs=[(.05, .05), (.55, .05), (.55, .95), (.05, .95)])
bn.build(EXT, role='decor')
ct = MB('Lot_DistantCity')
for k in range(34):
    a = k / 34 * math.tau + r.uniform(-.05, .05)
    d_ = r.uniform(130, 190)
    w, dd, h = r.uniform(12, 30), r.uniform(10, 20), r.uniform(14, 55)
    ct.box((-w / 2, -dd / 2, 0), (w / 2, dd / 2, h), M['block'], T((math.cos(a) * d_, 13 + math.sin(a) * d_, -.5), rz=a))
ct.build(EXT, role='static_far')

# ---------------------------------------------------------------- bloom: everything overgrown
if BLOOM:
    NG = len(GROWTH[GL]['gradients'])
    mo = MB('Bloom_Mounds')
    for x, y, s in RUBBLE:
        z = -PD if (x0 < x < x1 and y0 < y < y1) else ground_h(x, y)
        mound_into(mo, (x, y, z + .05), '+Z', s * 1.3, s * 1.1, s * .3, r, r.choice((M['moss'], M['crust'])),
                   res=(10, 8), spin=r.uniform(0, 6))
    for _ in range(18):
        x, y = r.uniform(-16, 16), r.uniform(-4, 31)
        if math.hypot(x, y) < 3 or (x0 - .3 < x < x1 + .3 and y0 - .3 < y < y1 + .3):
            continue
        s = r.uniform(1.5, 3.5)
        mound_into(mo, (x, y, ground_h(x, y)), '+Z', s, s * .8, .18, r, M['moss'], res=(8, 6), spin=r.uniform(0, 6))
    for (cx_, cy_) in ((-1.5, 9), (1.5, 13), (-.5, 17), (2, 20)):        # the basin floor becomes a garden bed
        mound_into(mo, (cx_, cy_, -PD), '+Z', 3.2, 2.6, .2, r, M['moss'], res=(10, 8), spin=r.uniform(0, 6))
    mo.build(EXT, role='growth_static')
    keep = lambda x, y: math.hypot(x, y) > 1.6 and not (x0 - .4 < x < x1 + .4 and y0 - .4 < y < y1 + .4)
    pts = []
    for _ in range(26):
        c = (r.uniform(-15, 15), r.uniform(-3, 30))
        pts += [(x, y, ground_h(x, y)) for x, y, _ in scatter(r, c, (2.2, 1.8), 55, keep)]
    path = lambda x, y: keep(x, y) and abs(x - .4 * y / 6) > .7               # flowers right up to the door,
    for c in ((-2.4, 2.5), (2.6, 2.2), (-2.0, 5.2), (2.4, 5.0), (-4.5, .5), (4.6, .8)):   # a path left to the pool
        pts += [(x, y, ground_h(x, y)) for x, y, _ in scatter(r, c, (1.4, 1.2), 70, path)]
    pts += [(x, y, -PD + .05) for x, y, _ in scatter(r, ((x0 + x1) / 2, (y0 + y1) / 2), (3., 7.5), 420,
                                                     lambda x, y: x0 + .2 < x < x1 - .2 and y0 + .2 < y < y1 - .2)]
    pts += [(cxl + r.uniform(-.25, .25), cyl + r.uniform(-.25, .25), 1.6) for _ in range(10)]
    fl = MB('Bloom_Meadow')
    flowers_into(fl, pts, r, M['flowers'], .2, .55)
    fl.build(EXT, role='growth_cards')
    lic, licf = MB('Bloom_Lichen'), MB('Bloom_LichenFlowers')
    for f, c in ([('+Y', (x, .0, z)) for x, z in ((-1.3, 1.2), (1.3, .7), (1.4, 2.2), (-1.4, 2.3))] +
                 [('-Y', (x, -.25, z)) for x, z in ((-1.2, 1.5), (1.1, 1.0))] +
                 [('-Y', (x, B1 - .05, z)) for x, z in ((-14, 1.2), (-3, .9), (8, 1.4), (15, 1.0))] +
                 [('+X', (L0 + .05, y, z)) for y, z in ((4, 1.1), (18, 1.4), (28, .9))] +
                 [('-X', (L1_ - .05, y, z)) for y, z in ((2, 1.3), (14, 1.0), (25, 1.5))]):
        w = r.uniform(.6, 1.4)
        lichen_patch_into(lic, licf, c, f, w, w * r.uniform(.6, 1.), r, M['lichens'][r.randrange(5)], M['flowers'])
    lic.build(EXT, role='growth_static')
    licf.build(EXT, role='growth_cards')
    cu = MB('Bloom_MossCurtains')
    for k in range(9):
        card_into(cu, (-1.8 + k * .45, -.12, 2.75), .45, r.uniform(.4, 1.2), 0, M['hangmoss'])
    for k in range(40):
        a = r.uniform(L0 + 1, L1_ - 1)
        card_into(cu, (a, B1 - .1, 2.4), .5, r.uniform(.3, .9), 0, M['hangmoss'])
    for z in (1.6,):
        for sx, sy, yaw in ((-.32, 0, math.pi / 2), (0, -.32, 0), (0, .32, 0)):
            card_into(cu, (cxl + sx, cyl + sy, z), .55, r.uniform(.6, 1.0), yaw, M['hangmoss'])
    cu.build(EXT, role='growth_cards')
    for i, (x, y) in enumerate([(-6, 8), (8, 18), (-10, 24), (4, 6)]):
        coral('Bloom_Reef_%d' % i, (x, y, ground_h(x, y)), (0, 0, 1), r.uniform(.7, 1.1), 950 + i, GL, EXT, depth=3)

# ---------------------------------------------------------------- markers
mk = G['Markers']
empty('Ending_DoorAnchor', (0, 0, 0), mk, 'ending_door_anchor', .6)
empty('PlayerStart_Ending', (0, .7, 0), mk, 'player_spawn', .6)
empty('Audio_Wind', (0, 12, 3), mk, 'audio_source_ambience', .5)
if BLOOM:
    empty('Audio_Birds', (6, 16, 4), mk, 'audio_source_ambience', .5)
nav = MB('Nav_TeleportArea_Lot')
for (a0, a1, b0, b1) in [(L0 + .5, x0 - .4, B0 + .5, B1 - .5), (x1 + .4, L1_ - .5, B0 + .5, B1 - .5),
                         (x0 - .4, x1 + .4, .3, y0 - .4), (x0 - .4, x1 + .4, y1 + .4, B1 - .5)]:
    nav.mesh([(a0, b0, .05), (a1, b0, .05), (a1, b1, .05), (a0, b1, .05)], [(0, 1, 2, 3)], M['trigger'])
nav.build(mk, role='teleport_area')

# ---------------------------------------------------------------- export
bpy.context.view_layer.update()
exp = list(COL.objects)
bpy.ops.object.select_all(action='DESELECT')
for o in exp:
    o.select_set(True)
bpy.context.view_layer.objects.active = exp[0]
bpy.ops.export_scene.fbx(
    filepath=os.path.join(OUT, ROOT_NAME + '.fbx'), use_selection=True, object_types={'EMPTY', 'MESH'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, use_custom_props=True, path_mode='COPY',
    embed_textures=True, colors_type='SRGB')
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, ROOT_NAME + '.glb'), export_format='GLB', use_selection=True,
                          export_yup=True, export_extras=True, export_apply=True)
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in exp if o.type == 'MESH')
with open(os.path.join(OUT, 'manifest_%s.json' % ROOT_NAME), 'w', encoding='utf8') as fp:
    json.dump({'units': 'metres', 'tris': tris, 'objects': [
        {'name': o.name, 'role': o['tmuc_role'], 'blender_world_m': [round(v, 3) for v in o.matrix_world.translation]}
        for o in exp if 'tmuc_role' in o]}, fp, ensure_ascii=False, indent=1)

# ---------------------------------------------------------------- preview: the dawn sky as world light
for o in COL.objects:
    if o.get('tmuc_role', '').startswith('trigger') or o.get('tmuc_role') == 'teleport_area':
        o.hide_render = True
world = bpy.data.worlds.new('DawnSky')
scene.world = world
world.use_nodes = True
nt = world.node_tree
env = nt.nodes.new('ShaderNodeTexEnvironment')
env.image = bpy.data.images.load(tex_path('T_Sky_Dawn_Rose.png' if BLOOM else 'T_Sky_Dawn_Grey.png'))
nt.links.new(env.outputs['Color'], nt.nodes['Background'].inputs['Color'])
nt.nodes['Background'].inputs['Strength'].default_value = .9
# The sky's sun sits at u = 0.84, 6 degrees up: ahead and to the right of the player (backlit dawn).
ang = (.84 - .5) * math.tau
el = math.radians(6)
sun_dir = Vector((-math.cos(ang) * math.cos(el), math.sin(ang) * math.cos(el), math.sin(el)))
sd = bpy.data.lights.new('Sun_Dawn', 'SUN')
sd.energy, sd.angle = (2.8 if BLOOM else 2.2), math.radians(2)
sd.color = (1., .78, .7) if BLOOM else (1., .86, .72)
so = bpy.data.objects.new('Sun_Dawn', sd)
PREVIEW.objects.link(so)
so.rotation_euler = (-sun_dir).to_track_quat('-Z', 'Y').to_euler()


def ecam(name, loc, target, lens):
    d = bpy.data.cameras.new(name)
    d.lens, d.clip_end = lens, 400
    ob = bpy.data.objects.new(name, d)
    PREVIEW.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return ob


scene.render.engine = 'CYCLES'
try:
    prefs = bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type = 'OPTIX'
    prefs.get_devices()
    for dv in prefs.devices:
        dv.use = True
    scene.cycles.device = 'GPU'
except Exception as e:
    print('GPU setup skipped', e)
scene.cycles.samples = 96
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
scene.view_settings.view_transform = 'AgX'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, ROOT_NAME + '.blend'))
for fn, cam in [('a_stepping_out', ecam('Cam_Out', (0, .6, 1.6), (1.5, 14, .2), 18)),
                ('b_door_behind', ecam('Cam_Back', (2.6, 7.5, 1.6), (0, 0, 1.3), 22)),
                ('c_overview', ecam('Cam_Over', (15, -6, 9), (0, 12, 0), 22))]:
    scene.camera = cam
    scene.render.filepath = os.path.join(OUT, 'preview_%s_%s.png' % (ROOT_NAME, fn))
    bpy.ops.render.render(write_still=True)
print('BUILD_ENDING_COMPLETE', ROOT_NAME, len(exp), 'objects', tris, 'tris')
