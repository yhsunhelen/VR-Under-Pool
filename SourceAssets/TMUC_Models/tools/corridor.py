"""04_Corridor: the staff corridor between pool rooms, plus the opening (intro) of the game.

Run through build_pool_hall.py, which exec()s this file in `corridor` mode so it shares the hall's
materials (M), mesh builder (MB), growth helpers and the tile/plaster wall() builder:

    blender -b --disable-autoexec --python tools/build_pool_hall.py -- corridor intro      -> Corridor_00_Intro
    blender -b --disable-autoexec --python tools/build_pool_hall.py -- corridor normal     -> Corridor_01_Clean
    blender -b --disable-autoexec --python tools/build_pool_hall.py -- corridor empty      -> Corridor_02_Damp
    blender -b --disable-autoexec --python tools/build_pool_hall.py -- corridor inverted   -> Corridor_03_Overgrown

Local coordinates (Z up, metres): origin = the start doorway on the floor, which lines up with each
room's Corridor_Anchor. Run A goes +Y for 5 m, turns at a closed corner (hiding the next room while it
loads), and run B goes +X to the end door ("POOL HALL"), which opens into the next room's entrance.
"""
LV = 3 if INV else 2 if EMPTY else 1
CW, CH, CWT = 1.8, 2.7, .2                     # width, height, wall thickness
H = CH                                          # wall() reads H and BANDS
BANDS = [(0., .3, M['wall_blue']), (.3, 1.5, M['wall_white']), (1.5, CH, M['plaster'])]
XA0, XA1 = -CW / 2, CW / 2                      # run A spans x
A_LEN = 5.0
YB0, YB1 = A_LEN, A_LEN + CW                    # run B spans y
XB1 = XA1 + 6.2                                 # end wall
YM = (YB0 + YB1) / 2
DOOR = 1.2
r = random.Random(400 + LV + (10 if INTRO else 0))

M.update(
    calendar=mat('MAT_Calendar_L%d' % LV, tex='T_Calendar_L%d.png' % LV, rough=.7),
    board=mat('MAT_StaffBoard_L%d' % LV, tex='T_StaffBoard_L%d.png' % LV, rough=.6),
    sign_hall=mat('MAT_Sign_PoolHall', tex='T_Sign_PoolHall.png', rough=.4, emit_tex=True, strength=.6),
    sign_norun=mat('MAT_Sign_NoRunning', tex='T_Sign_NoRunning.png', rough=.5),
    tags=mat('MAT_LockerTags', tex='T_LockerTags.png', rough=.6),
    vent=mat('MAT_LockerVent', tex='T_LockerVent.png', rough=.5),
    locker=mat('MAT_Locker_Green', (.42, .55, .5), .45, .3, pbr='Metal016', size=0.8),
    tube=mat('MAT_Tube_On', (.95, .97, 1.), .3, emit=(.92, .96, 1.), strength=6.),
    tube_dead=mat('MAT_Tube_Dead', (.6, .62, .64), .3),
    yellow=mat('MAT_Plastic_Yellow', (1., .78, .1), .35, pbr='Plastic018B', size=0.6),
    bag=mat('MAT_TrashBag', (.03, .03, .035), .25),
    bottle_blue=mat('MAT_Bottle_Blue', (.2, .5, .85), .2, pbr='Plastic010', size=0.5),
    bottle_green=mat('MAT_Bottle_Green', (.3, .7, .45), .2, pbr='Plastic010', size=0.5),
    mophead=mat('MAT_MopHead', (.85, .83, .76), .95, pbr='Fabric019', size=0.3),
    wood=mat('MAT_Bench_Wood', (.6, .45, .3), .6, pbr='Wood026', size=1.0),
)
LAMPS = [('A', 1.6), ('A', 3.9), ('C', 0.), ('B', 3.0), ('B', 5.7)]       # tube positions
DEAD = {1: set(), 2: {1}, 3: {0, 1, 2, 3}}[LV]                             # which tubes are out


def cstrut(mb, p, q, rad, m, n=8):
    p, q = Vector(p), Vector(q)
    M4 = Matrix.Translation(p) @ (q - p).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    mb.cylinder(rad, (q - p).length, m, M4, n=n)


# ---------------------------------------------------------------- shell
sh = MB('Corr_Shell')
sh.box((XA0 - CWT, -CWT, -.2), (XB1 + CWT, YB1 + CWT, 0), M['deck'])                       # floor
wall(sh, 'X', XA0 - CWT, XA1 + CWT, 0, CWT, [(-DOOR / 2, DOOR / 2, 0, 2.2)])                # start wall
wall(sh, 'Y', -0., YB1 + CWT, XA0 - CWT, XA0, [])                                            # run A left
wall(sh, 'Y', CWT, YB0, XA1, XA1 + CWT, [])                                                  # run A right
wall(sh, 'X', XA1 + CWT, XB1 + CWT, YB0 - CWT, YB0, [])                                      # run B near
wall(sh, 'X', XA0 - CWT, XB1 + CWT, YB1, YB1 + CWT, [])                                      # run B far
wall(sh, 'Y', YB0 - CWT, YB1 + CWT, XB1, XB1 + CWT, [(YM - DOOR / 2, YM + DOOR / 2, 0, 2.2)])  # end wall
sh.build(G['Architecture'], role='static')
ce = MB('Corr_Ceiling')
ce.box((XA0 - CWT, -CWT, CH), (XB1 + CWT, YB1 + CWT, CH + .15), M['plaster'])
ce.build(G['Architecture'], role='static')

# Door frames; the end door is independent (hinge pivot) and swings out into the next room.
fr = MB('Corr_DoorFrames')
for x in (-DOOR / 2 - .08, DOOR / 2):
    fr.box((x, CWT - .02, 0), (x + .08, CWT + .03, 2.28), M['metal'])
fr.box((-DOOR / 2, CWT - .02, 2.2), (DOOR / 2, CWT + .03, 2.28), M['metal'])
for y in (YM - DOOR / 2 - .08, YM + DOOR / 2):
    fr.box((XB1 - .03, y, 0), (XB1 + .02, y + .08, 2.28), M['metal'])
fr.box((XB1 - .03, YM - DOOR / 2, 2.2), (XB1 + .02, YM + DOOR / 2, 2.28), M['metal'])
fr.build(G['Exit'], role='static')
ed = MB('Corridor_EndDoor')
ed.box((0, 0, 0), (.05, DOOR, 2.2), M['door'])
ed.box((-.05, DOOR - .2, .95), (0, DOOR - .1, 1.05), M['metal'])
ed.box((-.001, .25, 1.35), (.051, DOOR - .25, 1.75), M['frosted'])
ed.build(G['Exit'], loc=(XB1 + .02, YM - DOOR / 2, 0), role='door_hinge_Z')
sg = MB('Corridor_EndSign')
sg.box((XB1 - .05, YM - .45, 2.32), (XB1, YM + .45, 2.6), M['metal'])
sg.quad((XB1 - .05, YM, 2.46), .9, .28, '-X', M['sign_hall'], .002)
sg.build(G['Exit'], role='static')
if INTRO:   # the game starts here: the doorway behind the player is a closed locker-room door
    sd = MB('Corridor_StartDoor_Closed')
    sd.box((-DOOR / 2, CWT, 0), (DOOR / 2, CWT + .05, 2.2), M['door'])
    sd.box((DOOR / 2 - .2, CWT + .05, .95), (DOOR / 2 - .1, CWT + .1, 1.05), M['metal'])
    sd.build(G['Architecture'], role='static')

# Fluorescent tubes (some dead in later levels).
lights_on = []
tubes = MB('Corr_CeilingTubes')
for i, (run, t) in enumerate(LAMPS):
    c = (0., CWT + t, CH) if run == 'A' else (0., YM, CH) if run == 'C' else (XA1 + t, YM, CH)
    along_y = run in ('A', 'C')
    hx, hy = (.1, .6) if along_y else (.6, .1)
    tubes.box((c[0] - hx, c[1] - hy, CH - .06), (c[0] + hx, c[1] + hy, CH), M['cabinet'])
    tm = M['tube_dead'] if i in DEAD else M['tube']
    tubes.box((c[0] - hx * .35, c[1] - hy * .9, CH - .085), (c[0] + hx * .35, c[1] + hy * .9, CH - .06), tm)
    if i not in DEAD:
        lights_on.append((c, along_y))
tubes.build(G['Architecture'], role='static_emissive')

# ---------------------------------------------------------------- props
# Lockers along run A's left wall; Chen's (4th) stands ajar.
lk = MB('Corr_Lockers')
LY0, LW = .6, .38
for i in range(5):
    y0 = LY0 + i * LW
    lk.box((XA0, y0, 0), (XA0 + .45, y0 + LW - .01, .1), M['plastic_dark'])
    lk.box((XA0, y0, .1), (XA0 + .45, y0 + LW - .01, 1.85), M['locker'])
    if i != 3:
        lk.box((XA0 + .45, y0 + .01, .12), (XA0 + .47, y0 + LW - .02, 1.83), M['locker'])
        for z in (1.6, .35):
            lk.quad((XA0 + .47, y0 + LW / 2, z), .24, .12, '+X', M['vent'], .001)
lk.box((XA0 + .44, LY0, 1.87), (XA0 + .46, LY0 + 5 * LW, 1.97), M['plastic_dark'])
lk.quad((XA0 + .46, LY0 + 5 * LW / 2, 1.92), 5 * LW, .09, '+X', M['tags'], .001)
lk.box((XA0 + .05, LY0 + 3 * LW + .04, 1.2), (XA0 + .4, LY0 + 4 * LW - .05, 1.5), M['towel_blue'])  # inside Chen's
lk.build(G['Props'], role='decor')
ld = MB('Corr_Locker_Chen_Door')
ld.box((0, 0, .12), (.02, LW - .03, 1.83), M['locker'])
for z in (1.6, .35):
    ld.quad((.02, (LW - .03) / 2, z), .24, .12, '+X', M['vent'], .001)
ld.build(G['Props'], loc=(XA0 + .45, LY0 + 3 * LW + .01, 0), rot=(0, 0, math.radians(-70 if LV < 3 else -100)),
         role='decor')

# The cleaner's cart (the player's), at the end of run A before the turn.
cart = MB('Corr_CleaningCart')
cx0, cy0 = XA1 - .3, 3.75
for z in (.16, .86):
    cart.box((cx0 - .22, cy0 - .42, z - .03), (cx0 + .22, cy0 + .42, z), M['cabinet'])
for sx in (-.2, .2):
    for sy in (-.4, .4):
        cstrut(cart, (cx0 + sx, cy0 + sy, .05), (cx0 + sx, cy0 + sy, .86), .012, M['metal'], 6)
        cart.cylinder(.04, .03, M['plastic_dark'], T((cx0 + sx, cy0 + sy, .015), ry=math.pi / 2), n=10)
cart.cylinder(.17, .3, M['yellow'], T((cx0, cy0 - .2, .16)), n=16)                          # mop bucket
cart.box((cx0 - .12, cy0 - .32, .46), (cx0 + .12, cy0 - .1, .56), M['yellow'])              # wringer
cstrut(cart, (cx0 + .02, cy0 - .2, .3), (cx0 - .08, cy0 - .32, 1.35), .013, M['metal'], 6)  # mop handle
for k in range(10):
    a = k / 10 * math.tau
    cstrut(cart, (cx0 + .02, cy0 - .2, .3), (cx0 + .02 + .07 * math.cos(a), cy0 - .2 + .07 * math.sin(a), .2),
           .008, M['mophead'], 4)
cart.sphere(.2, M['bag'], T((cx0, cy0 + .25, .45)), nu=12, nv=8, scale=(1, 1.1, 1.3))         # trash bag
for i, (m, dy) in enumerate(((M['bottle_blue'], -.25), (M['bottle_green'], -.12), (M['bottle_blue'], 0.))):
    cart.cylinder(.035, .2, m, T((cx0 + .1, cy0 + dy, .86)), n=10)
cart.build(G['Props'], role='decor_player_cart')

# Radio on a shelf (the broadcasts), calendar and staff board in run B.
rd = MB('Corr_Radio')
rd.box((1.3, YB0, 1.48), (1.75, YB0 + .2, 1.5), M['metal'])
rd.box((1.36, YB0 + .03, 1.5), (1.69, YB0 + .16, 1.68), M['plastic_dark'])
rd.quad((1.46, YB0 + .16, 1.59), .16, .12, '+Y', M['grille'], .001)
rd.quad((1.6, YB0 + .16, 1.59), .14, .12, '+Y', M['grille'], .001)
cstrut(rd, (1.67, YB0 + .1, 1.68), (1.62, YB0 + .12, 1.95), .004, M['metal'], 5)
rd.build(G['Narrative'], role='static')
empty('Audio_Radio', (1.52, YB0 + .2, 1.6), G['Markers'], 'audio_source_pa', .2)
cal = MB('Corr_Calendar')
cal.quad((2.7, YB0, 1.45), .4, .55, '+Y', M['calendar'], .004)
cal.build(G['Narrative'], role='poster_swappable')
bd = MB('Corr_StaffBoard')
bd.box((4.15, YB1 - .02, 1.15), (5.15, YB1, 1.85), M['plastic_dark'])
bd.quad((4.65, YB1 - .02, 1.5), .9, .6, '-Y', M['board'], .002)
bd.build(G['Narrative'], role='poster_swappable')
ns = MB('Corr_Sign_NoRunning')
ns.quad((XA1, 1.5, 1.55), .4, .21, '-X', M['sign_norun'], .004)
ns.build(G['Narrative'], role='static')
bn = MB('Corr_Bench')
bn.box((1.6, YB1 - .38, .42), (3.2, YB1 - .02, .46), M['wood'])
for x in (1.7, 3.1):
    bn.box((x - .03, YB1 - .35, 0), (x + .03, YB1 - .05, .42), M['metal'])
bn.build(G['Props'], role='decor')

# Corridor clock: 21:50 like the rooms; in level 3 the hands are gone.
ck = MB('Corr_Clock')                                   # same construction as the hall clock, on run B's far wall
ck.cylinder(.16, .04, M['metal'], T((0, 0, 0), rx=math.pi / 2), n=32)
ck.disc(.15, M['clock'], T((0, -.041, 0), rx=math.pi / 2))
clock_c = ck.build(G['Narrative'], loc=(6.2, YB1, 2.2), role='static')
if LV < 3:
    for nm, L, wdt, ang in (('Corr_Clock_Hour', .08, .012, 21 * 30 + 25), ('Corr_Clock_Minute', .12, .008, 300)):
        hd = MB(nm)
        hd.box((-wdt / 2, -.006, -.015), (wdt / 2, 0, L), M['black'])
        hd.build(clock_c, loc=(0, -.045, 0), rot=(0, math.radians(ang), 0), role='clock_hand')

# ---------------------------------------------------------------- the opening (intro variant only)
if INTRO:
    # Training tape on a rolling TV stand at the corner, facing the player as they start.
    tv = MB('Intro_TrainingTV')
    tvx, tvy = -.35, YB1 - .35
    tv.box((tvx - .3, tvy - .22, .55), (tvx + .3, tvy + .22, .58), M['cabinet'])
    tv.box((tvx - .3, tvy - .22, .08), (tvx + .3, tvy + .22, .11), M['cabinet'])
    for sx in (-.27, .27):
        for sy in (-.19, .19):
            cstrut(tv, (tvx + sx, tvy + sy, .03), (tvx + sx, tvy + sy, .58), .012, M['metal'], 6)
    tv.box((tvx - .27, tvy - .2, .58), (tvx + .27, tvy + .22, 1.0), M['plastic_dark'])
    tv.box((tvx - .24, tvy - .21, .62), (tvx + .24, tvy - .2, .96), M['black'])
    tv_ob = tv.build(G['Narrative'], role='static')
    sc = MB('Intro_TrainingTV_Screen')
    sc.quad((tvx, tvy - .211, .79), .44, .32, '-Y', M['crt'])
    sc.build(tv_ob, role='video_screen')
    # Punch clock and card rack on run A's right wall: clocking in starts the shift (first broadcast).
    pc = MB('Intro_PunchClock')
    pc.box((XA1 - .14, 2.15, 1.25), (XA1, 2.45, 1.65), M['cabinet'])
    pc.disc(.1, M['clock'], T((XA1 - .141, 2.3, 1.52), ry=-math.pi / 2) @ Matrix.Rotation(-math.pi / 2, 4, 'Z'))
    pc.box((XA1 - .12, 2.27, 1.28), (XA1 - .14, 2.33, 1.31), M['black'])                     # card slot
    pc.box((XA1 - .06, 2.6, 1.0), (XA1, 2.95, 1.6), M['plastic_dark'])                       # card rack
    for k in range(5):
        lift = .08 if k == 3 else 0.                                                          # Chen's card
        pc.box((XA1 - .05, 2.63 + k * .065, 1.32 + lift), (XA1 - .045, 2.68 + k * .065, 1.55 + lift), M['towel_white'])
    pc.build(G['TaskTargets'], role='intro_punch_clock')
    empty('PlayerStart_Intro', (0., .9, 0.), G['Markers'], 'player_spawn', .6)

# ---------------------------------------------------------------- decay by level
DEC = empty('Decay', parent=ROOT_E, size=.4)
if LV == 2:
    dd = MB('Corr_Decals_Damp')
    for y0 in (.4, 2.8):
        dd.quad((XA1, y0 + 1.2, 1.5), 2.4, 2.2, '-X', M['streaks'], .003)
    for x0 in (1.4, 3.8):
        dd.quad((x0 + 1.2, YB1, 1.5), 2.4, 2.2, '-Y', M['streaks'], .003)
    for _ in range(14):
        f = r.choice(('-X', '-Y', '+Y', '-Z'))
        c = ((XA1, r.uniform(.4, 4.8), r.uniform(.1, 1.2)) if f == '-X' else
             (r.uniform(.5, 6.8), YB1, r.uniform(.1, 1.0)) if f == '-Y' else
             (r.uniform(1.2, 6.8), YB0, r.uniform(.1, 1.0)) if f == '+Y' else (r.uniform(-.7, 6.5), YM, CH))
        s = r.uniform(.35, .8)
        dd.quad(c, s, s, f, M['mold'][r.randrange(3)], .006, spin=r.uniform(0, math.tau))
    for (x, y, s) in ((0.1, 2.0, 1.0), (.3, 4.6, .8), (2.4, YM, 1.1), (5.6, YM + .2, .9)):
        dd.quad((x, y, .002), s, s * .7, '+Z', M['puddle'], spin=r.uniform(0, 3))
    dd.quad((4.0, YM, .003), 1.1, 1.1, '+Z', M['flora'][0], spin=.6)
    dd.build(DEC, role='decal')
    cr2 = MB('Corr_Crust')
    for c, f, w, h, ht in [((XA1 - .3, .5, 0), '+Z', .8, .7, .1), ((XB1 - .3, YB1 - .3, 0), '+Z', .9, .8, .12),
                           ((XA0 + .3, YB1 - .3, 0), '+Z', .7, .7, .1)]:
        mound_into(cr2, c, f, w, h, ht, r, M['crust'], res=(8, 6), spin=r.uniform(0, 6))
    cr2.build(DEC, role='growth_static')
    empty('Audio_Drip', (2.4, YM, CH - .1), G['Markers'], 'audio_source_drip', .2)
elif LV == 3:
    NG = len(GROWTH[GL]['gradients'])
    lic, licf = MB('Corr_Lichen'), MB('Corr_LichenFlowers')
    spots = ([('-X', (XA1, y, z)) for y, z in ((.7, .9), (2.9, 2.0), (3.3, .6), (4.6, 1.6), (1.1, 2.2))] +
             [('-Y', (x, YB1, z)) for x, z in ((.5, 1.4), (1.6, 2.1), (2.9, 1.0), (3.6, 2.2), (5.6, 1.1), (6.6, 1.8))] +
             [('+Y', (x, YB0, z)) for x, z in ((3.6, 1.3), (4.6, .6), (5.4, 2.0), (6.5, 1.0), (2.1, 2.2))] +
             [('+X', (XA0, y, 2.3)) for y in (1.0, 2.3)] + [('-Z', (x, YM, CH)) for x in (.6, 2.2, 4.2, 6.0)])
    for f, c in spots:
        w = r.uniform(.45, 1.1)
        lichen_patch_into(lic, licf, c, f, w, w * r.uniform(.6, 1.), r, M['lichens'][r.randrange(5)], M['flowers'])
    lic.build(DEC, role='growth_static')
    licf.build(DEC, role='growth_cards')
    mo = MB('Corr_Mounds')
    for c, w, h in [((XA1 - .25, 1.0, 0), .7, 1.4), ((XA0 + .7, 3.6, 0), .6, .9), ((1.0, YB1 - .3, 0), 1.4, .6),
                    ((5.2, YB0 + .3, 0), 1.6, .6), ((XB1 - .4, YB1 - .3, 0), .8, .6)]:
        mound_into(mo, c, '+Z', w, h, .2, r, M['moss'], res=(10, 7), spin=r.uniform(0, 6))
    mo.build(DEC, role='growth_static')
    keep = lambda x, y: not (abs(y - YM) < .45 and x > 0) and not (abs(x) < .45 and y < YB0)   # keep a path
    pts = (scatter(r, (XA1 - .3, 1.2), (.25, 1.0), 40, keep) + scatter(r, (XA0 + .65, 3.6), (.25, .6), 25, keep) +
           scatter(r, (1.6, YB1 - .3), (1.0, .25), 40, keep) + scatter(r, (5.0, YB0 + .3), (1.2, .25), 40, keep))
    me = MB('Corr_Meadow')
    flowers_into(me, pts, r, M['flowers'], .15, .4)
    me.build(DEC, role='growth_cards')
    cu = MB('Corr_MossCurtains')
    for y in [.6 + k * .45 for k in range(10)]:
        for x in (XA0 + .1, XA1 - .1):
            if r.random() < .6:
                card_into(cu, (x, y, CH - .02), .4, r.uniform(.3, .9), math.pi / 2, M['hangmoss'])
    for x in [.5 + k * .45 for k in range(14)]:
        for y in (YB0 + .1, YB1 - .1):
            if r.random() < .6:
                card_into(cu, (x, y, CH - .02), .4, r.uniform(.3, .9), 0, M['hangmoss'])
    cu.build(DEC, role='growth_cards')
    fi = MB('Corr_Filaments')
    for _ in range(14):
        filament_into(fi, (r.uniform(-.6, 6.8) if r.random() < .6 else r.uniform(-.6, .6),
                           YM if r.random() < .6 else r.uniform(.6, 4.6), CH - .02), r.uniform(.4, 1.3), r, GL, r.randrange(NG))
    fi.build(DEC, role='growth_static')
    for i, (base, nrm, size) in enumerate([((XA0 + .1, YB1 - .1, 0), (.5, -.5, 1), .55), ((XB1 - .1, YB0 + .1, 0), (-.5, .5, 1), .5)]):
        coral('Corr_Reef_%d' % i, base, nrm, size, 700 + i, GL, DEC, depth=2)

# ---------------------------------------------------------------- markers and triggers
mk = G['Markers']
empty('Corridor_Anchor', (0, 0, 0), mk, 'corridor_attach_point', .6)            # = the room's Corridor_Anchor
empty('NextRoom_Anchor', (XB1 + CWT, YM, 0), mk, 'next_room_entrance', .6, rot=(0, 0, math.radians(-90)))
tr = MB('CorridorEnd_Trigger')
tr.box((XB1 - 1.0, YB0 + .05, 0), (XB1 - .05, YB1 - .05, 2.2), M['trigger'])
tr.build(G['Exit'], role='trigger_corridor_end')
nav = MB('Nav_TeleportArea_Corridor')
for lo, hi in [((XA0 + .15, CWT + .15), (XA1 - .15, YB1 - .15)), ((XA1 - .15, YB0 + .15), (XB1 - .15, YB1 - .15))]:
    nav.mesh([(lo[0], lo[1], .01), (hi[0], lo[1], .01), (hi[0], hi[1], .01), (lo[0], hi[1], .01)], [(0, 1, 2, 3)], M['trigger'])
nav.build(mk, role='teleport_area')
empty('Audio_TubeHum', (2.5, YM, CH - .2), mk, 'audio_source_ambience', .2)

# ---------------------------------------------------------------- export (same settings as the halls)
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

# ---------------------------------------------------------------- preview renders (not exported)
for o in COL.objects:
    if o.get('tmuc_role', '').startswith('trigger') or o.get('tmuc_role') == 'teleport_area':
        o.hide_render = True
world = bpy.data.worlds.new('CorrWorld')
scene.world = world
world.use_nodes = True
world.node_tree.nodes['Background'].inputs[1].default_value = .05


def plight(name, loc, energy, size, colour=(1, 1, 1), shape='DISK'):
    d = bpy.data.lights.new(name, 'AREA')
    d.energy, d.color = energy, colour
    if isinstance(size, tuple):
        d.shape, d.size, d.size_y = 'RECTANGLE', size[0], size[1]
    else:
        d.size = size
    ob = bpy.data.objects.new(name, d)
    PREVIEW.objects.link(ob)
    ob.location = loc
    return ob


tint = {1: (.95, .97, 1.), 2: (.9, .95, .9), 3: (.75, .95, .95)}[LV]
for k, (c, along_y) in enumerate(lights_on):
    plight('Tube_%d' % k, (c[0], c[1], CH - .1), {1: 40, 2: 30, 3: 35}[LV], (.15, 1.1) if along_y else (1.1, .15), tint)
plight('Fill', (2.5, YM, CH - .3), {1: 10, 2: 8, 3: 18}[LV], 3, (.6, .9, 1.) if LV == 3 else (1, 1, 1))
if LV == 1:
    plight('Fill_A', (0, 2.5, CH - .3), 8, 2)


def pcam(name, loc, target, lens):
    d = bpy.data.cameras.new(name)
    d.lens = lens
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
for fn, cam in [('a_start', pcam('Cam_Start', (0, .55, 1.6), (0, 6.5, 1.1), 18)),
                ('b_turn', pcam('Cam_Turn', (-.3, YM, 1.6), (XB1, YM, 1.1), 18)),
                ('c_wall', pcam('Cam_Wall', (3.0, YB0 + .35, 1.55), (4.9, YB1, 1.4), 20))]:
    scene.camera = cam
    scene.render.filepath = os.path.join(OUT, 'preview_%s_%s.png' % (ROOT_NAME, fn))
    bpy.ops.render.render(write_still=True)
print('BUILD_CORRIDOR_COMPLETE', ROOT_NAME, len(exp), 'objects', tris, 'tris')
