"""Build the pool hall for Unity, one variant per level. All levels share this architecture.

Run:  blender -b --python tools/build_pool_hall.py -- normal          -> output/01_Pool_Normal
      blender -b --python tools/build_pool_hall.py -- empty           -> output/02_Pool_Empty
      blender -b --python tools/build_pool_hall.py -- inverted        -> output/03_Pool_Inverted
      add `muted` after empty / inverted for the no-saturated-colour version (-> ..._Muted folders)
Needs textures from tools/make_01_textures.py (shared), make_02_textures.py and make_03_textures.py.

Blender is Z up, metres. Interior X[-7,7] (14 m), Y[0,24] (24 m), Z[0,6]. Deck top Z=0.
Pool opening X[-3,4] Y[4,20], floor Z=-1.3, water Z=-0.15. Ramp X[-3,-0.6], 1:8, Y 4 -> 14.4.
Entrance on the Y=0 wall, staff exit on the Y=24 wall, high windows on the X=+7 wall,
furniture along the X=-7 wall.
"""
import bpy, bmesh, math, os, sys, json, random
import mathutils
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ['normal']
# `-- corridor intro|normal|empty|inverted` builds the staff corridor (tools/corridor.py) for that level
# instead of the hall; it reuses this file's materials and helpers.
# `-- ending closed|bloom` builds the outdoor ending (tools/ending.py) the same way.
CORRIDOR = ARGS[0] == 'corridor'
INTRO = CORRIDOR and ARGS[1] == 'intro'
ENDING = ARGS[0] == 'ending'
BLOOM = ENDING and ARGS[1] == 'bloom'
if CORRIDOR:
    ARGS = ['normal' if INTRO else ARGS[1]] + ARGS[2:]
elif ENDING:   # the bloom ending borrows level 3's growth materials
    ARGS = ['inverted' if BLOOM else 'normal'] + ARGS[2:]
VARIANT = ARGS[0]
MUTED = 'muted' in ARGS[1:]   # same rooms, growth without saturated colour (bone, ash, lichen, pearl)
SCENE_DIR, ROOT_NAME = {'normal': ('01_Pool_Normal', 'PoolHall_01_Normal'),
                        'empty': ('02_Pool_Empty', 'PoolHall_02_Empty'),
                        'inverted': ('03_Pool_Inverted', 'PoolHall_03_Inverted'),
                        'swatch': ('_palette_preview', 'PaletteSwatch')}[VARIANT]
if CORRIDOR:
    SCENE_DIR = '04_Corridor'
    ROOT_NAME = 'Corridor_00_Intro' if INTRO else {'normal': 'Corridor_01_Clean', 'empty': 'Corridor_02_Damp',
                                                   'inverted': 'Corridor_03_Overgrown'}[VARIANT]
if ENDING:
    SCENE_DIR, ROOT_NAME = '05_Ending_Outside', 'Ending_Bloom' if BLOOM else 'Ending_Closed'
if MUTED:
    SCENE_DIR, ROOT_NAME = SCENE_DIR + '_Muted', ROOT_NAME + '_Muted'
EMPTY = VARIANT == 'empty'
INV = VARIANT == 'inverted'
GL = VARIANT + ('_muted' if MUTED else '')            # growth palette key
L2, L3 = ('L2M', 'L3M') if MUTED else ('L2', 'L3')    # suffix for level-specific materials and textures
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
OUT = os.path.join(ROOT, 'output', SCENE_DIR)
# Own textures first, then levels 3 and 2 (decay sets, incl. the muted ones), then the shared level-1 set.
TEX_DIRS = [os.path.join(OUT, 'textures')] + [os.path.join(ROOT, 'output', d, 'textures')
                                              for d in ('03_Pool_Inverted', '02_Pool_Empty', '01_Pool_Normal')]
os.makedirs(OUT, exist_ok=True)
rng = random.Random(29)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
COL = bpy.data.collections.new(SCENE_DIR)
scene.collection.children.link(COL)
PREVIEW = bpy.data.collections.new('90_Preview_ONLY')
scene.collection.children.link(PREVIEW)

# ---------------------------------------------------------------- materials
MATS = {}


def tex_path(name):
    return next(p for p in (os.path.join(d, name) for d in TEX_DIRS) if os.path.exists(p))


# CC0 PBR texture sets from ambientCG (see third_party/ambientcg/CREDITS.md); only their JPG maps are used.
PBR_DIR = os.path.join(ROOT, 'third_party', 'ambientcg')


# Prop sets whose colour map is replaced by a neutral grey detail map (tools/make_pbr_detail.py, average
# 0.92) and multiplied by the material's own colour.
DETAIL_SETS = {'Plastic018B', 'Plastic010', 'Metal016', 'Fabric019'}


def pbr_into(m, p, asset, tint=None):
    """Wire an ambientCG set into a material: colour (optionally tinted), roughness, normal, metalness."""
    nt = m.node_tree
    base = os.path.join(PBR_DIR, asset, 'extracted', asset + '_1K-JPG_')

    def img(kind, colour):
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = bpy.data.images.load(base + kind + '.jpg', check_existing=True)
        if not colour:
            t.image.colorspace_settings.name = 'Non-Color'
        return t
    c = img('ColorN' if asset in DETAIL_SETS else 'Color', True)
    if tint:   # tint by multiplying (values above 1 brighten); in Unity set it as the material's colour
        mix = nt.nodes.new('ShaderNodeMix')
        mix.data_type, mix.blend_type = 'RGBA', 'MULTIPLY'
        mix.inputs['Factor'].default_value = 1.
        mix.inputs[7].default_value = (*tint, 1)
        nt.links.new(c.outputs['Color'], mix.inputs[6])
        nt.links.new(mix.outputs[2], p.inputs['Base Color'])
    else:
        nt.links.new(c.outputs['Color'], p.inputs['Base Color'])
    r = img('Roughness', False)
    if asset in DETAIL_SETS:   # props: keep the material's own roughness, the map only varies it a little
        mr = nt.nodes.new('ShaderNodeMapRange')
        base_r = p.inputs['Roughness'].default_value
        mr.inputs['To Min'].default_value, mr.inputs['To Max'].default_value = max(base_r - .12, 0), min(base_r + .12, 1)
        nt.links.new(r.outputs['Color'], mr.inputs['Value'])
        nt.links.new(mr.outputs['Result'], p.inputs['Roughness'])
    else:
        nt.links.new(r.outputs['Color'], p.inputs['Roughness'])
    nm = nt.nodes.new('ShaderNodeNormalMap')
    if asset in DETAIL_SETS:
        nm.inputs['Strength'].default_value = .45
    nt.links.new(img('NormalGL', False).outputs['Color'], nm.inputs['Color'])
    nt.links.new(nm.outputs['Normal'], p.inputs['Normal'])
    if os.path.exists(base + 'Metalness.jpg') and asset not in DETAIL_SETS:   # props: one metal value, no patchy shine
        nt.links.new(img('Metalness', False).outputs['Color'], p.inputs['Metallic'])


def mat(name, color=(1, 1, 1), rough=.6, metal=0., tex=None, size=1., emit=None, strength=0.,
        transmission=0., alpha=1., emit_tex=False, film=0., vcol=False, pbr=None, tint=None, normal=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    p = nt.nodes.new('ShaderNodeBsdfPrincipled')
    o = nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(p.outputs['BSDF'], o.inputs['Surface'])
    p.inputs['Base Color'].default_value = (*color, 1)
    if vcol:   # base colour comes from the 'Col' vertex colours (Unity: TMUC/Iridescent shader)
        vc = nt.nodes.new('ShaderNodeVertexColor')
        vc.layer_name = 'Col'
        nt.links.new(vc.outputs['Color'], p.inputs['Base Color'])
    p.inputs['Roughness'].default_value = rough
    p.inputs['Metallic'].default_value = metal
    if tex:
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = bpy.data.images.load(tex_path(tex), check_existing=True)
        nt.links.new(t.outputs['Color'], p.inputs['Base Color'])
        if t.image.channels == 4 and alpha < 1:
            nt.links.new(t.outputs['Alpha'], p.inputs['Alpha'])
        if emit_tex:
            nt.links.new(t.outputs['Color'], p.inputs['Emission Color'])
            p.inputs['Emission Strength'].default_value = strength
    if normal:   # tangent-space normal map (OpenGL convention), e.g. the photo lichen
        nt_ = nt.nodes.new('ShaderNodeTexImage')
        nt_.image = bpy.data.images.load(tex_path(normal), check_existing=True)
        nt_.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(nt_.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], p.inputs['Normal'])
    if emit:
        p.inputs['Emission Color'].default_value = (*emit, 1)
        p.inputs['Emission Strength'].default_value = strength
    if transmission:
        p.inputs['Transmission Weight'].default_value = transmission
        p.inputs['IOR'].default_value = 1.33
    if alpha < 1 and not tex:
        p.inputs['Alpha'].default_value = alpha
    if film and 'Thin Film Thickness' in p.inputs:   # iridescence; Blender preview only
        p.inputs['Thin Film Thickness'].default_value = film
    if pbr:
        if pbr in DETAIL_SETS and tint is None:      # the detail map averages 0.92: keep the material colour
            tint = tuple(min(c_ / .92, 1.08) for c_ in color)
        pbr_into(m, p, pbr, tint)
    m.diffuse_color = (*color, 1)
    m['uv_size'] = size          # world metres covered by one texture repeat (box UVs)
    MATS[name] = m
    return m


M = dict(
    # Surfaces use real CC0 PBR sets (colour + roughness + normal); `size` = metres per texture repeat,
    # chosen from the tile count in each texture: Tiles107 is 8 x 8 tiles, Tiles133A is 10 x 10.
    deck=mat('MAT_DeckTile', pbr='Tiles107', tint=(.86, .88, .9), size=2.4),                # 30 cm floor tiles
    mosaic=(mat('MAT_PoolMosaic_Dry', tex='T_PoolMosaic_Dry.png', size=1.0, rough=.7) if EMPTY else
            mat('MAT_PoolMosaic', pbr='Tiles133A', tint=(.55, .8, .93), size=1.25)),       # 12.5 cm pool tiles
    coping=mat('MAT_CopingTile', pbr='Tiles107', tint=(.92, .95, .97), size=1.2),
    wall_white=mat('MAT_WallTile_White', pbr='Tiles107', size=1.2),                         # 15 cm wall tiles
    wall_blue=mat('MAT_WallTile_Blue', pbr='Tiles107', tint=(.62, .8, .92), size=1.2),
    plaster=mat('MAT_Plaster', pbr='PaintedPlaster017', tint=(1.25, 1.25, 1.25), size=2.5),
    lane=mat('MAT_LaneStripe', (.10, .30, .48), .3),
    metal=mat('MAT_BrushedMetal', pbr='Metal012', size=.5),
    frame=mat('MAT_WindowFrame', (.36, .39, .42), .4, .8, pbr='Metal016', size=0.8),
    glass=mat('MAT_WindowGlass', (.92, .97, 1.), .02, transmission=1.),
    water=mat('MAT_Water_Placeholder', (.55, .82, .9), .03, transmission=1.),
    ceiling_panel=mat('MAT_CeilingPanel', (.95, .97, 1.), .5, emit=(.9, .95, 1.), strength=2.),
    cabinet=mat('MAT_Cabinet_PaintedSteel', (.80, .82, .83), .5, .3, pbr='Metal016', size=0.8),
    tape_blue=mat('MAT_SlotMarker_Blue', (.10, .45, .80), .5, emit=(.1, .45, .8), strength=.4),
    towel_white=mat('MAT_Towel_White', (.93, .94, .95), .95, pbr='Fabric019', size=0.3),
    towel_blue=mat('MAT_Towel_Blue', (.55, .74, .86), .95, pbr='Fabric019', size=0.3),
    kb_blue=mat('MAT_Kickboard_Blue', (.36, .64, .86), .45, pbr='Plastic010', size=0.5),
    kb_mint=mat('MAT_Kickboard_Mint', (.52, .82, .72), .45, pbr='Plastic010', size=0.5),
    kb_yellow=mat('MAT_Kickboard_Yellow', (.95, .84, .45), .45, pbr='Plastic010', size=0.5),
    ring_blue=mat('MAT_SwimRing_Blue', (.40, .70, .88), .3, pbr='Plastic010', size=0.5),
    ring_white=mat('MAT_SwimRing_White', (.95, .96, .97), .3, pbr='Plastic010', size=0.5),
    silver=(mat('MAT_FloatBall_Iridescent', (.86, .88, .9), .06, 1., film=380.) if EMPTY or INV else
            mat('MAT_FloatBall_Silver', (.86, .88, .9), .06, 1.)),
    rope_blue=mat('MAT_LaneRope_Blue', (.12, .40, .78), .35, pbr='Plastic010', size=0.5),
    rope_white=mat('MAT_LaneRope_White', (.94, .95, .96), .35, pbr='Plastic010', size=0.5),
    chair_blue=mat('MAT_Chair_Blue', (.42, .63, .80), .3, .05, pbr='Plastic018B', size=0.6),
    chair_grey=mat('MAT_Chair_Grey', (.72, .74, .77), .3, .05, pbr='Plastic018B', size=0.6),
    goggle_pink=mat('MAT_Goggles_Pink', (.95, .55, .66), .35, pbr='Plastic010', size=0.5),
    goggle_lens=mat('MAT_Goggles_Lens', (.55, .75, .9), .05, .2),
    duck=mat('MAT_Duck_Yellow', (1., .82, .12), .35, pbr='Plastic010', size=0.5),
    beak=mat('MAT_Duck_Beak', (1., .45, .08), .4, pbr='Plastic010', size=0.5),
    black=mat('MAT_Black', (.02, .02, .02), .4),
    door=mat('MAT_Door_Grey', (.70, .73, .75), .45, .2, pbr='Metal016', size=0.8),
    frosted=mat('MAT_FrostedGlass', (.85, .9, .93), .35, transmission=.6),
    lamp_off=mat('MAT_Indicator_Off', (.10, .16, .12), .2),
    lamp_on=mat('MAT_Indicator_On', (.4, 1., .55), .2, emit=(.4, 1., .55), strength=6.),
    plastic_dark=mat('MAT_Plastic_Dark', (.16, .17, .18), .5, pbr='Plastic018B', size=0.6),
    lifeguard=mat('MAT_LifeguardChair_White', (.9, .91, .9), .45, pbr='Plastic018B', size=0.6),
    crate=mat('MAT_Crate_Plastic', (.78, .70, .55), .6, pbr='Plastic018B', size=0.6),
    banner=(mat('MAT_Banner_Torn_L3', tex='T_Banner_Torn_L3.png', rough=.85, alpha=.99) if INV else
            mat('MAT_Banner_Opening', tex='T_Banner_Opening.png', rough=.85)),
    poster=(mat('MAT_Poster_Rules_L2', tex='T_Poster_Rules_L2.png', rough=.7) if EMPTY else
            mat('MAT_Poster_Rules_' + L3, tex='T_Poster_Rules_%s.png' % L3, rough=.7) if INV else
            mat('MAT_Poster_Rules', tex='T_Poster_Rules.png', rough=.7)),
    roster=mat('MAT_Roster', tex='T_Roster.png', rough=.7),
    crt=(mat('MAT_CRT_Screen_L2', tex='T_CRT_Screen_L2.png', rough=.15, emit_tex=True, strength=.8) if EMPTY else
         mat('MAT_CRT_Screen_L3', tex='T_CRT_Screen_L3.png', rough=.15, emit_tex=True, strength=.8) if INV else
         mat('MAT_CRT_Screen', tex='T_CRT_Screen.png', rough=.15, emit_tex=True, strength=.8)),
    panel_dead=mat('MAT_CeilingPanel_Dead', (.55, .57, .6), .5),
    flyer=mat('MAT_Flyer_Opening', tex='T_Flyer_Opening.png', rough=.7),
    clock=mat('MAT_ClockFace', tex='T_ClockFace.png', rough=.4),
    sign_exit=mat('MAT_Sign_StaffExit', tex='T_Sign_StaffExit.png', rough=.4, emit_tex=True, strength=.6),
    sign_lost=mat('MAT_Sign_LostFound', tex='T_Sign_LostFound.png', rough=.6),
    sign_kb=mat('MAT_Sign_Kickboard', tex='T_Sign_Kickboard.png', rough=.6),
    floor_mark=(mat('MAT_FloorMark_Release_L3', tex='T_FloorMark_Release_L3.png', rough=.4, alpha=.99) if INV else
                mat('MAT_FloorMark_Return', tex='T_FloorMark_Return.png', rough=.4, alpha=.99)),
    grille=mat('MAT_SpeakerGrille', tex='T_SpeakerGrille.png', rough=.6),
    trigger=mat('MAT_Trigger_Debug', (.1, .5, 1.), .5, alpha=.2),
    # detail pass
    depth=mat('MAT_DepthMarks', tex='T_DepthMarks.png', rough=.3),
    gutter=mat('MAT_GutterGrate', tex='T_GutterGrate.png', rough=.5),
    wetsign=mat('MAT_WetFloorSign', tex='T_WetFloorSign.png', rough=.4),
    firstaid=mat('MAT_FirstAid', tex='T_FirstAid.png', rough=.4),
    waterboard=mat('MAT_WaterBoard', tex='T_WaterBoard.png', rough=.6),
    grime=mat('MAT_Decal_GrimeBand', tex='T_GrimeBand.png', rough=.8, alpha=.99),
    wear=mat('MAT_Decal_Wear', tex='T_WearPatch.png', rough=.6, alpha=.99),
    wet=mat('MAT_Decal_WetPatch', tex='T_Puddle.png', rough=.02, alpha=.99),
    red=mat('MAT_Paint_Red', (.72, .08, .07), .35, pbr='Metal016', size=0.8),
    white=mat('MAT_Plastic_White', (.94, .94, .93), .4, pbr='Plastic018B', size=0.6),
    duct=mat('MAT_Duct_Galvanised', (.68, .7, .72), .45, .8),
    hose=mat('MAT_Hose_Green', (.12, .35, .2), .5),
)
if EMPTY or INV:
    # Decay shared by levels 2 and 3 (identical materials, so Unity can share them).
    M.update(
        mold=[mat('MAT_Decal_Mold_%s' % k, tex='T_Mold_%s.png' % k, rough=.8, alpha=.99) for k in 'ABC'],
        streaks=mat('MAT_Decal_WallStreaks', tex='T_WallStreaks.png', rough=.9, alpha=.99),
    )
if INV:
    # Level-3 bloom: saturated decals, glowing inverted water, the child's slippers.
    M.update(
        flora=[mat('MAT_Decal_StainFlora_%s_%s' % (L3, k), tex='T_StainFlora_%s_%s.png' % (L3, k), rough=.5, alpha=.99)
               for k in 'AB'],
        lattice=mat('MAT_Decal_LatticeCrust_' + L3, tex='T_LatticeCrust_%s.png' % L3, rough=.5, alpha=.99),
        caustics=mat('MAT_Decal_Caustics_L3', tex='T_Caustics_L3.png', size=3., rough=.5, alpha=.99,
                     emit_tex=True, strength=.2 if not MUTED else .3),
        # Colour version: see-through water (alpha in the texture) with fine caustics, so the tiled basin,
        # lane line, ramp and lamps behind it read as the same pool as levels 1 and 2.
        # Muted version: pale white opaque water and white lamps, so the room reads white, not cyan.
        water_inv=mat('MAT_Water_Inverted_' + L3, (.85, .88, .9) if MUTED else (.35, .85, .9), .03,
                      tex='T_WaterCaustics_%s.png' % L3, size=3. if MUTED else 1.5, emit_tex=True,
                      strength=1.1 if MUTED else .8, alpha=1. if MUTED else .99),
        pool_lamp=mat('MAT_PoolLamp_' + L3, (.95, .97, 1.) if MUTED else (.6, .95, 1.), .2,
                      emit=(.92, .95, 1.) if MUTED else (.45, .95, 1.), strength=8.),
        swimpass_clear=mat('MAT_SwimPass_1999_Clear', tex='T_SwimPass_1999_Clear.png', rough=.3),
        slipper=mat('MAT_Slipper_ChildBlue', (.35, .62, .9), .45),
        # Big cheap fill: textured mounds and alpha cards instead of dense geometry (Quest 2 budget).
        crust=mat('MAT_GrowthCrust_' + L3, tex='T_GrowthCrust_%s.png' % L3, size=1.5, rough=.85),
        moss=mat('MAT_Moss_' + L3, tex='T_Moss_%s.png' % L3, size=1.2, rough=.9,
                 normal=None if MUTED else 'T_Moss_L3_N.png'),
        crust_statue=mat('MAT_GrowthCrust_Statue_' + L3, tex='T_GrowthCrust_%s.png' % L3, size=.45, rough=.8),
        flowers=mat('MAT_FlowerAtlas_' + L3, tex='T_FlowerAtlas_%s.png' % L3, rough=.7, alpha=.99, emit_tex=True,
                    strength=.35),
        hangmoss=mat('MAT_HangingMoss_' + L3, tex='T_HangingMoss_%s.png' % L3, rough=.85, alpha=.99),
        lichens=[mat('MAT_Lichen_L3_' + hue, tex='T_Lichen_L3_%s.png' % hue, size=1., rough=.9, alpha=.99,
                         normal='T_Lichen_L3_%s_N.png' % hue)
                 for hue in ('Teal', 'Ochre', 'Rust', 'Pink', 'Slate')] if not MUTED else [],
        bone=mat('MAT_Bone_' + L3, (.93, .92, .89) if MUTED else (.84, .79, .68), .6),
    )
if INV and MUTED:
    # The white version's own vocabulary: the room preserved in salt and crystal rather than grown over.
    M.update(
        salt=mat('MAT_SaltCrust_L3M', tex='T_Salt_L3M.png', size=.8, rough=.55),
        saltflat=mat('MAT_SaltFlat_L3M', tex='T_SaltFlat_L3M.png', size=2.5, rough=.45),
        crystal=mat('MAT_Crystal_L3M', (.93, .95, .98), .12, transmission=.55, film=300.),
        net=mat('MAT_LatticeNet_L3M', tex='T_LatticeNet_L3M.png', rough=.5, alpha=.99),
        threads=mat('MAT_HangingThreads_L3M', tex='T_HangingThreads_L3M.png', rough=.6, alpha=.99),
    )
if EMPTY:
    # Level-2 decay. Decals are alpha-blended quads; growth is static meshes.
    M.update(
        flora=[mat('MAT_Decal_StainFlora_%s' % k, tex='T_StainFlora_%s.png' % k, rough=.5, alpha=.99) for k in 'AB'],
        lattice=mat('MAT_Decal_LatticeCrust', tex='T_LatticeCrust.png', rough=.5, alpha=.99),
        waterline=mat('MAT_Decal_WaterlineStain', tex='T_WaterlineStain.png', rough=.8, alpha=.99),
        puddle=mat('MAT_Decal_Puddle', tex='T_Puddle.png', rough=.03, alpha=.99),
        ripple=mat('MAT_GhostRipple', tex='T_GhostRipple.png', rough=.2, alpha=.99),
        swimpass=mat('MAT_SwimPass_1999', tex='T_SwimPass_1999.png', rough=.3),
        lanyard=mat('MAT_Lanyard_Blue', (.2, .45, .75), .6),
        crust=mat('MAT_GrowthCrust_' + L2, tex='T_GrowthCrust_%s.png' % L2, size=1.5, rough=.8),
    )


# ---------------------------------------------------------------- mesh builder
class MB:
    """Accumulates geometry into one bmesh; untagged faces get world-scale box UVs."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')
        self.ex = self.bm.faces.layers.int.new('explicit_uv')
        self.mats = []
        self.cl = None   # vertex colour layer, created on first coloured face

    def flip(self, h):
        """Mirror everything about the plane z = h/2 (floor pool -> ceiling pool)."""
        for v in self.bm.verts:
            v.co.z = h - v.co.z
        bmesh.ops.reverse_faces(self.bm, faces=list(self.bm.faces))
        return self

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def mesh(self, verts, faces, m, T=None, smooth=False, uvs=None, col=None):
        """col: one RGBA for all vertices, or a per-vertex list."""
        T = T or Matrix.Identity(4)
        vs = [self.bm.verts.new(T @ Vector(v)) for v in verts]
        if col is not None and self.cl is None:
            self.cl = self.bm.loops.layers.color.new('Col')
        out = []
        for k, f in enumerate(faces):
            face = self.bm.faces.new([vs[i] for i in f])
            face.material_index = self.mi(m if not isinstance(m, list) else m[k])
            face.smooth = smooth
            if uvs:
                for loop, i in zip(face.loops, f):
                    loop[self.uv].uv = uvs[i]
                face[self.ex] = 1
            if self.cl is not None:
                for loop, i in zip(face.loops, f):
                    loop[self.cl] = (col[i] if isinstance(col, list) else col) if col is not None else (1, 1, 1, 1)
            out.append(face)
        return out

    def box(self, lo, hi, m, T=None):
        (x0, y0, z0), (x1, y1, z1) = lo, hi
        v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
             (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (3, 0, 4, 7), (1, 2, 6, 5)]
        return self.mesh(v, f, m, T)

    # facing -> (right, up, normal) as seen by a viewer looking at the front face
    BASIS = {'+X': ((0, 1, 0), (0, 0, 1), (1, 0, 0)), '-X': ((0, -1, 0), (0, 0, 1), (-1, 0, 0)),
             '-Y': ((1, 0, 0), (0, 0, 1), (0, -1, 0)), '+Y': ((-1, 0, 0), (0, 0, 1), (0, 1, 0)),
             '+Z': ((1, 0, 0), (0, 1, 0), (0, 0, 1)), '-Z': ((1, 0, 0), (0, -1, 0), (0, 0, -1))}

    def quad(self, center, w, h, facing, m, offset=0., spin=0., uv=(1., 1.)):
        """Textured rectangle facing an axis; `spin` rotates it in its plane (radians),
        `uv` repeats the texture (u, v) times across it."""
        U, V, N = (Vector(a) for a in self.BASIS[facing])
        c = Vector(center) + N * offset
        cs, sn = math.cos(spin), math.sin(spin)
        v = []
        for du, dv in ((-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)):
            v.append(c + U * (du * cs - dv * sn) + V * (du * sn + dv * cs))
        return self.mesh(v, [(0, 1, 2, 3)], m, uvs=[(0, 0), (uv[0], 0), (uv[0], uv[1]), (0, uv[1])])

    def torus(self, R, r, m, T=None, nu=32, nv=12, mats=None, stripe=4):
        verts, faces, fm = [], [], []
        for i in range(nu):
            a = 2 * math.pi * i / nu
            for j in range(nv):
                b = 2 * math.pi * j / nv
                verts.append(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b)))
        for i in range(nu):
            for j in range(nv):
                a, b = i * nv + j, i * nv + (j + 1) % nv
                c, d = ((i + 1) % nu) * nv + (j + 1) % nv, ((i + 1) % nu) * nv + j
                faces.append((a, d, c, b))
                fm.append(mats[(i // stripe) % len(mats)] if mats else m)
        return self.mesh(verts, faces, fm, T, smooth=True)

    def sphere(self, r, m, T=None, nu=24, nv=12, scale=(1, 1, 1), col=None):
        verts = [(0, 0, -r * scale[2])]
        for j in range(1, nv):
            b = -math.pi / 2 + math.pi * j / nv
            for i in range(nu):
                a = 2 * math.pi * i / nu
                verts.append((r * math.cos(b) * math.cos(a) * scale[0], r * math.cos(b) * math.sin(a) * scale[1], r * math.sin(b) * scale[2]))
        verts.append((0, 0, r * scale[2]))
        top = len(verts) - 1
        faces = [(0, 1 + (i + 1) % nu, 1 + i) for i in range(nu)]
        for j in range(nv - 2):
            for i in range(nu):
                a, b = 1 + j * nu + i, 1 + j * nu + (i + 1) % nu
                faces.append((a, b, b + nu, a + nu))
        faces += [(1 + (nv - 2) * nu + i, 1 + (nv - 2) * nu + (i + 1) % nu, top) for i in range(nu)]
        return self.mesh(verts, faces, m, T, smooth=True, col=col)

    def cylinder(self, r, h, m, T=None, n=16, cap=True, smooth=True, r_top=None, col=None, col_top=None):
        """Along local Z from 0 to h; r_top tapers it."""
        rt = r if r_top is None else r_top
        verts = [(rr * math.cos(2 * math.pi * i / n), rr * math.sin(2 * math.pi * i / n), z)
                 for z, rr in ((0, r), (h, rt)) for i in range(n)]
        faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        if cap:
            faces += [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
        cols = None if col is None else [col] * n + [col_top or col] * n
        return self.mesh(verts, faces, m, T, smooth=smooth, col=cols)

    def disc(self, r, m, T=None, n=48):
        """Textured disc in local XY facing +Z, UV circle inscribed in 0-1."""
        verts = [(0, 0, 0)] + [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), 0) for i in range(n)]
        uvs = [(.5, .5)] + [(.5 + .5 * math.cos(2 * math.pi * i / n), .5 + .5 * math.sin(2 * math.pi * i / n)) for i in range(n)]
        faces = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
        return self.mesh(verts, faces, m, T, uvs=uvs)

    def build(self, parent=None, loc=(0, 0, 0), rot=(0, 0, 0), role=None, subsurf=0, bevel=0.):
        """bevel: rounds sharp (>50 deg) edges by that width so they catch highlights, like real objects."""
        bm = self.bm
        bm.normal_update()
        for f in bm.faces:
            if f[self.ex]:
                continue
            size = self.mats[f.material_index].get('uv_size', 1.)
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for loop in f.loops:
                co = loop.vert.co
                u, v = ((co.x, co.y) if ax == 2 else (co.y, co.z) if ax == 0 else (co.x, co.z))
                loop[self.uv].uv = (u / size, v / size)
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        COL.objects.link(ob)
        ob.location = loc
        ob.rotation_euler = rot
        if parent:
            ob.parent = parent
        if role:
            ob['tmuc_role'] = role
        if subsurf:
            mod = ob.modifiers.new('Smooth', 'SUBSURF')
            mod.levels = mod.render_levels = subsurf
        if bevel:
            mod = ob.modifiers.new('Bevel', 'BEVEL')
            mod.width, mod.segments, mod.limit_method = bevel, 2, 'ANGLE'
            mod.angle_limit = math.radians(50)      # cylinders (45-degree facets) stay as they are
        return ob


def empty(name, loc=(0, 0, 0), parent=None, role=None, size=.25, rot=(0, 0, 0)):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = size
    COL.objects.link(e)
    e.location = loc
    e.rotation_euler = rot
    if parent:
        e.parent = parent
    if role:
        e['tmuc_role'] = role
    return e


def T(loc=(0, 0, 0), rz=0., rx=0., ry=0., s=1.):
    return (Matrix.Translation(loc) @ Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(ry, 4, 'Y')
            @ Matrix.Rotation(rx, 4, 'X') @ Matrix.Scale(s, 4))


# ---------------------------------------------------------------- growth palettes
# Colour lives on the growth, not the room: pastel pearl in level 2, saturated reef colours in level 3
# (reference: the Annihilation posters). Each gradient is root -> mid -> tip in sRGB 0-255, plus the
# glow colour of the emissive tips. Vertex colours carry the gradient; tips are a separate emissive material.
GROWTH = {
    'empty': dict(tag='L2', glow=.6, film=420., gradients=[
        ((240, 236, 232), (238, 200, 222), (208, 198, 242), (196, 240, 240)),
        ((240, 236, 232), (200, 232, 230), (232, 206, 236), (240, 220, 240))]),
    'inverted': dict(tag='L3', glow=2.2, film=520., gradients=[
        ((236, 226, 206), (246, 96, 52), (150, 52, 190), (90, 255, 150)),     # coral flame
        ((236, 226, 206), (24, 170, 160), (170, 240, 60), (255, 140, 60)),     # acid reef
        ((236, 226, 206), (236, 72, 120), (255, 170, 40), (120, 220, 255))]),  # rose / amber
    # Muted versions: no saturated colour. Level 2 back to plain pearl with no glow; level 3 bone,
    # ash and pale lichen with only a faint cold-white glow at the tips.
    'empty_muted': dict(tag='L2M', glow=0., film=420., gradients=[
        ((238, 234, 230), (232, 228, 228), (226, 224, 230), (236, 236, 236))]),
    'inverted_muted': dict(tag='L3M', glow=.5, film=420., gradients=[
        ((230, 226, 216), (200, 202, 190), (236, 234, 226), (225, 235, 238)),
        ((226, 222, 212), (178, 186, 172), (214, 210, 218), (220, 228, 232)),
        ((232, 228, 220), (210, 206, 196), (244, 242, 236), (232, 236, 236))]),
}
_growth_mats = {}


def lin(c):
    return tuple((v / 255) ** 2.2 for v in c)


def growth_mats(level):
    """(body, [tip per gradient]) for a level, created once."""
    if level not in _growth_mats:
        P = GROWTH[level]
        body = mat('MAT_Growth_Body_' + P['tag'], rough=.35, film=P['film'], vcol=True)
        tips = [mat('MAT_Growth_Tip_%s_%s' % (P['tag'], 'ABC'[k]), rough=.3, vcol=True,
                    emit=lin(g[3]), strength=P['glow']) for k, g in enumerate(P['gradients'])]
        _growth_mats[level] = (body, tips)
    return _growth_mats[level]


def gradient(level, k):
    """Colour along a branch, f = 0 at the root to 1 at the tip, as RGBA vertex colour."""
    # Byte vertex colours are stored as sRGB, so they take the palette values directly (no lin()).
    root, mid, tip, _ = (tuple(v / 255 for v in c) for c in GROWTH[level]['gradients'][k])

    def colour(f):
        a, b, t = (root, mid, f * 2) if f < .5 else (mid, tip, f * 2 - 1)
        return tuple(a[i] + (b[i] - a[i]) * t for i in range(3)) + (1.,)
    return colour


def jitter(rr, d, amt):
    return (d + Vector((rr.uniform(-amt, amt), rr.uniform(-amt, amt), rr.uniform(-amt, amt)))).normalized()


def coral_into(cr, origin, normal, size, rr, level, k, depth=3, trunks=None, tip_seg=(7, 4)):
    """Add a branching cluster to an existing builder; colour runs root -> tip along the branches."""
    body, tips = growth_mats(level)
    colour = gradient(level, k)
    up = Vector(normal).normalized()
    step = 1 / (depth + 1)

    def branch(p, d, length, radius, lvl, f0):
        q = p + d * length
        f1 = min(1., f0 + step)
        M4 = Matrix.Translation(p) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        cr.cylinder(radius, length, body, M4, n=6, cap=False, r_top=radius * .72, col=colour(f0), col_top=colour(f1))
        if lvl == 0:
            cr.sphere(radius * 1.9, tips[k], T(tuple(q)), nu=tip_seg[0], nv=tip_seg[1], col=colour(1.))
            return
        if rr.random() < .5:
            cr.sphere(radius * 1.3, body, T(tuple(q)), nu=tip_seg[0] - 1, nv=tip_seg[1], col=colour(f1))
        for _ in range(rr.choice((2, 2, 3))):
            branch(q, jitter(rr, d * 1.2 + up * .4, .8), length * rr.uniform(.6, .8), radius * .72, lvl - 1, f1)

    for _ in range(trunks or rr.randint(3, 5)):
        branch(Vector(origin), jitter(rr, up, .7), size * rr.uniform(.35, .5), size * .045, depth, 0.)


def filament_into(cr, top, length, rr, level, k, beads=True):
    """A thin strand hanging down from `top`, swaying slightly, beaded, with a glowing tip."""
    body, tips = growth_mats(level)
    colour = gradient(level, k)
    segs = max(4, int(length / .3))
    p = Vector(top)
    sway = Vector((rr.uniform(-1, 1), rr.uniform(-1, 1), 0)) * .03
    r0 = rr.uniform(.006, .011)
    for s in range(segs):
        f0, f1 = s / segs, (s + 1) / segs
        q = p + Vector((0, 0, -length / segs)) + sway * math.sin(s * .7)
        d = q - p
        M4 = Matrix.Translation(p) @ d.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
        cr.cylinder(r0 * (1 - .5 * f0), d.length, body, M4, n=4, cap=False, r_top=r0 * (1 - .5 * f1),
                    col=colour(f0), col_top=colour(f1))
        if beads and rr.random() < .15:
            cr.sphere(r0 * 2.2, body, T(tuple(q)), nu=5, nv=3, col=colour(f1))
        p = q
    cr.sphere(r0 * 3, tips[k], T(tuple(p)), nu=6, nv=4, col=colour(1.))
    return p


def mound_into(cr, c, facing, w, h, height, rr, m, res=(14, 10), spin=0.):
    """A low organic blob grown out of a surface: wavy outline, swells up to `height` along the surface
    normal, fades to zero at the rim so it melts into the wall or floor. About res[0]*res[1]*2 tris at most."""
    U, V, N = (Vector(a) for a in MB.BASIS[facing])
    cs, sn = math.cos(spin), math.sin(spin)
    U, V = U * cs + V * sn, V * cs - U * sn
    size = m.get('uv_size', 1.)
    ph = [rr.uniform(0, math.tau) for _ in range(6)]
    nx, ny = res
    verts, uvs = [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            s, t = i / nx * 2 - 1, j / ny * 2 - 1
            th = math.atan2(t, s)
            outline = .8 + .18 * math.sin(3 * th + ph[0]) + .1 * math.sin(5 * th + ph[1])
            rho = math.hypot(s, t) / outline
            if rho > 1:              # pull outer vertices onto the wavy outline: a smooth organic edge
                s, t, rho = s / rho, t / rho, 1.
            fall = max(0., 1 - rho * rho) ** .7
            bump = .75 + .25 * math.sin(s * 5 + ph[2]) * math.sin(t * 4 + ph[3]) + .1 * math.sin(s * 11 + t * 9 + ph[4])
            p = Vector(c) + U * (s * w / 2) + V * (t * h / 2) + N * (height * fall * bump + .006)
            verts.append(p)
            uvs.append(((Vector(c) - p).dot(U) / -size, (Vector(c) - p).dot(V) / -size))
    faces = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i)
             for j in range(ny) for i in range(nx)]
    cr.mesh(verts, faces, m, smooth=True, uvs=uvs)

    def rim(spacing):
        """Points along the wavy outline, roughly `spacing` apart (for flower borders)."""
        n = max(8, int(math.pi * (w + h) / 2 * .8 / spacing))
        out = []
        for k in range(n):
            th = k / n * math.tau
            o = .8 + .18 * math.sin(3 * th + ph[0]) + .1 * math.sin(5 * th + ph[1])
            out.append(Vector(c) + U * (math.cos(th) * o * w / 2) + V * (math.sin(th) * o * h / 2) + N * .006)
        return out
    return N, rim


def flowers_into(cr, spots, rr, m, hmin=.22, hmax=.55, up=None):
    """Meadow of crossed alpha cards, one atlas cell (4 x 2) per clump: 4 tris each.
    `up` grows them out of a wall or ceiling instead of the floor."""
    if up is not None:
        up = Vector(up).normalized()
        a0 = up.orthogonal().normalized()
        b0 = up.cross(a0)
    for x, y, z in spots:
        hgt = rr.uniform(hmin, hmax)
        wid = hgt * rr.uniform(.8, 1.05)
        cell = rr.randrange(8)
        u0, v0 = (cell % 4) / 4, 1 - (cell // 4 + 1) / 2
        yaw = rr.uniform(0, math.pi)
        for a in (yaw, yaw + math.pi / 2):
            if up is None:
                d, rise = Vector((math.cos(a), math.sin(a), 0)) * wid / 2, Vector((0, 0, hgt))
            else:
                d, rise = (a0 * math.cos(a) + b0 * math.sin(a)) * wid / 2, up * hgt
            b = Vector((x, y, z))
            cr.mesh([b - d, b + d, b + d + rise, b - d + rise], [(0, 1, 2, 3)], m,
                    uvs=[(u0, v0), (u0 + .25, v0), (u0 + .25, v0 + .5), (u0, v0 + .5)])


def lichen_patch_into(pmb, fmb, c, facing, w, h, rr, m, flower_mat):
    """An Annihilation-style lichen island: a low disc carrying one island cell of the colour's 2 x 2 atlas
    (lobed alpha margin, pale growth rim, cracked crust, fruiting cups; tools/make_03_textures.py), framed
    by small flowers growing out of the surface, with a few tufts inside. ~42 + flower tris."""
    U, V, N = (Vector(a) for a in MB.BASIS[facing])
    w, h = w * 1.3, h * 1.3                                    # the island fills ~0.6-0.9 of its disc
    sp = rr.uniform(0, math.tau)
    U, V = U * math.cos(sp) + V * math.sin(sp), V * math.cos(sp) - U * math.sin(sp)
    cell = rr.randrange(4)
    cu, cv = (cell % 2) * .5, 1 - (cell // 2 + 1) * .5          # atlas rows count from the top
    height = rr.uniform(.012, .03)
    seg = 14
    rings = [(0., 1.), (.55, .7), (1., 0.)]                    # (radius, swell) from the middle out
    verts, uvs = [], []
    for k, (rad, swell) in enumerate(rings):
        for i in range(1 if rad == 0 else seg):
            th = i / seg * math.tau
            s, t = rad * math.cos(th), rad * math.sin(th)
            verts.append(Vector(c) + U * (s * w / 2) + V * (t * h / 2) + N * (height * swell + .006))
            uvs.append((cu + (.5 + s * .5) * .5, cv + (.5 + t * .5) * .5))
    faces = [(0, 1 + i, 1 + (i + 1) % seg) for i in range(seg)]
    faces += [(1 + i, 1 + seg + i, 1 + seg + (i + 1) % seg, 1 + (i + 1) % seg) for i in range(seg)]
    pmb.mesh(verts, faces, m, smooth=True, uvs=uvs)
    # Flowers along the island margin (which sits at about 0.62-0.9 of the disc radius) and a few inside.
    n = max(8, int(math.pi * (w + h) / 2.6 * .8 / .085))     # same flower count as the unscaled patch
    pts = []
    for k in range(n):
        th = k / n * math.tau + rr.uniform(-.1, .1)
        o = rr.uniform(.66, .84)
        pts.append(Vector(c) + U * (math.cos(th) * o * w / 2) + V * (math.sin(th) * o * h / 2) + N * .01)
    pts += [Vector(c) + U * rr.gauss(0, w / 7) + V * rr.gauss(0, h / 7) + N * .02 for _ in range(rr.randint(2, 5))]
    flowers_into(fmb, [tuple(p) for p in pts], rr, flower_mat, .1, .22, up=N)


def scatter(rr, centre, radius, n, keep=lambda x, y: True, z=0.):
    """Clustered points in an ellipse, denser towards the middle."""
    out = []
    while len(out) < n:
        a, d = rr.uniform(0, math.tau), abs(rr.gauss(0, .5))
        x, y = centre[0] + math.cos(a) * d * radius[0], centre[1] + math.sin(a) * d * radius[1]
        if d < 1.2 and keep(x, y):
            out.append((x, y, z))
    return out


def card_into(cr, top, width, length, yaw, m):
    """A hanging alpha card (moss curtain), top edge at `top`."""
    d = Vector((math.cos(yaw), math.sin(yaw), 0)) * width / 2
    t = Vector(top)
    cr.mesh([t - d - Vector((0, 0, length)), t + d - Vector((0, 0, length)), t + d, t - d], [(0, 1, 2, 3)], m,
            uvs=[(0, 0), (1, 0), (1, 1), (0, 1)])


# ---------------------------------------------------------------- white version: salt, crystal, lattice
def crystal_into(cr, base, d, length, radius, m):
    """One hexagonal crystal with a pointed tip, flat-shaded (18 tris)."""
    M4 = Matrix.Translation(Vector(base)) @ Vector(d).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    ring = [(radius * math.cos(k * math.pi / 3), radius * math.sin(k * math.pi / 3)) for k in range(6)]
    verts = [(x, y, 0) for x, y in ring] + [(x * .9, y * .9, length) for x, y in ring] + [(0, 0, length + radius * 1.8)]
    faces = [(k, (k + 1) % 6, 6 + (k + 1) % 6, 6 + k) for k in range(6)] + [(6 + k, 6 + (k + 1) % 6, 12) for k in range(6)]
    cr.mesh(verts, faces, m, M4)


def crystal_cluster_into(cr, c, up, rr, m, n=8, size=.3):
    """A spray of crystals growing out of a surface."""
    up = Vector(up).normalized()
    side = up.orthogonal().normalized()
    for _ in range(n):
        off = Matrix.Rotation(rr.uniform(0, math.tau), 3, up) @ side * rr.uniform(0, size * .35)
        length = size * rr.uniform(.35, 1.)
        crystal_into(cr, Vector(c) + off, jitter(rr, up, .55), length, length * rr.uniform(.11, .18), m)


def crystal_tree_into(cr, base, height, rr, m):
    """A faceted, glassy branching tree (reference: the crystal trees on the beach in Annihilation)."""
    def branch(p, d, length, radius, depth):
        q = p + d * length
        M4 = Matrix.Translation(p) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        cr.cylinder(radius, length, m, M4, n=5, cap=False, smooth=False, r_top=radius * .7)
        if depth == 0:
            crystal_into(cr, q, d, length * .35, radius * .9, m)
            return
        for _ in range(rr.choice((2, 3, 3))):
            branch(q, jitter(rr, d + Vector((0, 0, .5)), .75), length * rr.uniform(.6, .78), radius * .66, depth - 1)
    branch(Vector(base), jitter(rr, Vector((0, 0, 1)), .12), height * .38, height * .035, 4)
    crystal_cluster_into(cr, base, (0, 0, 1), rr, m, 6, height * .2)


def net_into(cr, p00, p10, p11, p01, sag, m, res=(8, 6), tile=1.2):
    """A sagging sheet of lattice net stretched between four points; texture tiles every `tile` metres."""
    p00, p10, p11, p01, sag = (Vector(v) for v in (p00, p10, p11, p01, sag))
    w, h = (p10 - p00).length, (p01 - p00).length
    nx, ny = res
    verts, uvs = [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            u, v = i / nx, j / ny
            p = (p00 * (1 - u) + p10 * u) * (1 - v) + (p01 * (1 - u) + p11 * u) * v
            verts.append(p + sag * math.sin(math.pi * u) * math.sin(math.pi * v))
            uvs.append((u * w / tile, v * h / tile))
    faces = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i)
             for j in range(ny) for i in range(nx)]
    cr.mesh(verts, faces, m, uvs=uvs)


# ---------------------------------------------------------------- the seated skeleton (CC0 model)
# "LowPoly Rigged Skeleton (With IK)" by zisongbr on OpenGameArt, CC0 (credits: AstroDev; Fernando
# Ferreira). Read through the library loader only (no scripts in the file run); posed by aiming bones,
# then the pose is baked into a static mesh for Unity.
SKEL_SRC = os.path.join(ROOT, 'third_party', 'skeleton_a', 'extracted', 'Skeleton_a', 'Skel_base.blend')
SEATED = [('Bone.001', (0, -.15, 1)), ('Bone.002', (0, -.35, 1)), ('Bone.003', (0, -.85, 1)),
          ('Bone_L.002', (.06, -1, .04)), ('Bone_R.002', (-.06, -1, .04)),
          ('Bone_L.003', (0, -.45, -1)), ('Bone_R.003', (0, -.45, -1)),
          ('Bone_L.004', (0, -1, -.15)), ('Bone_R.004', (0, -1, -.15)),
          ('Right_A.001', (.08, -.45, -1)), ('Left_A.001', (-.08, -.45, -1)),
          ('Right_A.002', (-.3, -1, -.3)), ('Left_A.002', (.3, -1, -.3)),
          ('Right_A.003', (-.1, -.7, -1)), ('Left_A.003', (.1, -.7, -1))]


SB_V2 = os.path.join(ROOT, 'output', 'Skeleton_Bloom_v2')


def place_skeleton_bloom_v2(seat, parent):
    """Level 3 colour version: the reference-style overgrown skeleton from tools/build_skeleton_bloom_v2.py
    (~13.6k tris, 2 materials). Skipped: its chair and slippers (the level has chair 2 and the interactive
    Lost_Slippers_Child) and its wall fan card (the level already has a branch vine on that wall, and the
    card sat at an angle to the wall because chair 2 is turned 84 degrees)."""
    keep = ['SB_Skeleton', 'SB_Skull', 'SB_Moss', 'SB_GrowthCards']
    with bpy.data.libraries.load(os.path.join(SB_V2, 'Skeleton_Bloom_v2.blend'), link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n in keep]
    for img in bpy.data.images:
        if img.name.startswith('T_SB_'):
            img.filepath = os.path.join(SB_V2, 'textures', img.name)
    for o in dst.objects:
        local = o.matrix_world.copy()
        o.parent = None
        COL.objects.link(o)
        o.matrix_world = seat @ local
        o.parent = parent
        o.matrix_parent_inverse = parent.matrix_world.inverted()
    return dst.objects


ST_V1 = os.path.join(ROOT, 'output', 'Statue_Bloom_v1')


def place_statue_bloom(seat, parent):
    """Level 3 colour version: the broken, lichen-covered stone child from tools/build_statue_bloom.py,
    seated on chair 2 (`seat` = chair matrix) with the pigeon on the chair back, its fallen forearm, moss
    and flowers. The three loose stone pigeons are set round the hall, every one turned to face the chair."""
    with bpy.data.libraries.load(os.path.join(ST_V1, 'Statue_Bloom_v1.blend'), link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith('ST_')]
    for img in bpy.data.images:
        if img.name.startswith('T_ST_'):
            img.filepath = os.path.join(ST_V1, 'textures', img.name if img.name.endswith('.png') else img.name + '.png')
    chair_pos = seat.translation
    loose = {'ST_Bird_B': Matrix.Translation((X0 + .55, 11.6, 0)) @ Matrix.Rotation(math.radians(98), 4, 'Z')
             @ Matrix.Translation((.12, .265, .985)),                               # chair 1 back
             'ST_Bird_C': Matrix.Translation((LG[0] - .05, LG[1] + .12, 1.6)),      # lifeguard seat (headless)
             'ST_Bird_D': Matrix.Translation((4.35, 15.3, 0))}                      # deck by the pool edge
    names = {o.name for o in dst.objects}
    for o in dst.objects:
        COL.objects.link(o)
        if o.parent is not None and o.parent.name in names:
            continue                                                               # e.g. the headless bird's flowers
        if o.name in loose:
            m = loose[o.name]; d = chair_pos - m.translation
            o.parent = None
            o.matrix_world = m @ Matrix.Rotation(math.atan2(d.x, -d.y), 4, 'Z')    # local -Y looks at chair 2
        else:
            local = o.matrix_basis.copy(); o.parent = None                         # relative to the asset root
            o.matrix_world = seat @ local
        o.parent = parent
        o.matrix_parent_inverse = parent.matrix_world.inverted()
    return dst.objects


def chair_bloom(seat, parent, rr):
    """Level 3 colour version, chair 2: no figure, the chair itself swallowed by growth. One solid, lumpy
    moss mass (metaballs -> mesh, ~2.5k tris, photo moss with its normal map) fills the seat, climbs the
    back, pours over the front edge and the sides and spreads on the floor and a little up the wall; flower
    clumps and hanging moss cards sit on top of it, so the volume is solid geometry, not stacked plants.
    The slippers in front (Lost_Slippers_Child, local y -0.52) are left clear. `seat` = chair matrix."""
    E = []                                                       # (centre, radii) ellipsoids, chair-local
    E += [((0, -.04, .47), (.30, .30, .11)), ((0, .14, .58), (.27, .12, .14)), ((0, .21, .74), (.24, .1, .14)),
          ((-.05, .25, .88), (.18, .08, .1))]                    # seat cushion and the back, top edge left bare
    E += [((0, -.31, .4), (.25, .1, .1)), ((.03, -.34, .24), (.2, .09, .13)), ((-.02, -.33, .08), (.28, .12, .1))]
    for s in (-1, 1):                                            # over the sides and down the legs
        E += [((s * .27, -.05, .38), (.08, .26, .1)), ((s * .29, -.02, .2), (.09, .22, .14)), ((s * .33, .0, .04), (.2, .3, .08))]
    E += [((0, .1, .02), (.55, .4, .07)), ((-.55, -.25, .015), (.3, .22, .05)), ((.6, -.15, .015), (.28, .3, .05)),
          ((.35, .5, .02), (.3, .15, .06))]                      # floor pool, kept behind the slippers
    E += [((.05, .5, .35), (.3, .07, .3)), ((-.15, .52, .8), (.16, .06, .3)), ((.2, .53, .65), (.1, .05, .2))]   # up the wall
    for _ in range(26):                                          # lumps on the top surfaces
        c, r = rr.choice(E[:4] + E[7:9]), rr.uniform(.035, .07)
        E.append(((c[0][0] + rr.uniform(-.7, .7) * c[1][0], c[0][1] + rr.uniform(-.7, .7) * c[1][1], c[0][2] + c[1][2] * .7), (r, r, r * .8)))
    mbd = bpy.data.metaballs.new('ChairBloomMB'); mbd.resolution = mbd.render_resolution = .03; mbd.threshold = .6
    mo = bpy.data.objects.new('ChairBloomMB', mbd); scene.collection.objects.link(mo)
    for c, r in E:
        el = mbd.elements.new(); el.type = 'ELLIPSOID'; el.co = c; el.radius = 1.75; el.stiffness = 2.
        el.size_x, el.size_y, el.size_z = r
    deps = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(mo.evaluated_get(deps))
    bpy.data.objects.remove(mo); bpy.data.metaballs.remove(mbd)
    bm = bmesh.new(); bm.from_mesh(me); bpy.data.meshes.remove(me)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -.02], context='VERTS')   # nothing under the floor
    bm.normal_update()
    for v in bm.verts:                                           # lumpy, not blobby
        v.co += v.normal * .022 * mathutils.noise.noise(v.co * 9.)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=.002)
    tmp = bpy.data.meshes.new('tmp'); bm.to_mesh(tmp); bm.free()
    to = bpy.data.objects.new('tmp', tmp); scene.collection.objects.link(to)
    dm = to.modifiers.new('dec', 'DECIMATE'); dm.ratio = min(1., 2600 / max(1, len(tmp.polygons) * 2))
    me = bpy.data.meshes.new_from_object(to.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(to); bpy.data.meshes.remove(tmp)
    mass = MB('Growth_ChairMass')
    mass.mesh([seat @ v.co for v in me.vertices], [tuple(p.vertices) for p in me.polygons], M['moss'], smooth=True)
    tops = [(seat @ p.center, (seat.to_3x3() @ p.normal).normalized()) for p in me.polygons]
    bpy.data.meshes.remove(me)
    mass.build(parent, role='growth_static')
    # Flowers on the upward faces, hanging moss off the seat front and sides.
    fl = MB('Growth_ChairFlowers')
    up = [c for c, n in tops if n.z > .55 and c.z > .12]
    rr.shuffle(up)
    flowers_into(fl, [tuple(c - Vector((0, 0, .01))) for c in up[:46]], rr, M['flowers'], .12, .34)
    low = [c for c, n in tops if n.z > .3 and c.z < .12]
    rr.shuffle(low)
    flowers_into(fl, [tuple(c - Vector((0, 0, .01))) for c in low[:14]], rr, M['flowers'], .08, .2)
    rim = [(c, n) for c, n in tops if abs(n.z) < .35 and .3 < c.z < .55]
    rr.shuffle(rim)
    for c, n in rim[:12]:
        card_into(fl, tuple(c + n * .01), rr.uniform(.1, .2), rr.uniform(.18, .38), math.atan2(n.y, n.x) + math.pi / 2, M['hangmoss'])
    fl.build(parent, role='growth_cards')


def skeleton_figure(name, seat, scale, bone_mat, socket_mat, parent):
    """Seat the skeleton on a chair (`seat` = chair matrix). Returns the object and anchor points."""
    with bpy.data.libraries.load(SKEL_SRC, link=False) as (src, dst):
        dst.objects = list(src.objects)
    sk = next(o for o in dst.objects if o.type == 'MESH')
    arm = next(o for o in dst.objects if o.type == 'ARMATURE')
    tmp = bpy.data.collections.new('_skeleton_tmp')
    scene.collection.children.link(tmp)
    for o in (sk, arm):
        tmp.objects.link(o)
    rest_skull = [sk.matrix_world @ v.co for v in sk.data.vertices if (sk.matrix_world @ v.co).z > 4.95]
    for pb in arm.pose.bones:
        for c in pb.constraints:
            c.mute = True
    for bname, d in SEATED:                       # parents come first in the list
        bpy.context.view_layer.update()
        pb = arm.pose.bones[bname]
        m0 = pb.matrix.copy()
        q = (m0.to_3x3() @ Vector((0, 1, 0))).normalized().rotation_difference(Vector(d).normalized())
        pb.matrix = Matrix.Translation(m0.translation) @ q.to_matrix().to_4x4() @ Matrix.Translation(-m0.translation) @ m0
    bpy.context.view_layer.update()

    def posed(bname, at):
        pb = arm.pose.bones[bname]
        return arm.matrix_world @ (pb.head if at == 'head' else pb.tail if at == 'tail' else (pb.head + pb.tail) / 2)
    head_pb = arm.pose.bones['Bone.003']
    head_m = arm.matrix_world @ head_pb.matrix @ head_pb.bone.matrix_local.inverted() @ arm.matrix_world.inverted()
    hip = (posed('Bone_L.002', 'head') + posed('Bone_R.002', 'head')) / 2
    # Hip joints sit just above the seat, a little back from its middle.
    F = seat @ Matrix.Translation((0, -.02, .49)) @ Matrix.Scale(scale, 4) @ Matrix.Translation(-hip)

    me = bpy.data.meshes.new_from_object(sk.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    me.transform(sk.matrix_world)
    me.transform(F)
    me.materials.clear()
    me.materials.append(bone_mat)
    for p in me.polygons:
        p.use_smooth = False
    me.name = name
    ob = bpy.data.objects.new(name, me)
    COL.objects.link(ob)
    ob.parent = parent
    ob['tmuc_role'] = 'growth_figure'

    # Eye and nose sockets: the model's skull is a plain egg, so add them on its front face.
    fy = min(v.y for v in rest_skull)
    yc = sum(v.y for v in rest_skull) / len(rest_skull)
    sock = MB(name + '_Sockets')
    for c, rx, rz in (((.17, fy - .01, 5.33), .1, .085), ((-.17, fy - .01, 5.33), .1, .085), ((0, fy - .01, 5.12), .05, .07)):
        sock.disc(1., socket_mat, F @ head_m @ Matrix.Translation(c) @ Matrix.Rotation(math.pi / 2, 4, 'X')
                  @ Matrix.Diagonal((rx, rz, 1, 1)), n=12)
    sock.build(parent, role='growth_figure')

    anchors = {
        'crown': F @ head_m @ Vector((0, yc, 5.78)),
        'eye': F @ head_m @ Vector((.17, fy - .02, 5.33)),
        'chest': F @ (posed('Bone.001', 'mid') + Vector((0, -.25, 0))),
        'pelvis': F @ posed('Bone', 'head'),
        'shoulders': [F @ posed('Right_A', 'tail'), F @ posed('Left_A', 'tail')],
        'hands': [F @ posed('Right_A.003', 'tail'), F @ posed('Left_A.003', 'tail')],
        'knees': [F @ posed('Bone_L.002', 'tail'), F @ posed('Bone_R.002', 'tail')],
        'forearms': [F @ posed('Right_A.002', 'mid'), F @ posed('Left_A.002', 'mid')],
        'up': (F.to_3x3() @ Vector((0, 0, 1))).normalized(),
    }
    for o in (sk, arm):
        bpy.data.objects.remove(o)
    bpy.data.collections.remove(tmp)
    return ob, anchors


def coral(name, base, normal, size, seed, level, parent, lattice_facing=None, lattice_mat=None, depth=3):
    """One branching coral cluster as its own object."""
    cr = MB(name)
    rr = random.Random(seed)
    coral_into(cr, (0, 0, 0), normal, size, rr, level, seed % len(GROWTH[level]['gradients']), depth)
    if lattice_facing:
        cr.quad((0, 0, 0), size * 2.6, size * 2.6, lattice_facing, lattice_mat, .006, spin=rr.uniform(0, 3))
    return cr.build(parent, loc=base, role='growth_static')


if VARIANT == 'swatch':
    # Side-by-side check of the level-2 and level-3 palettes: pale room on the left, dark room on the right.
    sw = empty('PaletteSwatch')
    fl = MB('Swatch_Floor')
    fl.box((-4, -2, -.1), (0, 3, 0), M['deck'])
    fl.box((0, -2, -.1), (4, 3, 0), mat('MAT_Swatch_Dark', (.035, .04, .05), .6))
    fl.box((-4, 3, 0), (0, 3.1, 3), M['plaster'])
    fl.box((0, 3, 0), (4, 3.1, 3), mat('MAT_Swatch_DarkWall', (.03, .035, .045), .8))
    fl.build(sw)
    for i, (x, y, s, seed) in enumerate([(-2.6, .6, .8, 0), (-1.2, 1.2, .9, 1)]):
        coral('Swatch_L2_%d' % i, (x, y, 0), (0, 0, 1), s, seed, 'empty', sw)
    for i, (x, y, s, seed) in enumerate([(.9, 1.4, .85, 0), (2.0, .3, .75, 1), (3.3, 1.5, .85, 2)]):
        coral('Swatch_L3_%d' % i, (x, y, 0), (0, 0, 1), s, seed, 'inverted', sw, depth=4)
    world = bpy.data.worlds.new('SwatchWorld')
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[1].default_value = .05
    for name, loc, energy, size, colour_ in [('Key_L2', (-2, -1.5, 3.5), 900, 3, (.92, .96, 1.)),
                                            ('Key_L3', (2, -1.5, 3.5), 140, 3, (.55, .9, 1.))]:
        d = bpy.data.lights.new(name, 'AREA')
        d.energy, d.size, d.color = energy, size, colour_
        ob = bpy.data.objects.new(name, d)
        PREVIEW.objects.link(ob)
        ob.location = loc
        ob.rotation_euler = (Vector((loc[0], 1, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cd = bpy.data.cameras.new('SwatchCam')
    cd.lens = 30
    cam = bpy.data.objects.new('SwatchCam', cd)
    PREVIEW.objects.link(cam)
    cam.location = (0, -5.2, 1.5)
    cam.rotation_euler = (Vector((0, 1, .45)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 96
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = 'AgX'
    scene.render.resolution_x, scene.render.resolution_y = 1600, 760
    scene.render.filepath = os.path.join(OUT, 'palette_L2_vs_L3.png')
    bpy.ops.render.render(write_still=True)
    print('SWATCH_COMPLETE')
    sys.exit(0)

# ---------------------------------------------------------------- hierarchy
ROOT_E = empty(ROOT_NAME, size=1.)
G = {n: empty(n, parent=ROOT_E, size=.5) for n in
     ['Architecture', 'Interactables', 'TaskTargets', 'Exit', 'Narrative', 'Props', 'Markers']}

# ---------------------------------------------------------------- architecture
X0, X1, Y0, Y1, H = -7., 7., 0., 24., 6.
WT = .25
PX0, PX1, PY0, PY1, DEPTH, WATER = -3., 4., 4., 20., 1.3, -.15
RAMP_X1, RAMP_RUN = -.6, DEPTH * 8
BANDS = [(0., .3, M['wall_blue']), (.3, 1.5, M['wall_white']), (1.5, H, M['plaster'])]


def wall(mb, along, a0, a1, t0, t1, openings):
    """Wall running along `along` axis ('X' or 'Y') from a0 to a1, thickness t0..t1,
    with rectangular openings (s0, s1, z0, z1). Split into tile/plaster bands."""
    cuts = sorted({a0, a1, *[o[0] for o in openings], *[o[1] for o in openings]})
    for p, q in zip(cuts, cuts[1:]):
        holes = sorted((o[2], o[3]) for o in openings if o[0] <= p and o[1] >= q)
        solid, z = [], 0.
        for h0, h1 in holes:
            if h0 > z:
                solid.append((z, h0))
            z = max(z, h1)
        if z < H:
            solid.append((z, H))
        for s0, s1 in solid:
            for b0, b1, m in BANDS:
                lo_, hi_ = max(s0, b0), min(s1, b1)
                if hi_ - lo_ > 1e-4:
                    if along == 'Y':
                        mb.box((t0, p, lo_), (t1, q, hi_), m)
                    else:
                        mb.box((p, t0, lo_), (q, t1, hi_), m)


ENTRY_DOOR = (-5.6, -4.0, 0., 2.4)
EXIT_DOOR = (-5.4, -4.2, 0., 2.2)
WINDOW = (1., 23., 4.0, 5.4)

if CORRIDOR or ENDING:   # build the corridor or the ending with everything defined so far, then stop
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'corridor.py' if CORRIDOR else 'ending.py'),
              encoding='utf8') as fp:
        exec(fp.read())
    sys.exit(0)

shell = MB('Arch_Shell')
wall(shell, 'Y', Y0 - WT, Y1 + WT, X0 - WT, X0, [])                      # left, furniture side
wall(shell, 'Y', Y0 - WT, Y1 + WT, X1, X1 + WT, [WINDOW])                # right, high windows
wall(shell, 'X', X0, X1, Y0 - WT, Y0, [ENTRY_DOOR])                      # entrance wall
wall(shell, 'X', X0, X1, Y1, Y1 + WT, [EXIT_DOOR])                       # far wall, staff exit
# Deck slabs around the pool opening.
shell.box((X0, Y0, -.3), (PX0, Y1, 0), M['deck'])
shell.box((PX1, Y0, -.3), (X1, Y1, 0), M['deck'])
shell.box((PX0, Y0, -.3), (PX1, PY0, 0), M['deck'])
shell.box((PX0, PY1, -.3), (PX1, Y1, 0), M['deck'])
if INV:
    # The pool has left the floor: its footprint stays as flat mosaic, a tiled shadow of the pool.
    # (White version: a cracked salt flat instead.)
    shell.box((PX0, PY0, -.3), (PX1, PY1, 0), M['saltflat'] if MUTED else M['mosaic'])
shell.build(G['Architecture'], role='static')
# Ceiling is its own object: level 3 opens it for the inverted pool.
ceil = MB('Arch_Ceiling')
if INV:
    c_ = .3
    for lo, hi in [((X0 - WT, Y0 - WT), (PX0 - c_, Y1 + WT)), ((PX1 + c_, Y0 - WT), (X1 + WT, Y1 + WT)),
                   ((PX0 - c_, Y0 - WT), (PX1 + c_, PY0 - c_)), ((PX0 - c_, PY1 + c_), (PX1 + c_, Y1 + WT))]:
        ceil.box((*lo, H), (*hi, H + .2), M['plaster'])
else:
    ceil.box((X0 - WT, Y0 - WT, H), (X1 + WT, Y1 + WT, H + .2), M['plaster'])
ceil.build(G['Architecture'], role='static')

# Level 3 builds the same basin and mirrors it into the ceiling (WZ = world height of the water).
WZ = H - WATER if INV else WATER
basin = MB('Arch_PoolBasin_Inverted' if INV else 'Arch_PoolBasin')
c = .3  # coping width
basin.box((PX0 - c, PY0 - c, -.01), (PX1 + c, PY0, .012), M['coping'])
basin.box((PX0 - c, PY1, -.01), (PX1 + c, PY1 + c, .012), M['coping'])
basin.box((PX0 - c, PY0, -.01), (PX0, PY1, .012), M['coping'])
basin.box((PX1, PY0, -.01), (PX1 + c, PY1, .012), M['coping'])
basin.box((PX0, PY0, -DEPTH - .2), (PX1, PY1, -DEPTH), M['mosaic'])            # floor
basin.box((PX0 - .25, PY0, -DEPTH - .2), (PX0, PY1, -.011), M['mosaic'])        # pool walls
basin.box((PX1, PY0, -DEPTH - .2), (PX1 + .25, PY1, -.011), M['mosaic'])
basin.box((PX0 - .25, PY0 - .25, -DEPTH - .2), (PX1 + .25, PY0, -.011), M['mosaic'])
basin.box((PX0 - .25, PY1, -DEPTH - .2), (PX1 + .25, PY1 + .25, -.011), M['mosaic'])
# Ramp wedge: deck level at Y=4 down to the pool floor, no railing.
ry1 = PY0 + RAMP_RUN
basin.mesh([(PX0, PY0, -DEPTH), (RAMP_X1, PY0, -DEPTH), (RAMP_X1, ry1, -DEPTH), (PX0, ry1, -DEPTH),
            (PX0, PY0, 0), (RAMP_X1, PY0, 0)],
           [(0, 3, 2, 1), (0, 1, 5, 4), (0, 4, 3), (1, 2, 5), (4, 5, 2, 3)], M['mosaic'])
# Lane stripe and end target in the free swimming area.
lx = (RAMP_X1 + PX1) / 2
basin.box((lx - .125, PY0 + 1.5, -DEPTH), (lx + .125, PY1 - 1.5, -DEPTH + .004), M['lane'])
basin.box((lx - .5, PY1 - 1.75, -DEPTH), (lx + .5, PY1 - 1.5, -DEPTH + .004), M['lane'])
basin.box((lx - .125, PY1 - .004, -DEPTH + .3), (lx + .125, PY1, -.4), M['lane'])
basin.box((lx - .5, PY1 - .004, -.65), (lx + .5, PY1, -.4), M['lane'])
# Main drain at the deep end, beside the lane target.
DRAIN = (lx + .9, PY1 - 1.2)
basin.box((DRAIN[0] - .22, DRAIN[1] - .22, -DEPTH), (DRAIN[0] + .22, DRAIN[1] + .22, -DEPTH + .006), M['metal'])
for i in range(7):
    gx = DRAIN[0] - .18 + i * .06
    basin.box((gx - .008, DRAIN[1] - .18, -DEPTH + .006), (gx + .008, DRAIN[1] + .18, -DEPTH + .008), M['black'])


# Detail pass: what a real pool has. Built into the basin, so level 2's dry pool and level 3's
# ceiling pool get them too.
def ladder_into(mb, edge, out, side):
    """Stainless pool ladder: two handrails curving over the coping and down the wall, three treads.
    `edge` = point on the pool edge, `out` = unit vector onto the deck, `side` = along the edge."""
    E, n, t = Vector((*edge, 0)), Vector((*out, 0)), Vector((*side, 0))
    prof = [(.42, 0), (.42, .65), (.38, .82), (.26, .92), (.1, .92), (-.02, .82), (-.1, .6), (-.12, .3), (-.12, -1.05)]
    for lat in (-.25, .25):
        pts = [E + n * d + t * lat + Vector((0, 0, z)) for d, z in prof]
        for p, q in zip(pts, pts[1:]):
            mb.cylinder(.021, (q - p).length, M['metal'],
                        Matrix.Translation(p) @ (q - p).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4(), n=8)
        mb.cylinder(.045, .012, M['metal'], Matrix.Translation(pts[0]), n=12)              # deck flange
    for z in (-.3, -.6, -.9):                                                              # treads
        c = E + n * -.13 + Vector((0, 0, z))
        lo, hi = c - t * .25 - n * .07 - Vector((0, 0, .015)), c + t * .25 + n * .07
        mb.box(tuple(Vector(map(min, lo, hi))), tuple(Vector(map(max, lo, hi))), M['metal'])


ladder_into(basin, (2.9, PY1), (0, 1), (1, 0))          # deep end
ladder_into(basin, (PX1, 16.5), (1, 0), (0, 1))         # window side
# Overflow gutter grating along both long sides and the deep end (texture repeats every 0.5 m).
for cx_, length, spin, along in (((PX0 - .11, (PY0 + PY1) / 2), PY1 - PY0, math.pi / 2, True),
                                 ((PX1 + .11, (PY0 + PY1) / 2), PY1 - PY0, math.pi / 2, True),
                                 (((PX0 + PX1) / 2, PY1 + .11), PX1 - PX0, 0., False)):
    basin.quad((*cx_, .0125), length, .18, '+Z', M['gutter'], .001, spin=spin, uv=(length / .5, 1))
# Depth markings and no-diving signs set into the coping, readable from the deck.


def depth_mark(c, cell, spin):
    U, V = Vector((math.cos(spin), math.sin(spin), 0)), Vector((-math.sin(spin), math.cos(spin), 0))
    p = Vector((*c, .0135))
    v = [p - U * .12 - V * .12, p + U * .12 - V * .12, p + U * .12 + V * .12, p - U * .12 + V * .12]
    u0 = cell / 4
    basin.mesh(v, [(0, 1, 2, 3)], M['depth'], uvs=[(u0, 0), (u0 + .25, 0), (u0 + .25, 1), (u0, 1)])


for y in (6., 11., 16.):
    depth_mark((PX1 + .45, y), 0, math.pi / 2)            # 1.3 M on the window side
for y in (9., 18.):
    depth_mark((PX0 - .45, y), 1 if y < 14 else 0, -math.pi / 2)
for x in (.5, 2.6):
    depth_mark((x, PY0 - .15), 2, 0.)                      # NO DIVING at the shallow end
depth_mark((-1.8, PY0 - .15), 3, 0.)                       # 0.6 M at the top of the ramp
for x in (.0, 3.4):
    depth_mark((x, PY1 + .45), 0, math.pi)
if INV:
    # Underwater lamps in the pool walls: the main light of level 3, shining down into the room.
    for y in (8., 12., 16.):
        basin.box((PX1 - .02, y - .16, -.85), (PX1, y + .16, -.55), M['pool_lamp'])
    for y in (16.5, 18.5):
        basin.box((PX0, y - .16, -.85), (PX0 + .02, y + .16, -.55), M['pool_lamp'])
    for x in (.2, 2.9):
        basin.box((x - .16, PY1 - .02, -.85), (x + .16, PY1, -.55), M['pool_lamp'])
    basin.flip(H)
basin.build(G['Architecture'], role='static', bevel=.008)

# Window frames, glass and ceiling light panels.
frames = MB('Arch_WindowFrames')
wy0, wy1, wz0, wz1 = WINDOW
for y in [wy0 + i * 2 for i in range(12)]:
    frames.box((X1 - .02, y - .05 if y > wy0 else y, wz0), (X1 + .1, y + .05 if y < wy1 else y, wz1), M['frame'])
frames.box((X1 - .02, wy0, wz0), (X1 + .1, wy1, wz0 + .06), M['frame'])
frames.box((X1 - .02, wy0, wz1 - .06), (X1 + .1, wy1, wz1), M['frame'])
frames.box((X1 - .18, wy0, wz0 - .04), (X1, wy1, wz0), M['metal'])  # sill
frames.build(G['Architecture'], role='static')
glass = MB('Arch_WindowGlass')
glass.box((X1 + .05, wy0, wz0), (X1 + .06, wy1, wz1), M['glass'])
glass_ob = glass.build(G['Architecture'], role='static_transparent')

# What you see through the high windows: three layers of silhouette cards (trees and rooftops; bare,
# forking trees; coral), with parallax a skybox can't give. Only visible through the windows.
LVL = 3 if INV else 2 if EMPTY else 1
sil_m = mat('MAT_WindowSilhouettes_L%d' % LVL, tex='T_WindowSilhouettes_L%d.png' % LVL, rough=1., alpha=.99,
            emit_tex=LVL == 3, strength=.4)
sil = MB('Exterior_Silhouettes')
for dx, hgt, off in ((4., 11., 0.), (9., 14., .37), (16., 19., .71)):
    x, ya, yb = X1 + WT + dx, -8., 32.
    rep = (yb - ya) / (2 * hgt)                                    # the strip is 2:1, so it repeats every 2*h
    sil.mesh([(x, yb, -.5), (x, ya, -.5), (x, ya, hgt), (x, yb, hgt)], [(0, 1, 2, 3)], sil_m,
             uvs=[(off, 0), (off + rep, 0), (off + rep, 1), (off, 1)])
sil.build(G['Architecture'], role='exterior_cards')

if not INV:   # level 3: the ceiling lights are gone; light comes from the pool overhead
    panels = MB('Arch_CeilingLightPanels')
    for x in (-3.5, 3.5):
        for y in (5., 12., 19.):
            dead = EMPTY and (x, y) == (3.5, 19.)          # level 2: one panel has died
            panels.box((x - .6, y - .3, H - .03), (x + .6, y + .3, H), M['panel_dead' if dead else 'ceiling_panel'])
    panels.build(G['Architecture'], role='static_emissive')

# Water surface; skips the dry top of the ramp (ramp crosses water level at Y=5.2).
# Level 2 keeps the same plane as an invisible "memory water" layer: head below it -> muffled audio.
wet_y = PY0 + (-WATER) * 8
water = MB('MemoryWater_Plane' if EMPTY else 'Water_Surface_Inverted' if INV else 'Water_Surface')
water.mesh([(RAMP_X1, PY0, WATER), (PX1, PY0, WATER), (PX1, PY1, WATER), (RAMP_X1, PY1, WATER),
            (PX0, wet_y, WATER), (RAMP_X1, wet_y, WATER), (PX0, PY1, WATER)],
           [(0, 1, 2, 3), (4, 5, 3, 6)], M['trigger' if EMPTY else 'water_inv' if INV else 'water'])
if INV:
    water.flip(H)   # surface now faces down into the room
water_ob = water.build(G['Architecture'], role='trigger_memory_water' if EMPTY else 'water_inverted' if INV else 'water')

# Entrance double door (closed, decorative).
ed = MB('Door_Entrance')
x0, x1, _, zt = ENTRY_DOOR
ed.box((x0 - .08, -.06, 0), (x0, .02, zt + .08), M['door'])
ed.box((x1, -.06, 0), (x1 + .08, .02, zt + .08), M['door'])
ed.box((x0, -.06, zt), (x1, .02, zt + .08), M['door'])
for a, b in ((x0, (x0 + x1) / 2 - .005), ((x0 + x1) / 2 + .005, x1)):
    ed.box((a, -.2, 0), (b, -.15, zt), M['door'])
    ed.box((a + .2, -.151, 1.3), (b - .2, -.149, 2.0), M['frosted'])
    hx = b - .1 if a == x0 else a + .1
    ed.box((hx - .015, -.15, .95), (hx + .015, -.1, 1.15), M['metal'])
ed.build(G['Architecture'], role='static', bevel=.006)

# ---------------------------------------------------------------- exit (independent parts)
ex0, ex1, _, ezt = EXIT_DOOR
exc = (ex0 + ex1) / 2
fr = MB('Exit_DoorFrame')
fr.box((ex0 - .08, Y1 - .04, 0), (ex0, Y1 + .02, ezt + .08), M['metal'])
fr.box((ex1, Y1 - .04, 0), (ex1 + .08, Y1 + .02, ezt + .08), M['metal'])
fr.box((ex0, Y1 - .04, ezt), (ex1, Y1 + .02, ezt + .08), M['metal'])
fr.build(G['Exit'], role='static', bevel=.006)
# Door pivot = hinge on the ex0 side; it swings out into the corridor (+Y).
door = MB('Exit_Door')
w = ex1 - ex0
door.box((0, .02, 0), (w, .07, ezt), M['door'])
door.box((w - .15, -.03, .95), (w - .1, .02, 1.05), M['metal'])          # push plate side handle
door.box((.25, .019, 1.35), (w - .25, .071, 1.75), M['frosted'])         # small window
door.build(G['Exit'], loc=(ex0, Y1, 0), role='door_hinge_Z')

plate = MB('Exit_LightPanel')
plate.box((exc - .72, Y1 - .03, 2.42), (exc + .72, Y1, 2.78), M['metal'])
plate.build(G['Exit'], role='static')
for i in range(4):
    lamp = MB('Exit_Light_%d' % (i + 1))
    lamp.sphere(.085, M['lamp_off'], scale=(1, .55, 1))
    lamp.build(G['Exit'], loc=(exc - .51 + i * .34, Y1 - .035, 2.6), role='indicator_light_%d' % (i + 1))
sign = MB('Exit_Sign')
sign.box((exc - .45, Y1 - .06, 2.86), (exc + .45, Y1, 3.16), M['metal'])
sign.quad((exc, Y1 - .06, 3.01), .9, .3, '-Y', M['sign_exit'], offset=.002)
sign.build(G['Exit'], role='static')
trig = MB('Exit_Trigger')
trig.box((ex0, Y1 + .1, 0), (ex1, Y1 + 1.1, 2.2), M['trigger'])
trig.build(G['Exit'], role='trigger_exit')
empty('Corridor_Anchor', (exc, Y1 + WT, 0), G['Exit'], 'corridor_attach_point', .6)

# ---------------------------------------------------------------- narrative surfaces
nb = MB('Banner_Opening')
bx, bz = (PX0 + PX1) / 2, 3.7
# Banner as a grid so level 2 can let it slip off its left hook and sag.
NU, NV = 24, 4
sag = math.radians(13) if EMPTY else 0.
pvx, pvz = bx + 2.5, bz + .45
bv, buv = [], []
for j in range(NV + 1):
    for i in range(NU + 1):
        u, v = i / NU, j / NV
        dx, dz = 5. * u - 5., .9 * v - .9
        x = pvx + dx * math.cos(sag) - dz * math.sin(sag)
        z = pvz + dx * math.sin(sag) + dz * math.cos(sag)
        y = Y1 - .02
        if EMPTY:
            z -= .14 * math.sin(math.pi * u) * (1 - .3 * v)
            y -= .09 * (1 - u) + .015 * math.sin(u * 19)
        bv.append((x, y, z))
        buv.append((u, v))
bf = [(j * (NU + 1) + i, j * (NU + 1) + i + 1, (j + 1) * (NU + 1) + i + 1, (j + 1) * (NU + 1) + i)
      for j in range(NV) for i in range(NU)]
if INV:
    # Level 3: torn in two. The right half hangs almost straight down from its hook, the left half
    # lies crumpled on the floor below. Each half keeps its own side of the texture.
    for half, (u0, u1) in enumerate(((.5, 1.), (0., .5))):
        hv, huv = [], []
        for j in range(NV + 1):
            for i in range(NU // 2 + 1):
                u, v = u0 + (u1 - u0) * i / (NU // 2), j / NV
                if half == 0:
                    dx, dz = 5. * u - 5., .9 * v - .9
                    a = math.radians(74)
                    hv.append((pvx + dx * math.cos(a) - dz * math.sin(a),
                               Y1 - .03 - .05 * math.sin(u * 23), pvz + dx * math.sin(a) + dz * math.cos(a)))
                else:
                    hv.append((bx - 2.6 + 5. * u, Y1 - 1.25 + .9 * v + .04 * math.sin(u * 31),
                               .012 + .035 * max(0, math.sin(u * 37 + v * 3))))
                huv.append((u, v))
        hf = [(j * (NU // 2 + 1) + i, j * (NU // 2 + 1) + i + 1, (j + 1) * (NU // 2 + 1) + i + 1, (j + 1) * (NU // 2 + 1) + i)
              for j in range(NV) for i in range(NU // 2)]
        nb.mesh(hv, hf, M['banner'], uvs=huv)
else:
    nb.mesh(bv, bf, M['banner'], uvs=buv)
for sx in (bx - 2.5, bx + 2.5):
    nb.box((sx - .02, Y1 - .03, bz + .4), (sx + .02, Y1, bz + .48), M['metal'])
nb.build(G['Narrative'], role='banner')

ps = MB('Poster_Rules')
ps.box((X0, 5.2, 1.08), (X0 + .015, 5.84, 1.98), M['metal'])
ps.quad((X0 + .015, 5.52, 1.53), .6, .85, '+X', M['poster'], offset=.002)
ps.build(G['Narrative'], role='poster_swappable')

ro = MB('Roster_Board')
ro.box((X0, 21.85, 1.22), (X0 + .02, 22.51, 1.72), M['plastic_dark'])
ro.quad((X0 + .02, 22.18, 1.47), .6, .45, '+X', M['roster'], offset=.002)
if INV:   # the swim pass is back, legible now, pinned over the corner of the roster: X. Chen
    ro.quad((X0 + .02, 22.47, 1.66), .15, .1, '+X', M['swimpass_clear'], offset=.004, spin=-.12)
ro.build(G['Narrative'], role='poster_swappable')

# CRT on a wall bracket by the entrance, angled toward the entering player.
crt = MB('CRT_TV')
crt.box((-.25, -.22, -.21), (.25, .22, .21), M['plastic_dark'])
crt.box((-.22, -.24, -.18), (.22, -.22, .18), M['black'])
crt.box((-.04, .22, -.04), (.04, .5, .04), M['metal'])
crt_ob = crt.build(G['Narrative'], loc=(X0 + .5, 1.8, 2.0), rot=(0, 0, math.radians(72)), role='static')
scr = MB('CRT_Screen')
scr.quad((0, -.241, 0), .4, .3, '-Y', M['crt'])
scr.build(crt_ob, role='video_screen')

ck = MB('Clock_Body')
ck.cylinder(.3, .05, M['metal'], T((0, 0, 0), rx=math.pi / 2), n=48)
ck.disc(.28, M['clock'], T((0, -.051, 0), rx=math.pi / 2))
clock = ck.build(G['Narrative'], loc=(5.0, Y1, 3.1), role='static')
for nm, L, wdt, ang in (('Clock_HourHand', .15, .022, 21 * 30 + 50 * .5), ('Clock_MinuteHand', .23, .014, 50 * 6)):
    hand = MB(nm)
    hand.box((-wdt / 2, -.01, -.03), (wdt / 2, 0, L), M['black'])
    # Rotation about local Y (wall normal); 21:50 = ten minutes to closing.
    hand.build(clock, loc=(0, -.06, 0), rot=(0, math.radians(ang), 0), role='clock_hand')

fm = MB('FloorMark_Return')
# Level 3: painted directly under the overhead return zone, telling the player to let go.
fm.quad((1.2, 5.6, .002) if INV else (1.2, 3.0, .002), 1.6, .8, '+Z', M['floor_mark'])
fm.build(G['Narrative'], role='decal')

for i, (x, y, a) in enumerate([(-4.4, 2.6, 15), (5.4, 9.5, -40), (-1.6, 21.6, 70)]):
    f = MB('Flyer_%02d' % (i + 1))
    f.quad((0, 0, .003), .21, .297, '+Z', M['flyer'])
    f.build(G['Narrative'], loc=(x, y, 0), rot=(0, 0, math.radians(a)), role='decor')

for i, y in enumerate((6.5, 18.)):
    sp = MB('PA_Speaker_%d' % (i + 1))
    sp.box((0, -.18, -.12), (.18, .18, .12), M['plastic_dark'])
    sp.quad((.181, 0, 0), .32, .2, '+X', M['grille'])
    sp.build(G['Narrative'], loc=(X0, y, 4.3), rot=(0, math.radians(-12), 0), role='static')
    empty('Audio_PA_%d' % (i + 1), (X0 + .3, y, 4.2), G['Markers'], 'audio_source_pa')

# ---------------------------------------------------------------- task targets
# Kickboard cabinet against the left wall, open toward +X. 8 upright slots, 6 pre-filled, 2 sockets.
CAB_Y0, CAB_Y1, CAB_D, CAB_H = 7.4, 8.8, .5, 1.75
cab = MB('Cabinet_Kickboard')
cm = M['cabinet']
cab.box((0, CAB_Y0, 0), (.03, CAB_Y1, CAB_H), cm)                       # back
cab.box((0, CAB_Y0, 0), (CAB_D, CAB_Y0 + .03, CAB_H), cm)               # sides
cab.box((0, CAB_Y1 - .03, 0), (CAB_D, CAB_Y1, CAB_H), cm)
cab.box((0, CAB_Y0, CAB_H - .03), (CAB_D, CAB_Y1, CAB_H), cm)          # top
for z in (.06, .74, 1.24):                                               # base + shelves
    cab.box((0, CAB_Y0, z - .03), (CAB_D, CAB_Y1, z), cm)
cab.box((0, CAB_Y0, 0), (CAB_D, CAB_Y1, .03), cm)
slot_w = (CAB_Y1 - CAB_Y0 - .06) / 8
slot_centres = [CAB_Y0 + .03 + slot_w * (i + .5) for i in range(8)]
for i in range(1, 8):
    yd = CAB_Y0 + .03 + slot_w * i
    cab.box((.03, yd - .006, .06), (CAB_D - .05, yd + .006, .52), cm)      # slot dividers
SOCKETS = {3: 'A', 6: 'B'}
deco = [M['kb_blue'], M['kb_mint'], M['kb_yellow'], M['kb_blue'], M['kb_mint'], M['kb_yellow']]
k = 0
for i, yc in enumerate(slot_centres):
    if i in SOCKETS:
        cab.box((.06, yc - slot_w / 2 + .012, .061), (CAB_D - .02, yc + slot_w / 2 - .012, .066), M['tape_blue'])
        cab.box((CAB_D - .02, yc - slot_w / 2 + .012, .06), (CAB_D - .005, yc + slot_w / 2 - .012, .52), M['tape_blue'])
    else:
        cab.box((.07, yc - .0175, .06), (.37, yc + .0175, .54), deco[k])    # upright stored boards
        k += 1
for z0, rows in ((.74, 3), (1.24, 3)):                                   # folded towels on shelves
    for j in range(rows):
        y = CAB_Y0 + .2 + j * .42
        for s in range(3):
            tm = M['towel_white'] if (j + s) % 2 else M['towel_blue']
            cab.box((.08, y, z0 + s * .07), (.42, y + .32, z0 + s * .07 + .065), tm)
cab.quad((CAB_D + .001, (CAB_Y0 + CAB_Y1) / 2, CAB_H - .1), .7, .16, '+X', M['sign_kb'])
cab_ob = cab.build(G['TaskTargets'], loc=(X0, 0, 0), role='kickboard_cabinet', bevel=.005)
for i, tag in SOCKETS.items():
    # Socket attach pose: board upright in the slot, long edge vertical.
    empty('Socket_Kickboard_' + tag, (.22, slot_centres[i], .3), cab_ob, 'xr_socket_kickboard', .2)

# Return zone: a 2 x 2 m lane-rope square floating near the entrance-end edge.
RZ = (.2, 2.2, PY0 + .6, PY0 + 2.6)
rope = MB('ReturnZone_LaneRope')
corners = [(RZ[0], RZ[2]), (RZ[1], RZ[2]), (RZ[1], RZ[3]), (RZ[0], RZ[3])]
n = 0
for (ax, ay), (bx_, by) in zip(corners, corners[1:] + corners[:1]):
    L = math.hypot(bx_ - ax, by - ay)
    steps = int(L / .12)
    ang = math.atan2(by - ay, bx_ - ax)
    for s in range(steps):
        t = (s + .5) / steps
        m = M['rope_blue'] if (n // 3) % 2 == 0 else M['rope_white']
        rope.sphere(.05, m, T((ax + (bx_ - ax) * t, ay + (by - ay) * t, WATER + .02), rz=ang), nu=10, nv=6, scale=(1.25, 1, 1))
        n += 1
for (ax, ay) in corners:
    rope.cylinder(.09, .16, M['rope_blue'], T((ax, ay, WATER - .06)), n=16)
if INV:
    rope.flip(H)   # floats on the underside of the inverted water
rz_ob = rope.build(G['TaskTargets'], role='return_zone_visual')
rt = MB('ReturnZone_Trigger')
rt.box((RZ[0] + .1, RZ[2] + .1, WATER - .5), (RZ[1] - .1, RZ[3] - .1, WATER + .6), M['trigger'])
if INV:
    rt.flip(H)
rt.build(G['TaskTargets'], role='trigger_return_zone')
empty('ReturnZone_Centre', ((RZ[0] + RZ[1]) / 2, (RZ[2] + RZ[3]) / 2, WZ), G['TaskTargets'], 'return_zone_centre')

# Lost-and-found crate near the entrance (open top).
lf = MB('LostFound_Box')
bw, bd, bh = .6, .45, .4
lf.box((-.35, -.35, 0), (.35, .35, .45), M['metal'])                  # small stand
lf.box((-bd / 2, -bw / 2, .45), (bd / 2, bw / 2, .47), M['crate'])
for (lo, hi) in [((-bd / 2, -bw / 2, .45), (-bd / 2 + .02, bw / 2, .45 + bh)),
                 ((bd / 2 - .02, -bw / 2, .45), (bd / 2, bw / 2, .45 + bh)),
                 ((-bd / 2, -bw / 2, .45), (bd / 2, -bw / 2 + .02, .45 + bh)),
                 ((-bd / 2, bw / 2 - .02, .45), (bd / 2, bw / 2, .45 + bh))]:
    lf.box(lo, hi, M['crate'])
lf.quad((bd / 2 + .001, 0, .45 + bh / 2), .5, .18, '+X', M['sign_lost'])
lf_ob = lf.build(G['TaskTargets'], loc=(X0 + .45, 3.0, 0), role='lost_and_found_box')
lt = MB('LostFound_Trigger')
lt.box((-bd / 2 + .03, -bw / 2 + .03, .48), (bd / 2 - .03, bw / 2 - .03, .45 + bh + .1), M['trigger'])
lt.build(lf_ob, role='trigger_lost_and_found')

# ---------------------------------------------------------------- interactables (pivot at centre)
def kickboard(name, mtl):
    kb = MB(name)
    faces = kb.box((-.24, -.15, -.0175), (.24, .15, .0175), mtl)
    ob_bm = kb.bm
    edges = list({e for f in faces for e in f.edges})
    bmesh.ops.bevel(ob_bm, geom=edges, offset=.012, segments=3, affect='EDGES', profile=.5)
    for f in ob_bm.faces:
        f.smooth = True
    return kb


# Level 1: everything near the edge. Level 2: ring and ball hover at the remembered water level
# over the middle of the pool (>2 m from any edge, chest height from the pool floor); board A lies
# on the pool floor, so the player must walk down the ramp.
POSE = {
    'normal': {'Item_Kickboard_A': ((-5.3, 11.0, .0175), 28), 'Item_Kickboard_B': ((1.6, 21.4, .0175), -62),
               'Item_SwimRing': ((3.25, 12.4, WATER + .03), 0), 'Item_FloatBall': ((3.35, 16.6, WATER + .2), 0),
               'Prop_RubberDuck': ((2.4, 9.3, WATER + .03), 200)},
    'empty': {'Item_Kickboard_A': ((2.6, 15.2, -DEPTH + .0175), 113), 'Item_Kickboard_B': ((1.6, 21.4, .0175), -62),
              'Item_SwimRing': ((.9, 11.8, WATER + .03), 0), 'Item_FloatBall': ((2.0, 16.4, WATER + .2), 0),
              'Prop_RubberDuck': ((2.6, 8.4, WATER + .03), 160)},
    # Level 3: ring, ball and board A hang tangled in filaments at hand height; once pulled free
    # the ring and ball fall upward. The duck floats upside down on the inverted water.
    'inverted': {'Item_Kickboard_A': ((-2.3, 13.2, 1.45), (78, 0, 20)), 'Item_Kickboard_B': ((1.6, 21.4, .0175), -62),
                 'Item_SwimRing': ((3.0, 12.4, 1.55), (62, 0, 30)), 'Item_FloatBall': ((2.0, 16.4, 1.65), 0),
                 'Prop_RubberDuck': ((2.6, 8.4, WZ - .03), (180, 0, 160))},
}[VARIANT]


def place(name):
    loc, r = POSE[name]
    if isinstance(r, tuple):
        return dict(loc=loc, rot=tuple(math.radians(a) for a in r))
    return dict(loc=loc, rot=(math.radians(4) if 'Ring' in name else 0, 0, math.radians(r)))


ITEMS = {}
ITEMS['Item_Kickboard_A'] = kickboard('Item_Kickboard_A', M['kb_blue']).build(
    G['Interactables'], role='grab_kickboard', **place('Item_Kickboard_A'))
ITEMS['Item_Kickboard_B'] = kickboard('Item_Kickboard_B', M['kb_mint']).build(
    G['Interactables'], role='grab_kickboard', **place('Item_Kickboard_B'))
ring = MB('Item_SwimRing')
ring.torus(.36, .11, None, nu=48, nv=16, mats=[M['ring_blue'], M['ring_white']], stripe=6)   # held close in VR: rounder
UP = '_gravity_up' if INV else ''   # level 3: Unity flips gravity for these two only
ITEMS['Item_SwimRing'] = ring.build(G['Interactables'], role='grab_return_zone' + UP, **place('Item_SwimRing'))
ball = MB('Item_FloatBall')
ball.sphere(.3, M['silver'], nu=40, nv=20)
ITEMS['Item_FloatBall'] = ball.build(G['Interactables'], role='grab_return_zone' + UP, **place('Item_FloatBall'))

if EMPTY:
    # Level-2 lost item: the 1999 swim pass, at the deepest point beside the drain.
    sp_ = MB('Lost_SwimPass_1999')
    sp_.box((-.06, -.04, -.0015), (.06, .04, .0015), M['crate'])
    sp_.quad((0, 0, .0015), .12, .08, '+Z', M['swimpass'], offset=.0003)
    sp_.torus(.035, .003, M['lanyard'], T((0, .075, 0)), nu=16, nv=6)
    ITEMS['Lost_SwimPass_1999'] = sp_.build(G['Interactables'], loc=(DRAIN[0] - .55, DRAIN[1] - .15, -DEPTH + .0035),
                                            rot=(0, 0, math.radians(-24)), role='grab_lost_item')

# Child's goggles: the level-1 lost item, resting on chair 2.
gg = MB('Lost_Goggles_Child') if VARIANT == 'normal' else None
# Built lying flat, lenses up, strap looping behind (+Y).
if gg:
    for sx in (-.045, .045):
        gg.torus(.026, .007, M['goggle_pink'], T((sx, 0, 0)), nu=20, nv=8)
        gg.disc(.022, M['goggle_lens'], T((sx, 0, .002)), n=20)
    gg.box((-.02, -.004, -.004), (.02, .004, .004), M['goggle_pink'])
    strap = [(math.cos(a) * .075, math.sin(a) * .09, 0) for a in [math.pi * i / 12 for i in range(13)]]
    for p, q in zip(strap, strap[1:]):
        mid = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2, 0)
        L = math.dist(p, q)
        gg.box((-L / 2 - .002, -.003, -.006), (L / 2 + .002, .003, .006), M['goggle_pink'],
               T(mid, rz=math.atan2(q[1] - p[1], q[0] - p[0])))
    ITEMS['Lost_Goggles_Child'] = gg.build(G['Interactables'], role='grab_lost_item')

# ---------------------------------------------------------------- props
def chair(name, mtl):
    ch = MB(name)
    profile = [(-.30, .45), (-.20, .42), (0, .41), (.15, .44), (.24, .54), (.28, .72), (.29, .88), (.27, .98)]
    nx = 10
    verts, faces = [], []
    for j, (y, z) in enumerate(profile):
        width = .25 * (1 - .12 * j / (len(profile) - 1))
        for i in range(nx + 1):
            u = i / nx * 2 - 1
            verts.append((u * width, y, z + .05 * u * u))
    for j in range(len(profile) - 1):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces.append((a, a + nx + 1, a + nx + 2, a + 1))
    fs = ch.mesh(verts, faces, mtl, smooth=True)
    bmesh.ops.solidify(ch.bm, geom=fs, thickness=.035)
    def seat_z(y, x):        # height of the shell's top surface above (x, y), from the profile
        for (y0, z0), (y1, z1) in zip(profile, profile[1:]):
            if y0 <= y <= y1:
                return z0 + (z1 - z0) * (y - y0) / (y1 - y0) + .05 * (x / .25) ** 2
        return profile[0][1]
    for x in (-.2, .2):
        for y in (-.2, .17):
            # Feet splay out, tops lean in under the shell and run up into it.
            base = Vector((x * 1.1, y * 1.1, 0))
            top = Vector((x * .9, y * .9, 0))
            top.z = seat_z(top.y, top.x) - .005
            d = top - base
            ch.cylinder(.022, d.length, mtl, Matrix.Translation(base) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4(), n=10)
    return ch


chairs = [(11.6, chair('Chair_01', M['chair_blue']), 8), (13.4, chair('Chair_02', M['chair_grey']), -6),
          (16.2, chair('Chair_03', M['chair_blue']), 14)]
for y, ch, tw in chairs:
    # Profile faces -Y; +90 deg turns the chair toward the pool (+X).
    ob = ch.build(G['Props'], loc=(X0 + .55, y, 0), rot=(0, 0, math.radians(90 + tw)), role='decor')   # no subsurf: it pinched the legs
    if ch.name == 'Chair_02':
        CHAIR2 = Matrix.Translation((X0 + .55, y, 0)) @ Matrix.Rotation(math.radians(90 + tw), 4, 'Z')
    if ch.name == 'Chair_02' and 'Lost_Goggles_Child' in ITEMS:
        g = ITEMS['Lost_Goggles_Child']
        g.location = (X0 + .58, y + .03, .47)
        g.rotation_euler = (0, 0, math.radians(110))

if INV:
    # Level-3 lost item: a child's slippers, set neatly in front of chair 2 where the figure sits.
    sl = MB('Lost_Slippers_Child')
    for sx in (-.06, .06):
        sl.box((sx - .035, -.09, 0), (sx + .035, .09, .018), M['slipper'])                 # sole
        sl.torus(.032, .009, M['slipper'], T((sx, -.03, .02), rx=math.pi / 2, s=1.), nu=12, nv=6)  # strap
    sm = CHAIR2 @ Matrix.Translation((0, -.52, 0))
    ITEMS['Lost_Slippers_Child'] = sl.build(G['Interactables'], loc=sm.translation,
                                            rot=sm.to_euler(), role='grab_lost_item')

duck = MB('Prop_RubberDuck')
duck.sphere(.075, M['duck'], scale=(1.25, .95, .8))
duck.sphere(.05, M['duck'], T((.06, 0, .085)))
duck.sphere(.025, M['beak'], T((.11, 0, .08)), scale=(1.3, 1, .5))
duck.sphere(.008, M['black'], T((.085, .03, .1)))
duck.sphere(.008, M['black'], T((.085, -.03, .1)))
duck.build(G['Props'], role='decor_float', **place('Prop_RubberDuck'))


def strut(mb, p, q, r, m, n=8):
    p, q = Vector(p), Vector(q)
    M4 = Matrix.Translation(p) @ (q - p).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    mb.cylinder(r, (q - p).length, m, M4, n=n)


# Lifeguard chair on the window-side deck, facing the pool: a tall landmark in every level,
# clean in level 1, crusted at the base in level 2, swallowed in level 3.
LG = (5.7, 13.0)
lg = MB('Prop_LifeguardChair')
lgm = M['lifeguard']
for sx in (-1, 1):
    for sy in (-1, 1):
        strut(lg, (LG[0] + sx * .45, LG[1] + sy * .45, 0), (LG[0] + sx * .3, LG[1] + sy * .3, 1.55), .03, lgm)
lg.box((LG[0] - .32, LG[1] - .32, 1.55), (LG[0] + .32, LG[1] + .32, 1.6), lgm)          # seat
lg.box((LG[0] + .27, LG[1] - .27, 1.6), (LG[0] + .32, LG[1] + .27, 2.15), lgm)          # back
for sy in (-.3, .3):                                                                        # armrests
    lg.box((LG[0] - .28, LG[1] + sy - .02, 1.84), (LG[0] + .3, LG[1] + sy + .02, 1.87), lgm)
    strut(lg, (LG[0] - .26, LG[1] + sy, 1.6), (LG[0] - .26, LG[1] + sy, 1.84), .015, lgm, 6)
lg.box((LG[0] - .58, LG[1] - .32, .95), (LG[0] - .44, LG[1] + .32, .98), lgm)            # footrest
for z in (.35, .7, 1.05, 1.38):                                                            # ladder at the back
    strut(lg, (LG[0] + .45 - z * .1, LG[1] - .42 + z * .1, z), (LG[0] + .45 - z * .1, LG[1] + .42 - z * .1, z), .018, lgm, 6)
lg.build(G['Props'], role='decor')

# ---------------------------------------------------------------- detail pass: fixtures and wear
fx = MB('Arch_Fixtures')
# Starting blocks at the deep end, sloping towards the water, with a grab bar.
for bx_ in (.0, lx):
    y0_ = PY1 + .32
    fx.box((bx_ - .25, y0_, 0), (bx_ + .25, y0_ + .55, .62), M['white'])
    fx.mesh([(bx_ - .27, y0_ - .02, .66), (bx_ + .27, y0_ - .02, .66), (bx_ + .27, y0_ + .57, .74), (bx_ - .27, y0_ + .57, .74),
             (bx_ - .27, y0_ - .02, .62), (bx_ + .27, y0_ - .02, .62), (bx_ + .27, y0_ + .57, .62), (bx_ - .27, y0_ + .57, .62)],
            [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], M['deck'])
    strut(fx, (bx_ - .2, y0_ - .06, .5), (bx_ + .2, y0_ - .06, .5), .016, M['metal'], 8)
    for sx in (-.2, .2):
        strut(fx, (bx_ + sx, y0_, .5), (bx_ + sx, y0_ - .06, .5), .014, M['metal'], 6)
# Lifebuoy on the window wall, rescue reach pole on brackets, hose reel by the deep end.
fx.torus(.3, .06, None, T((X1 - .08, 11.6, 1.6), ry=math.pi / 2), nu=24, nv=8, mats=[M['red'], M['white']], stripe=3)
fx.box((X1 - .05, 11.55, 1.88), (X1, 11.65, 1.98), M['metal'])
strut(fx, (X1 - .1, 6.2, 1.2), (X1 - .1, 10.6, 1.2), .018, M['metal'], 8)
strut(fx, (X1 - .1, 10.6, 1.2), (X1 - .1, 10.75, 1.32), .016, M['metal'], 6)              # hook end
for y in (6.6, 10.1):
    fx.box((X1 - .14, y - .02, 1.15), (X1, y + .02, 1.24), M['metal'])
fx.cylinder(.3, .04, M['red'], T((X1 - .2, 21.6, .95), ry=math.pi / 2), n=20)
fx.cylinder(.3, .04, M['red'], T((X1 - .02, 21.6, .95), ry=math.pi / 2), n=20)
fx.cylinder(.16, .18, M['metal'], T((X1 - .2, 21.6, .95), ry=math.pi / 2), n=16)
for k in range(4):
    fx.torus(.19 + k * .022, .02, M['hose'], T((X1 - .11, 21.6, .95), ry=math.pi / 2), nu=20, nv=6)
# First-aid box by the entrance, fire extinguisher on the entrance wall, light switches by the door.
fx.box((X0, 4.2, 1.25), (X0 + .12, 4.62, 1.57), M['white'])
fx.quad((X0 + .121, 4.41, 1.41), .4, .3, '+X', M['firstaid'])
fx.cylinder(.08, .52, M['red'], T((3.6, Y0 + .12, .38)), n=14)
fx.sphere(.08, M['red'], T((3.6, Y0 + .12, .9)), nu=14, nv=6, scale=(1, 1, .5))
fx.cylinder(.025, .08, M['black'], T((3.6, Y0 + .12, .93)), n=8)
fx.box((3.5, Y0, .5), (3.7, Y0 + .04, .58), M['metal'])
fx.quad((3.6, Y0, 1.25), .2, .2, '+Y', M['red'], .003)
for k in range(2):
    fx.box((-3.6 + k * .1, Y0, 1.15), (-3.52 + k * .1, Y0 + .02, 1.27), M['white'])
# Water board under the clock.
fx.box((4.68, Y1 - .02, 1.5), (5.32, Y1, 1.92), M['plastic_dark'])
fx.quad((5.0, Y1 - .02, 1.71), .6, .4, '-Y', M['waterboard'], .002)
# Lane-rope reel on the far deck.
rx_, ry_ = 5.6, 22.6
for sx in (-.45, .45):
    fx.box((rx_ + sx - .03, ry_ - .3, 0), (rx_ + sx + .03, ry_ + .3, .05), M['metal'])
    strut(fx, (rx_ + sx, ry_, .05), (rx_ + sx, ry_, .62), .02, M['metal'], 6)
    fx.cylinder(.32, .02, M['white'], T((rx_ + sx * .92, ry_, .62), ry=math.pi / 2), n=20)
for k in range(10):
    fx.cylinder(.13 + (k % 5) * .025, .08, M['rope_blue'] if k % 2 else M['rope_white'],
                T((rx_ - .4 + k * .08, ry_, .62), ry=math.pi / 2), n=16)
# Slatted bench on the window side.
for k in range(4):
    fx.box((X1 - .48 + k * .1, 18.2, .42), (X1 - .4 + k * .1, 19.9, .45), M['crate'])
for y in (18.35, 19.75):
    fx.box((X1 - .5, y - .03, 0), (X1 - .1, y + .03, .42), M['metal'])
# Caution sign near the shallow end.
for sgn in (-1, 1):                                       # two panels leaning together, each facing outwards
    a = math.radians(14) * sgn
    c = Vector((-1.7, 2.7, .33)) + Vector((0, -sgn * .085, 0))
    U_, V_ = Vector((sgn, 0, 0)), Vector((0, math.sin(a), math.cos(a)))
    fx.mesh([c - U_ * .16 - V_ * .33, c + U_ * .16 - V_ * .33, c + U_ * .16 + V_ * .33, c - U_ * .16 + V_ * .33],
            [(0, 1, 2, 3)], M['wetsign'], uvs=[(0, 0), (1, 0), (1, 1), (0, 1)])
# Ventilation duct along the ceiling, on hangers, with vents; smoke detectors.
strut(fx, (-5.4, Y0 + .5, H - .5), (-5.4, Y1 - .5, H - .5), .28, M['duct'], 16)
for y in range(2, 23, 3):
    strut(fx, (-5.4, y, H - .22), (-5.4, y, H), .008, M['metal'], 5)
    fx.torus(.29, .015, M['metal'], T((-5.4, y, H - .5), rx=math.pi / 2), nu=16, nv=4)
    fx.quad((-5.4, y + 1.5, H - .785), .3, .18, '-Z', M['grille'], .003)
for (x, y) in ((-3.5, 8.5), (3.5, 8.5), (-3.5, 15.5), (3.5, 15.5), (0, 22.5)):
    fx.cylinder(.06, .03, M['white'], T((x, y, H - .03)), n=12)
fx.build(G['Props'], role='static', bevel=.004)

# Wear: grime where walls meet the wet floor, worn walking lines; in level 1 a dirt line at the waterline
# and wet patches by the ladders.
wd_ = MB('Decals_Wear')
for c, f, L in (((X0, Y1 / 2, .14), '+X', Y1), ((X1, Y1 / 2, .14), '-X', Y1),
                (((ENTRY_DOOR[1] + X1) / 2, Y0, .14), '+Y', X1 - ENTRY_DOOR[1]),          # either side of the doors
                (((X0 + ENTRY_DOOR[0]) / 2, Y0, .14), '+Y', ENTRY_DOOR[0] - X0),
                (((EXIT_DOOR[1] + X1) / 2, Y1, .14), '-Y', X1 - EXIT_DOOR[1]),
                (((X0 + EXIT_DOOR[0]) / 2, Y1, .14), '-Y', EXIT_DOOR[0] - X0)):
    wd_.quad(c, L, .28, f, M['grime'], .004, uv=(L / 4, 1))
for (x, y, s, a) in ((-4.8, 2.2, 1.6, .2), (-3.0, 3.4, 1.4, 1.2), (4.6, 12.0, 1.8, .5), (4.6, 17.0, 1.5, 2.),
                     (2.9, 20.9, 1.3, .9), (-5.6, 8.1, 1.2, .3), (1.2, 3.2, 1.5, 2.6), (-4.6, 20.5, 1.4, 1.8)):
    wd_.quad((x, y, .0025), s, s * .8, '+Z', M['wear'], spin=a)
if VARIANT == 'normal':
    for c, f, L in (((PX1, (PY0 + PY1) / 2, -.1), '-X', PY1 - PY0), (((PX0 + PX1) / 2, PY1, -.1), '-Y', PX1 - PX0),
                    (((RAMP_X1 + PX1) / 2, PY0, -.1), '+Y', PX1 - RAMP_X1),
                    ((PX0, (PY0 + .8 + PY1) / 2, -.1), '+X', PY1 - PY0 - .8)):              # (above the ramp)
        wd_.quad(c, L, .1, f, M['grime'], .003, uv=(L / 4, 1))
    for (x, y, s) in ((2.9, PY1 + .9, 1.0), (PX1 + .8, 16.5, 1.1), (-1.7, 2.7, .9), (3.2, PY0 - .6, .8)):
        wd_.quad((x, y, .003), s, s * .7, '+Z', M['wet'], spin=rng.uniform(0, 3))
wd_.build(G['Narrative'], role='decal')

# ---------------------------------------------------------------- markers
mk = G['Markers']
empty('PlayerStart', ((ENTRY_DOOR[0] + ENTRY_DOOR[1]) / 2, 1.2, 0), mk, 'player_spawn', .6, rot=(0, 0, 0))
for name, ob in ITEMS.items():
    empty('Home_' + name, tuple(ob.matrix_world.translation) if ob.parent is None else tuple(ob.location), mk,
          'item_respawn_point', .15)
empty('Audio_Water_Ambience', ((PX0 + PX1) / 2, (PY0 + PY1) / 2, 0), mk, 'audio_source_ambience', .5)
nav = MB('Nav_TeleportArea_Deck')
gap = .45  # keep teleport targets off the pool edge
for lo, hi in [((X0 + .2, Y0 + .2), (PX0 - gap, Y1 - .2)), ((PX1 + gap, Y0 + .2), (X1 - .2, Y1 - .2)),
               ((PX0 - gap, Y0 + .2), (PX1 + gap, PY0 - gap)), ((PX0 - gap, PY1 + gap), (PX1 + gap, Y1 - .2))]:
    nav.mesh([(lo[0], lo[1], .01), (hi[0], lo[1], .01), (hi[0], hi[1], .01), (lo[0], hi[1], .01)], [(0, 1, 2, 3)], M['trigger'])
if EMPTY:
    # Dry pool floor and the ramp become walkable.
    fz = -DEPTH + .01
    for lo, hi in [((RAMP_X1 + .3, PY0 + .3), (PX1 - .3, PY1 - .3)), ((PX0 + .3, ry1), (RAMP_X1 + .3, PY1 - .3))]:
        nav.mesh([(lo[0], lo[1], fz), (hi[0], lo[1], fz), (hi[0], hi[1], fz), (lo[0], hi[1], fz)], [(0, 1, 2, 3)], M['trigger'])
    nav.mesh([(PX0 + .3, PY0 + .3, -.3 / 8 + .01), (RAMP_X1 - .2, PY0 + .3, -.3 / 8 + .01),
              (RAMP_X1 - .2, ry1, -DEPTH + .01), (PX0 + .3, ry1, -DEPTH + .01)], [(0, 1, 2, 3)], M['trigger'])
    empty('Audio_Drip', (DRAIN[0], DRAIN[1], -DEPTH + .1), mk, 'audio_source_drip', .3)
if INV:
    # The pool footprint is solid floor now; the whole room is walkable.
    lo, hi = (PX0 - gap, PY0 - gap), (PX1 + gap, PY1 + gap)
    nav.mesh([(lo[0], lo[1], .01), (hi[0], lo[1], .01), (hi[0], hi[1], .01), (lo[0], hi[1], .01)], [(0, 1, 2, 3)], M['trigger'])
    empty('Audio_Water_Overhead', ((PX0 + PX1) / 2, (PY0 + PY1) / 2, WZ), mk, 'audio_source_ambience', .5)
nav.build(mk, role='teleport_area')

# ---------------------------------------------------------------- level-2 decay
if EMPTY:
    GROW = empty('Decay', parent=ROOT_E, size=.5)
    dec = MB('Decals_Decay')
    FL = -DEPTH + .004          # just above the pool floor
    # Bathtub ring at the old waterline on every exposed pool wall (texture spans 4 m).
    band_z, band_h = WATER - .14, .3
    dec.quad((PX1, (PY0 + PY1) / 2, band_z), PY1 - PY0, band_h, '-X', M['waterline'], .004, uv=((PY1 - PY0) / 4, 1))
    dec.quad(((PX0 + PX1) / 2, PY1, band_z), PX1 - PX0, band_h, '-Y', M['waterline'], .004, uv=((PX1 - PX0) / 4, 1))
    dec.quad(((RAMP_X1 + PX1) / 2, PY0, band_z), PX1 - RAMP_X1, band_h, '+Y', M['waterline'], .004, uv=((PX1 - RAMP_X1) / 4, 1))
    y_cross = PY0 + (-(band_z - band_h / 2)) * 8        # where the band meets the ramp
    dec.quad((PX0, (y_cross + PY1) / 2, band_z), PY1 - y_cross, band_h, '+X', M['waterline'], .004, uv=((PY1 - y_cross) / 4, 1))
    # Streaks running down from the window sills.
    for y0 in range(1, 23, 4):
        dec.quad((X1, y0 + 2, 2.75), 4., 2.4, '-X', M['streaks'], .004)
    # Stain flora: large on the pool floor, smaller on walls and deck.
    for (x, y, s, k, a) in [(1.7, 12.6, 2.6, 0, 20), (.2, 17.6, 1.9, 1, -35), (3.1, 6.6, 1.5, 1, 70), (-1.9, 17.9, 1.4, 0, 5)]:
        dec.quad((x, y, FL), s, s, '+Z', M['flora'][k], spin=math.radians(a))
    for (c, s, f, k, a) in [((PX1, 9.0, -.75), 1.0, '-X', 0, 30), (((PX0 + PX1) / 2 + 1.5, PY1, -.8), .9, '-Y', 1, -20),
                            ((X0, 12.6, .9), 1.2, '+X', 1, 10), ((5.6, 22.6, 0), 1.3, '+Z', 0, 45)]:
        dec.quad(c, s, s, f, M['flora'][k], .004, spin=math.radians(a))
    # Mold patches: pool floor corners, wall bases, deck, ceiling near the windows.
    r = random.Random(7)
    spots = ([((r.uniform(RAMP_X1 + .4, PX1 - .4), r.uniform(PY0 + .6, PY1 - .4), FL + .001), '+Z') for _ in range(9)] +
             [((PX1, r.uniform(PY0 + 1, PY1 - 1), r.uniform(-1.15, -.5)), '-X') for _ in range(4)] +
             [((r.uniform(-.5, 3.5), PY1, r.uniform(-1.15, -.5)), '-Y') for _ in range(3)] +
             [((X0, r.uniform(9.5, 20), r.uniform(.1, .5)), '+X') for _ in range(4)] +
             [((r.uniform(4.6, 6.6), r.uniform(1, 23), .001), '+Z') for _ in range(4)] +
             [((r.uniform(4.5, 6.8), r.uniform(1, 23), H), '-Z') for _ in range(5)])
    for c, f in spots:
        s = r.uniform(.45, 1.1)
        dec.quad(c, s, s, f, M['mold'][r.randrange(3)], .006, spin=r.uniform(0, math.tau))
    # Puddles around the drain: the only wet surfaces left.
    for (dx, dy, s) in [(.3, .5, 1.2), (-.7, -.2, .8), (1.0, -1.6, .7)]:
        dec.quad((DRAIN[0] + dx, DRAIN[1] + dy, FL + .002), s, s * .8, '+Z', M['puddle'], spin=r.uniform(0, 3))
    dec.build(GROW, role='decal')

    # Faint ripples at the remembered surface under everything that still floats there.
    rip = MB('MemoryWater_Ripples')
    for name, s in (('Item_SwimRing', 1.5), ('Item_FloatBall', 1.4), ('Prop_RubberDuck', .6)):
        x, y, _ = POSE[name][0]
        rip.quad((x, y, WATER), s, s, '+Z', M['ripple'])
    for (x, y) in [(RZ[0], RZ[2]), (RZ[1], RZ[2]), (RZ[1], RZ[3]), (RZ[0], RZ[3])]:
        rip.quad((x, y, WATER - .05), .5, .5, '+Z', M['ripple'])
    rip.build(GROW, role='decal_animated')

    # Pearl growth: branching coral clusters (reference: lattice growth in the pool concept art).
    for i, (base, nrm, size, face) in enumerate([
            ((PX1 - .05, PY1 - .05, -DEPTH), (-.5, -.5, 1), .55, '+Z'),
            ((PX0 + .05, PY1 - .05, -DEPTH), (.5, -.5, 1), .4, '+Z'),
            ((DRAIN[0] + .45, DRAIN[1] + .35, -DEPTH), (0, 0, 1), .35, '+Z'),
            ((PX1, 10.4, WATER - .2), (-1, 0, .3), .3, '-X'),
            ((.9, PY1, WATER - .25), (0, -1, .3), .28, '-Y'),
            ((RAMP_X1, 13.0, -DEPTH), (1, 0, .6), .32, '+Z'),
            ((X1 - .05, Y1 - .05, 0), (-.5, -.5, 1), .5, '+Z'),
            ((X0 + .05, 9.1, 0), (.6, 0, 1), .3, '+Z'),
            ((X0 + .7, 16.0, 0), (.3, .2, 1), .22, '+Z')]):
        coral('Growth_Pearl_%02d' % (i + 1), base, nrm, size, 100 + i, GL, GROW, face, M['lattice'])

    # First pastel crust: low mounds in the deep-end corners, on the old waterline, round the
    # lifeguard chair and in the deck corners. Level 3 grows the same idea over the whole room.
    cru = MB('Growth_Crust')
    r2 = random.Random(21)
    for (c, f, w, h, ht) in [((PX1 - .5, PY1 - .5, -DEPTH), '+Z', 1.8, 1.6, .22),
                             ((PX0 + .6, PY1 - .5, -DEPTH), '+Z', 1.5, 1.4, .18),
                             ((DRAIN[0] + .7, DRAIN[1] - .2, -DEPTH), '+Z', 1.2, 1.0, .12),
                             ((PX1, 14.5, WATER - .3), '-X', 2.6, .6, .1), ((PX1, 7.0, WATER - .3), '-X', 1.6, .5, .08),
                             (((PX0 + PX1) / 2 + 1.0, PY1, WATER - .3), '-Y', 2.0, .55, .09),
                             ((PX1, PY1 - .6, -.9), '-X', 1.2, 1.0, .12),
                             ((LG[0], LG[1], 0), '+Z', 1.6, 1.5, .14),
                             ((X1 - .6, Y1 - .6, 0), '+Z', 1.8, 1.6, .2), ((X1, Y1 - 1.2, .5), '-X', 1.6, 1.2, .12),
                             ((X0 + .5, 10.0, 0), '+Z', 1.2, 1.0, .12), ((X0 + .6, Y1 - .6, 0), '+Z', 1.4, 1.2, .14)]:
        mound_into(cru, c, f, w, h, ht, r2, M['crust'], spin=r2.uniform(0, math.tau) if f == '+Z' else 0.)
    cru.build(GROW, role='growth_static')

    # One flyer has fallen into the dry pool.
    f = MB('Flyer_PoolFloor')
    f.quad((0, 0, .003), .21, .297, '+Z', M['flyer'])
    f.build(G['Narrative'], loc=(-.1, 8.2, -DEPTH), rot=(0, 0, math.radians(-30)), role='decor')

# ---------------------------------------------------------------- level-3 bloom
if INV:
    GROW = empty('Bloom', parent=ROOT_E, size=.5)
    r = random.Random(33)
    NG = len(GROWTH[GL]['gradients'])
    cx, cy = (PX0 + PX1) / 2, (PY0 + PY1) / 2

    dec = MB('Decals_Bloom')
    # Caustic light from the pool overhead, painted onto its footprint (texture spans 1.5 m in the
    # colour version, matching the water above; 3 m in the white version).
    ct = 3. if MUTED else 1.5
    dec.quad((cx, cy, .003), PX1 - PX0, PY1 - PY0, '+Z', M['caustics'], uv=((PX1 - PX0) / ct, (PY1 - PY0) / ct))
    # Lattice crust spreading over walls and ceiling (the reference concept art), flora on floor and walls.
    for c, s, f in [((X0, 4.0, 2.4), 3.2, '+X'), ((X0, 10.5, 3.6), 3.6, '+X'), ((X0, 18.5, 1.6), 3.0, '+X'),
                    ((X0, 22.6, 3.8), 2.6, '+X'), ((-1.0, Y1, 1.9), 3.0, '-Y'), ((3.2, Y1, 4.6), 2.8, '-Y'),
                    ((5.8, Y1, 1.3), 2.2, '-Y'), ((-5.9, Y0, 3.6), 2.6, '+Y'), ((2.5, Y0, 2.0), 3.2, '+Y'),
                    ((X1, 6.0, 2.2), 2.8, '-X'), ((X1, 15.5, 1.5), 3.0, '-X'), ((X1, 21.5, 3.0), 2.4, '-X'),
                    ((-5.0, 6.0, H), 3.2, '-Z'), ((-5.2, 15.0, H), 3.6, '-Z'), ((5.6, 11.0, H), 2.6, '-Z'),
                    ((5.5, 21.5, H), 2.8, '-Z'), ((-5.6, 21.6, .001), 2.6, '+Z'), ((6.0, 2.0, .001), 2.4, '+Z')]:
        dec.quad(c, s, s, f, M['lattice'], .006, spin=r.uniform(0, math.tau))
    for (c, s, f, k) in [((cx - .8, 9.5, .002), 2.4, '+Z', 0), ((cx + 1.4, 16.8, .002), 2.0, '+Z', 1),
                         ((-5.2, 12.5, .002), 1.8, '+Z', 1), ((5.6, 17.5, .002), 1.6, '+Z', 0),
                         ((X0, 13.4, 1.1), 1.6, '+X', 0), ((X1, 9.0, 1.2), 1.5, '-X', 1), ((1.0, Y1, 1.0), 1.4, '-Y', 0)]:
        dec.quad(c, s, s, f, M['flora'][k], .008, spin=r.uniform(0, math.tau))
    for _ in range(14):
        f = r.choice(('+X', '-X', '+Z'))
        c = ((X0, r.uniform(1, 23), r.uniform(.1, 2.5)) if f == '+X' else
             (X1, r.uniform(1, 23), r.uniform(.1, 3.5)) if f == '-X' else (r.uniform(-6.5, 6.5), r.uniform(1, 23), .002))
        s = r.uniform(.5, 1.2)
        dec.quad(c, s, s, f, M['mold'][r.randrange(3)], .01, spin=r.uniform(0, math.tau))
    for y0 in range(1, 23, 4):
        dec.quad((X1, y0 + 2, 2.75), 4., 2.4, '-X', M['streaks'], .004)
    dec.build(GROW, role='decal')

    # Mass first: textured mounds of moss and sponge crust creep up every wall base, spill down from
    # the pool rim and carpet the old pool footprint. Each is a few hundred triangles; the texture
    # carries the detail. (Quest 2: keep big shapes cheap, spend triangles only on accents.)
    mnd = MB('Growth_Mounds')
    MOSS, CRUST = (M['salt'], M['salt']) if MUTED else (M['moss'], M['crust'])   # white: salt crust
    CURTAIN = M['threads'] if MUTED else M['hangmoss']                            # white: thread curtains
    spots = []
    for y in (1.5, 4.5, 7.5, 10.5, 16.0, 19.0, 22.0):                        # window-side wall
        spots += [((X1 - .9, y, 0), '+Z', 2.4, 2.0, .35, MOSS), ((X1, y + .6, .7), '-X', 2.4, 1.4, .25, CRUST)]
    spots += [((LG[0], LG[1], 0), '+Z', 2.2, 2.0, .45, MOSS), ((LG[0] + .4, LG[1] + .4, 0), '+Z', 1.4, 1.2, .5, CRUST),
              ((X0 + .7, 5.5, 0), '+Z', 1.6, 1.4, .25, MOSS), ((X0 + .8, 10.2, 0), '+Z', 1.4, 1.6, .3, CRUST),
              ((X0 + .8, 18.8, 0), '+Z', 2.0, 2.4, .35, MOSS), ((X0 + .8, 20.6, 0), '+Z', 1.4, 1.2, .25, CRUST),
              ((X0, 4.2, .5), '+X', 1.4, 1.0, .2, CRUST), ((X0, 10.2, .6), '+X', 1.8, 1.2, .2, MOSS),
              ((X0, 15.0, 1.6), '+X', 2.0, 1.2, .2, CRUST), ((X0, 18.8, 1.0), '+X', 2.4, 2.0, .25, MOSS),
              ((X1 - 1.5, Y1, 1.0), '-Y', 2.6, 2.0, .3, CRUST), ((3.0, Y1 - .8, 0), '+Z', 2.4, 1.6, .3, MOSS),
              ((X0 + .5, Y1 - .5, 0), '+Z', 1.2, 1.0, .2, CRUST), ((3.5, Y0, .8), '+Y', 2.6, 1.6, .25, CRUST),
              ((5.0, Y0 + .8, 0), '+Z', 2.0, 1.4, .3, MOSS), ((1.5, Y0 + .6, 0), '+Z', 1.6, 1.0, .2, CRUST)]
    BEDS = [(-1.5, 9.0), (2.8, 10.5), (0., 14.0), (3.0, 17.5), (-1.8, 18.5), (1.0, 19.3)]
    spots += [((x, y, 0), '+Z', 2.4, 2.0, .12, MOSS) for x, y in BEDS]                 # beds in the pool footprint
    for y in (6., 11., 16., 20.):                                                       # spilling from the rim
        spots.append(((PX0 - 1.0, y, H), '-Z', 1.8, 2.4, .35, CRUST if y % 2 else MOSS))
    for y in (5., 9.5, 14., 18.5):
        spots.append(((PX1 + 1.0, y, H), '-Z', 1.8, 2.4, .35, MOSS if y % 2 else CRUST))
    spots += [((cx - 2, PY1 + 1.0, H), '-Z', 2.4, 1.6, .3, CRUST), ((cx + 2, PY0 - 1.0, H), '-Z', 2.4, 1.6, .3, MOSS)]
    for y in (7., 12., 17.):                                                            # inside the inverted pool
        spots.append(((PX1, y, H + .5), '-X', 2.5, .9, .2, CRUST))
    spots += [((PX0, 17.5, H + .6), '+X', 2.0, .9, .2, CRUST), ((cx, PY1, H + .5), '-Y', 2.6, .9, .2, MOSS)]
    mnd_up = MB('Growth_Mounds_Overhead')
    for c, f, w, h, ht, m in spots:
        if not MUTED and f in ('+X', '-X', '+Y', '-Y') and c[2] < H:
            continue   # colour version: the room walls get lichen islands instead (below)
        mound_into(mnd_up if c[2] >= H - .1 else mnd, c, f, w, h, ht, r, m,
                   spin=r.uniform(0, math.tau) if f in ('+Z', '-Z') else 0.)
    mnd.build(GROW, role='growth_static')
    mnd_up.build(GROW, role='growth_static')

    if not MUTED:
        # Lichen islands spreading over the walls like continents on a map (reference: the lichen
        # wall in Annihilation): each a thin single-colour crust with a rim of small flowers.
        # Exclusions keep the poster, roster, cabinet, doors, CRT, clock and hanging banner readable.
        WALLS = [('+X', X0, (.3, 23.7), (.1, 3.8),
                  [(5.0, 6.05, .95, 2.1), (21.7, 22.7, 1.1, 1.85), (7.3, 8.9, 0, 1.85), (1.3, 2.3, 1.5, 2.5),
                   (2.5, 3.5, 0, .95), (6.2, 6.8, 4.0, 4.6), (17.7, 18.3, 4.0, 4.6)],
                  [(10.5, 1.6), (16.5, 2.4), (3.5, 3.0), (20.0, 2.8)]),
                 ('-X', X1, (.3, 23.7), (.1, 3.85), [], [(4.0, 1.4), (10.0, 2.2), (15.5, 1.2), (20.5, 2.4)]),
                 ('-Y', Y1, (-6.8, 6.8), (.1, 5.6),
                  [(-5.7, -3.9, 0, 3.3), (4.6, 5.4, 2.7, 3.5), (1.9, 3.3, 1.5, 4.3)],
                  [(-1.5, 2.0), (4.5, 1.2), (-2.5, 4.4), (5.5, 4.6)]),
                 ('+Y', Y0, (-6.8, 6.8), (.1, 5.6), [(-5.9, -3.7, 0, 2.7)], [(1.0, 1.8), (4.5, 3.2), (-1.8, 4.2)])]
        lic, licf = MB('Growth_Lichen'), MB('Growth_LichenFlowers')
        lic_up, licf_up = MB('Growth_Lichen_Overhead'), MB('Growth_LichenFlowers_Overhead')
        n_patch = 0
        for facing, fixed, (a0, a1), (z0, z1), excl, continents in WALLS:
            for ca, cz in continents:
                main = r.randrange(5)                   # each continent leans towards one colour
                for _ in range(r.randint(13, 17)):     # dense and overlapping, like the reference wall
                    w = r.uniform(.4, 1.5)
                    h = w * r.uniform(.6, 1.1)
                    a, z = ca + r.gauss(0, 1.0), cz + r.gauss(0, .6)
                    if not (a0 + w / 2 < a < a1 - w / 2 and z0 + h / 2 < z < z1 - h / 2):
                        continue
                    if any(e0 - w / 2 < a < e1 + w / 2 and f0 - h / 2 < z < f1 + h / 2 for e0, e1, f0, f1 in excl):
                        continue
                    c = (fixed, a, z) if facing in ('+X', '-X') else (a, fixed, z)
                    hue = main if r.random() < .55 else r.randrange(5)
                    lichen_patch_into(lic, licf, c, facing, w, h, r, M['lichens'][hue], M['flowers'])
                    n_patch += 1
        for k in range(12):                             # creeping over the ceiling round the pool rim
            side = k % 4
            t = r.uniform(.1, .9)
            off = r.uniform(.9, 2.2)
            c = ((PX0 - off, PY0 + t * (PY1 - PY0)) if side == 0 else (PX1 + off, PY0 + t * (PY1 - PY0)) if side == 1
                 else (PX0 + t * (PX1 - PX0), PY0 - off) if side == 2 else (PX0 + t * (PX1 - PX0), PY1 + off))
            w = r.uniform(.6, 1.6)
            lichen_patch_into(lic_up, licf_up, (*c, H), '-Z', w, w * r.uniform(.7, 1.1), r,
                              M['lichens'][r.randrange(5)], M['flowers'])
        for ob in (lic, licf, lic_up, licf_up):
            ob.build(GROW, role='growth_cards' if 'Flowers' in ob.name else 'growth_static')
        print('LICHEN_PATCHES', n_patch + 12)

    # Meadow: flower clumps on the moss beds and along every mound, like a flooded garden.
    def clear(x, y):
        return not ((x < -5.6 and 7.0 < y < 9.2) or math.dist((x, y), (1.2, 5.6)) < 1.1 or
                    math.dist((x, y), (-4.8, 23.4)) < 1.2 or math.dist((x, y), (-4.8, 1.0)) < 1.3 or
                    math.dist((x, y), (X0 + .45, 3.0)) < .8 or not (X0 + .15 < x < X1 - .15 and Y0 + .15 < y < Y1 - .15))
    pts_f = []
    for x, y in BEDS:
        pts_f += scatter(r, (x, y), (1.1, .9), 80, clear, .04)
    for y in (1.5, 4.5, 7.5, 10.5, 16.0, 19.0, 22.0):
        pts_f += scatter(r, (X1 - 1.9, y), (.7, 1.3), 45, clear)
    for c in [(LG[0] - .9, LG[1]), (X0 + 1.5, 5.5), (X0 + 1.5, 10.2), (X0 + 1.6, 18.8), (3.0, Y1 - 1.8),
              (5.0, Y0 + 1.8), (1.5, Y0 + 1.4), (X0 + 1.4, Y1 - 1.3)]:
        pts_f += scatter(r, c, (.9, .9), 50, clear)
    pts_f += [(LG[0] + r.uniform(-.25, .25), LG[1] + r.uniform(-.25, .25), 1.6) for _ in range(9)]  # on the chair
    if MUTED:
        # White: no meadow. Sparse crystal sprays grow out of the salt where the flowers would be.
        cry = MB('Growth_CrystalClusters')
        for p in pts_f[::14]:
            crystal_cluster_into(cry, p, (0, 0, 1), r, M['crystal'], r.randint(5, 9), r.uniform(.18, .45))
        cry.build(GROW, role='growth_static')
    else:
        fl = MB('Growth_Meadow')
        flowers_into(fl, pts_f, r, M['flowers'])
        fl.build(GROW, role='growth_cards')

    # Moss curtains hanging from the rim, the window sills and the lifeguard seat.
    cur = MB('Growth_MossCurtains_Rim')
    for t in range(int((PX1 - PX0) / .4)):
        x = PX0 + .2 + t * .4
        for yy, out in ((PY0, -.12), (PY1, .12)):
            if r.random() < .75:
                card_into(cur, (x, yy + out, H - .012), r.uniform(.35, .6), r.uniform(1., 2.6), r.uniform(-.2, .2), CURTAIN)
    for t in range(int((PY1 - PY0) / .4)):
        y = PY0 + .2 + t * .4
        for xx, out in ((PX0, -.12), (PX1, .12)):
            if r.random() < .75:
                card_into(cur, (xx + out, y, H - .012), r.uniform(.35, .6), r.uniform(1., 2.6),
                          math.pi / 2 + r.uniform(-.2, .2), CURTAIN)
    cur.build(GROW, role='growth_cards')
    cur = MB('Growth_MossCurtains_Low')
    for t in range(40):
        card_into(cur,(X1 - .2, WINDOW[0] + .3 + t * .55, WINDOW[2] - .04), r.uniform(.4, .6), r.uniform(.5, 1.3),
                  math.pi / 2, CURTAIN)
    for sx, sy, yaw in ((-.32, 0, math.pi / 2), (0, -.32, 0), (0, .32, 0)):
        card_into(cur, (LG[0] + sx, LG[1] + sy, 1.55), .55, r.uniform(.6, 1.0), yaw, CURTAIN)
    cur.build(GROW, role='growth_cards')

    if not MUTED:
        # Coral as accents only now, on top of the mounds.
        for i, (base, nrm, size) in enumerate([
                ((X0 + .1, Y0 + .1, 0), (.5, .5, 1), .9), ((X1 - .1, Y0 + .1, 0), (-.5, .5, 1), .7),
                ((X1 - .1, Y1 - .1, 0), (-.5, -.5, 1), .95), ((X0 + .1, Y1 - .1, 0), (.5, -.5, 1), .6),
                ((X0 + .05, 7.0, 0), (.6, .2, 1), .55), ((X0 + .05, 9.3, 0), (.6, -.2, 1), .6),
                ((X0 + .9, 15.0, 0), (.2, 0, 1), .5), ((EXIT_DOOR[1] + .5, Y1 - .05, 0), (0, -.6, 1), .55),
                ((X1 - .05, 12.0, 0), (-.6, 0, 1), .7), ((X1, 18.5, 1.0), (-1, 0, .4), .45),
                ((X0, 20.0, 1.8), (1, 0, .3), .4), ((cx + 3.3, PY0 - .6, 0), (0, 0, 1), .5)]):
            coral('Growth_Reef_%02d' % (i + 1), base, nrm, size, 300 + i, GL, GROW, depth=3 if size > .9 else 2)
    else:
        # White: crystal trees standing in the salt flat, the room's centrepiece. Kept clear of the
        # tethered ring, ball and board, and of the release mark.
        tre = MB('Growth_CrystalTrees')
        for (x, y), hgt in zip([(2.9, 9.8), (-.4, 14.6), (3.3, 18.6), (-1.9, 18.3), (-1.6, 7.6)], (2.6, 2.2, 2.8, 1.9, 1.6)):
            crystal_tree_into(tre, (x, y, 0), hgt, r, M['crystal'])
        tre.build(GROW, role='growth_static')
        # Salt stalactites along the rim and window sills instead of hanging coral.
        sta = MB('Growth_SaltStalactites')
        for p in [(PX0 + .25 + t * .5, yy, H) for t in range(int((PX1 - PX0) / .5)) for yy in (PY0 - .15, PY1 + .15)] + \
                 [(xx, PY0 + .25 + t * .5, H) for t in range(int((PY1 - PY0) / .5)) for xx in (PX0 - .15, PX1 + .15)]:
            if r.random() < .6:
                L = r.uniform(.15, .8)
                sta.cylinder(r.uniform(.03, .07), L, M['crystal'], T((p[0] + r.uniform(-.1, .1), p[1], p[2]), rx=math.pi),
                             n=5, cap=False, smooth=False, r_top=.004)
        for t in range(30):
            sta.cylinder(r.uniform(.02, .05), r.uniform(.1, .45), M['crystal'],
                         T((X1 - .15, WINDOW[0] + .4 + t * .72, WINDOW[2] - .04), rx=math.pi), n=5, cap=False, smooth=False,
                         r_top=.003)
        sta.build(GROW, role='growth_static')
        # Lattice nets slung across the room's corners and coves (reference: the white lattice growth).
        net = MB('Growth_LatticeNets')
        s2 = Vector((.5, .5, 0)).normalized() * .35
        for (ax, ay), (bx2, by2), sg in [((X0, Y0 + 1.3), (X0 + 1.3, Y0), (1, 1)), ((X1 - 1.6, Y0), (X1, Y0 + 1.6), (-1, 1)),
                                         ((X1, Y1 - 1.8), (X1 - 1.8, Y1), (-1, -1)), ((X0 + 1.1, Y1), (X0, Y1 - 1.4), (1, -1))]:
            net_into(net, (ax, ay, .2), (bx2, by2, .2), (bx2, by2, 3.6), (ax, ay, 3.6),
                     (s2.x * sg[0], s2.y * sg[1], 0), M['net'])
        for y0 in (1.5, 9.0, 16.0):                                   # coves along the window-free wall top
            net_into(net, (X0, y0, H - 1.0), (X0, y0 + 4.5, H - 1.0), (X0 + 1.6, y0 + 4.5, H), (X0 + 1.6, y0, H),
                     (.3, 0, -.3), M['net'])
        for x0 in (-6.5, 1.0):                                         # and along the end walls
            for yy, sgn in ((Y0, 1), (Y1, -1)):
                net_into(net, (x0, yy, H - .9), (x0 + 4.0, yy, H - .9), (x0 + 4.0, yy + sgn * 1.4, H),
                         (x0, yy + sgn * 1.4, H), (0, sgn * .3, -.3), M['net'])
        for (px, py) in [(PX0, PY0), (PX1, PY0), (PX1, PY1), (PX0, PY1)]:  # webs hanging under the rim corners
            dx, dy = (1 if px == PX0 else -1), (1 if py == PY0 else -1)
            net_into(net, (px - dx * .3, py + dy * 1.6, H), (px + dx * 1.6, py - dy * .3, H),
                     (px + dx * 1.2, py - dy * .3, H - 1.3), (px - dx * .3, py + dy * 1.2, H - 1.3), (0, 0, -.25), M['net'])
        net.build(GROW, role='growth_cards')

    # Filaments hanging from the rim and from the inverted water, like vines in a jungle canopy.
    fil = MB('Growth_Filaments')
    rim = []
    for t in range(int((PX1 - PX0) / .32)):
        x = PX0 + .16 + t * .32
        rim += [(x, PY0 - .05, H - .012), (x, PY1 + .05, H - .012)]
    for t in range(int((PY1 - PY0) / .32)):
        y = PY0 + .16 + t * .32
        rim += [(PX0 - .05, y, H - .012), (PX1 + .05, y, H - .012)]
    for p in rim:          # the moss curtains carry the mass; a few glowing strands stay for accent
        if r.random() < .2:
            filament_into(fil, p, r.uniform(.8, 3.6), r, GL, r.randrange(NG))
    for _ in range(14):    # from the water surface itself, sparser
        x, y = r.uniform(RAMP_X1 + .3, PX1 - .3), r.uniform(PY0 + 2.8, PY1 - .3)
        filament_into(fil, (x, y, WZ), r.uniform(1.2, 3.9), r, GL, r.randrange(NG))
    fil.build(GROW, role='growth_static')

    # Tethers: strands holding the ring, ball and board A at hand height. Break them to free the item.
    for name in ('Item_SwimRing', 'Item_FloatBall', 'Item_Kickboard_A'):
        loc = Vector(POSE[name][0])
        te = MB('Tether_' + name)
        for _ in range(5):
            top = loc + Vector((r.uniform(-.14, .14), r.uniform(-.14, .14), 0))
            top.z = WZ
            filament_into(te, top, WZ - loc.z - .05, r, GL, r.randrange(NG), beads=False)
        te.build(GROW, role='tether_breakable_' + name)

    # The figure on chair 2, overgrown. Colour version: Skeleton Bloom v2 (tools/build_skeleton_bloom_v2.py),
    # slumped with a flower crown, moss and hanging strands, a branch fan on the wall behind.
    # White version: the CC0 skeleton with salt crystals on the skull and joints and threads from the ribs.
    def white_figure():
        _, A = skeleton_figure('Growth_SkeletonFigure', CHAIR2, .22, M['bone'], M['black'], GROW)
        fig = MB('Growth_SkeletonBloom')
        up = A['up']

        def around(p, rad, n, dz=0.):
            return [tuple(Vector(p) + Vector((r.uniform(-rad, rad), r.uniform(-rad, rad), dz))) for _ in range(n)]
        flowers_into(fig, around(A['chest'], .06, 7, -.05), r, M['flowers'], .1, .2, up=up)
        flowers_into(fig, [tuple(A['eye'])], r, M['flowers'], .12, .16, up=(up + Vector((0, 0, .3))))
        for hand in A['hands']:
            filament_into(fig, hand, r.uniform(.25, .4), r, GL, r.randrange(NG), beads=False)
        if MUTED:
            for p, s in [(A['crown'], .16), (A['shoulders'][0], .1), (A['shoulders'][1], .1), (A['knees'][0], .09),
                         (A['knees'][1], .09), (A['pelvis'], .1)]:
                crystal_cluster_into(fig, p, up, r, M['crystal'], 6, s)
            for p in A['forearms'] + [A['chest']]:
                card_into(fig, tuple(p), .12, r.uniform(.25, .45), r.uniform(0, math.pi), CURTAIN)
        else:
            flowers_into(fig, around(A['crown'], .09, 4, -.03), r, M['flowers'], .1, .16, up=up)
            flowers_into(fig, around((A['knees'][0] + A['knees'][1]) / 2, .08, 5), r, M['flowers'], .1, .18, up=up)
            for p in A['shoulders']:
                coral_into(fig, p, up, .14, r, GL, r.randrange(NG), depth=1, trunks=2, tip_seg=(5, 3))
            for p in A['forearms'] + [A['chest']]:
                card_into(fig, tuple(p), .12, r.uniform(.25, .45), r.uniform(0, math.pi), CURTAIN)
        fig.build(GROW, role='growth_figure')

    if not MUTED:
        chair_bloom(CHAIR2, GROW, random.Random(52))   # 2026-11-12: no figure; was place_skeleton_bloom_v2, then place_statue_bloom
    else:
        white_figure()

    # A flyer stuck to the underside of the inverted water.
    f = MB('Flyer_OnWater')
    f.quad((0, 0, 0), .21, .297, '-Z', M['flyer'])
    f.build(G['Narrative'], loc=(cx + .9, 9.6, WZ - .004), rot=(0, 0, math.radians(35)), role='decor')

# ---------------------------------------------------------------- export
bpy.context.view_layer.update()
export_obs = [o for o in COL.objects]


def select(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]


select(export_obs)
bpy.ops.export_scene.fbx(
    filepath=os.path.join(OUT, ROOT_NAME + '.fbx'), use_selection=True,
    object_types={'EMPTY', 'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=True,
    mesh_smooth_type='FACE', add_leaf_bones=False, use_custom_props=True,
    path_mode='COPY', embed_textures=True, colors_type='SRGB')
# glTF is always Y up with no axis ambiguity; use with glTFast if the FBX orientation misbehaves.
select(export_obs)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, ROOT_NAME + '.glb'), export_format='GLB',
                          use_selection=True, export_yup=True, export_extras=True, export_apply=True)

manifest = []
for o in export_obs:
    if 'tmuc_role' in o:
        wl = o.matrix_world.translation
        manifest.append({'name': o.name, 'role': o['tmuc_role'], 'parent': o.parent.name if o.parent else None,
                         'blender_world_m': [round(v, 3) for v in wl],
                         'unity_world_m': [round(-wl.x, 3), round(wl.z, 3), round(-wl.y, 3)],
                         'tris': sum(len(p.vertices) - 2 for p in o.data.polygons) if o.type == 'MESH' else 0})
total_tris = sum(m['tris'] for m in manifest)
with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf8') as fp:
    json.dump({'units': 'metres', 'room_interior_m': [14, 24, 6], 'pool_m': [7, 16, 1.3],
               'total_tris_before_subsurf': total_tris, 'objects': manifest}, fp, ensure_ascii=False, indent=1)

# ---------------------------------------------------------------- preview lighting (not exported)
for ob in (glass_ob, water_ob):
    ob.visible_shadow = False   # let sun reach the pool floor / room through transmissive surfaces
for o in COL.objects:
    if o.get('tmuc_role', '').startswith('trigger') or o.get('tmuc_role') == 'teleport_area':
        o.hide_render = True
world = bpy.data.worlds.new('PreviewSky')
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes['Background']
bg.inputs[0].default_value = (.72, .82, .95, 1)
bg.inputs[1].default_value = 1.2
# The level's 360-degree sky (tools/make_skies.py) lights the preview and shows through the windows.
env = world.node_tree.nodes.new('ShaderNodeTexEnvironment')
env.image = bpy.data.images.load(tex_path({1: 'T_Sky_L1_Dusk.png', 2: 'T_Sky_L2_Day.png',
                                           3: 'T_Sky_L3_Underwater.png'}[LVL]))
sky_link = world.node_tree.links.new(env.outputs['Color'], bg.inputs['Color'])


def light(name, kind, loc, target, energy, size=1.):
    d = bpy.data.lights.new(name, kind)
    d.energy = energy
    if kind == 'AREA':
        d.size = size
    if kind == 'SUN':
        d.angle = math.radians(4)
        d.color = (.92, .96, 1.)
    ob = bpy.data.objects.new(name, d)
    PREVIEW.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return ob


if INV:
    # Level 3 is night: almost nothing through the windows; cyan light falls from the pool overhead,
    # and the growth glows. Colour reads because the room is dark.
    # Muted version: the same setup in neutral cool white and a little brighter: a pale, bleached room.
    bg.inputs[0].default_value = (.16, .17, .19, 1) if MUTED else (.05, .08, .16, 1)
    bg.inputs[1].default_value = .25
    light('Moon_ThroughWindows', 'SUN', (20, 14, 10), (0, 10, 0), .25)
    for y in (6.5, 11.5, 16.5):
        ob = light('Pool_Overhead_%d' % y, 'AREA', ((PX0 + PX1) / 2, y, H + 1.0), ((PX0 + PX1) / 2, y, 0),
                   340 if MUTED else 260, 4)
        ob.data.color = (.93, .96, 1.) if MUTED else (.45, .9, 1.)
    scene.view_settings.exposure = -.2 if MUTED else -.5
elif EMPTY:
    # Level 2 is dimmer and lower-sun: the same room, later (in Unity the sun keeps moving).
    light('Sun_ThroughWindows', 'SUN', (20, 14, 9), (0, 10, 0), 3.5 * .55)
    light('Fill_Ceiling', 'AREA', (0, 12, 5.8), (0, 12, 0), 2500 * .55, 12)
    light('Fill_Windows', 'AREA', (6.6, 12, 4.7), (-7, 12, 1), 1200 * .55, 10)
    bg.inputs[1].default_value = .7
else:
    # Level 1 is blue hour at 21:50: the sun has set, the ceiling panels light the room and the windows
    # only let in a little cool dusk.
    light('Fill_Ceiling', 'AREA', (0, 12, 5.8), (0, 12, 0), 2500, 12)
    light('Fill_Windows', 'AREA', (6.6, 12, 4.7), (-7, 12, 1), 500, 10).data.color = (.6, .68, 1.)


def camera(name, loc, target, lens=18, ortho=None):
    d = bpy.data.cameras.new(name)
    d.lens = lens
    d.clip_end = 200
    if ortho:
        d.type = 'ORTHO'
        d.ortho_scale = ortho
    ob = bpy.data.objects.new(name, d)
    PREVIEW.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return ob


scene.render.engine = 'CYCLES'
try:
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for backend in ('OPTIX', 'CUDA', 'HIP', 'ONEAPI'):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            if any(d.type == backend for d in prefs.devices):
                for d in prefs.devices:
                    d.use = True
                scene.cycles.device = 'GPU'
                print('GPU', backend)
                break
        except TypeError:
            continue
except Exception as e:
    print('GPU setup skipped', e)
scene.cycles.samples = 96
scene.cycles.transparent_max_bounces = 64      # stacked alpha cards (flowers, lichen) otherwise render black
scene.cycles.use_denoising = True
scene.cycles.caustics_reflective = False
scene.cycles.caustics_refractive = False
scene.cycles.max_bounces = 8
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Base Contrast' if 'AgX - Base Contrast' in [
    i.identifier for i in scene.view_settings.bl_rna.properties['look'].enum_items] else 'None'

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, ROOT_NAME + '.blend'))

if EMPTY:
    shots = [
        ('preview_01_entrance.png', camera('Cam_Entrance', (-4.6, 1.0, 1.65), (1.5, 17, 1.0), 16)),
        ('preview_02_ramp_top.png', camera('Cam_RampTop', (-2.0, 4.6, 1.6), (1.6, 14.5, -.7), 17)),
        ('preview_03_pool_floor.png', camera('Cam_PoolFloor', (1.0, 7.6, -DEPTH + 1.6), (1.4, 15, -.2), 17)),
        ('preview_04_deep_end.png', camera('Cam_DeepEnd', (4.6, 21.8, 1.65), (1.8, 17.2, -1.1), 18)),
    ]
elif INV:
    shots = [
        ('preview_01_entrance.png', camera('Cam_Entrance', (-4.6, 1.0, 1.65), (1.5, 17, 2.4), 15)),
        ('preview_02_look_up.png', camera('Cam_LookUp', (-.2, 8.2, 1.6), (1.4, 14.5, 6.4), 14)),
        ('preview_03_chair_figure.png', camera('Cam_Figure', (-4.4, 11.6, 1.45), (-6.4, 13.5, .65), 24)),
        ('preview_04_return_zone.png', camera('Cam_Return', (3.6, 1.0, 1.6), (1.2, 6.6, 2.6), 14)),
    ]
else:
    shots = [
        ('preview_01_entrance.png', camera('Cam_Entrance', (-4.6, 1.0, 1.65), (1.5, 17, 1.0), 16)),
        ('preview_02_left_wall.png', camera('Cam_LeftWall', (5.6, 18.5, 1.65), (-6.5, 8.0, .8), 18)),
        ('preview_03_exit.png', camera('Cam_Exit', (-1.8, 17.8, 1.65), (-4.6, 24, 2.0), 20)),
        ('preview_04_return_zone.png', camera('Cam_Return', (3.4, 1.0, 1.65), (1.2, 7.5, -.4), 20)),
    ]
for fn, cam in shots:
    scene.camera = cam
    scene.render.filepath = os.path.join(OUT, fn)
    bpy.ops.render.render(write_still=True)

# Plan view with the ceiling hidden (level 3: everything overhead, and a brighter sky to see by).
for o in COL.objects:
    overhead = INV and (o.name.startswith('Tether_') or o.name in (
        'Arch_PoolBasin_Inverted', 'Water_Surface_Inverted', 'Growth_Filaments', 'Growth_Hanging',
        'Growth_Mounds_Overhead', 'Growth_MossCurtains_Rim', 'Growth_Lichen_Overhead', 'Growth_LichenFlowers_Overhead',
        'ReturnZone_LaneRope', 'Flyer_OnWater', 'Prop_RubberDuck'))
    if o.name in ('Arch_Ceiling', 'Arch_CeilingLightPanels') or overhead:
        o.hide_render = True
world.node_tree.links.remove(sky_link)          # plan view: a plain bright sky to see the layout by
bg.inputs[0].default_value = (.72, .82, .95, 1)
bg.inputs[1].default_value = 1.2
scene.camera = camera('Cam_Plan', (0, 12, 40), (0, 12, 0), ortho=27)
scene.render.resolution_x, scene.render.resolution_y = 1000, 1600
scene.render.filepath = os.path.join(OUT, 'preview_05_plan.png')
bpy.ops.render.render(write_still=True)
print('BUILD_01_COMPLETE', len(export_obs), 'objects', total_tris, 'tris')
