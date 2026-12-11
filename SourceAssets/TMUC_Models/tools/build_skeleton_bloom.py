"""Standalone static poolside figure. Original procedural meshes, metres, facing -Y.
Blender 5.2: blender -b --disable-autoexec --python tools/build_skeleton_bloom.py
Creates a non-rigged environment prop; preview architecture is excluded from exports.
"""
import bpy, bmesh, math, random, os, json
from mathutils import Vector, Matrix
from math import sin, cos, pi

ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT=os.path.join(ROOT,'output','Skeleton_Bloom_v1')
os.makedirs(OUT,exist_ok=True)
random.seed(41)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
ASSET=bpy.data.collections.new('01_ASSET_Export');scene.collection.children.link(ASSET)
STAGE=bpy.data.collections.new('90_PREVIEW_DoNotExport');scene.collection.children.link(STAGE)
root=bpy.data.objects.new('SkeletonBloom_ROOT',None);ASSET.objects.link(root)
root['description']='Static seated skeleton, geometric flowers, moss and fine hanging filaments. Metres.'

def mat(name,c,rough=.65,metal=0,emission=0):
 m=bpy.data.materials.new(name);m.diffuse_color=(*c,1);m.use_nodes=True
 p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*c,1)
 p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
 if emission:p.inputs['Emission Color'].default_value=(*c,1);p.inputs['Emission Strength'].default_value=emission
 return m
BONE=mat('Bone_AgedIvory',(.65,.61,.48),.78)
TOOTH=mat('Teeth_Ivory',(.83,.79,.66),.49)
MOSS=[mat('Moss_'+str(i),c,.95) for i,c in enumerate([(.075,.12,.042),(.15,.20,.065),(.24,.27,.10)])]
STEM=mat('Stems_MutedOlive',(.115,.17,.055),.8)
LEAF=mat('Leaves_Sage',(.18,.28,.13),.8)
PETAL=[mat('Petals_'+n,c,.7) for n,c in [('Ivory',(.9,.88,.75)),('PaleYellow',(.84,.64,.23)),('DustyLavender',(.46,.38,.49))]]
POLLEN=mat('Pollen_Ochre',(.52,.32,.055),.85)
LICHEN=mat('Lichen_GreyViolet',(.37,.34,.39),.95)
CHAIR=mat('Chair_MutedBlue',(.18,.36,.44),.36)
SLIPPER=mat('Slippers_BlueRubber',(.075,.27,.39),.72)
ALL=[BONE,TOOTH,*MOSS,STEM,LEAF,*PETAL,POLLEN,LICHEN,CHAIR,SLIPPER]

def mesh_obj(name,vs,fs,materials,indices=None,col=ASSET,smooth=True):
 me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
 ob=bpy.data.objects.new(name,me);col.objects.link(ob)
 if col==ASSET:ob.parent=root
 for m in materials:me.materials.append(m)
 for i,p in enumerate(me.polygons):p.use_smooth=smooth;p.material_index=indices[i] if indices else 0
 bm=bmesh.new();bm.from_mesh(me)
 bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001)
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();me.update()
 return ob

class Mesh:
 def __init__(self,name):self.name=name;self.v=[];self.f=[];self.mi=[]
 def add(self,v,f,m):
  n=len(self.v);self.v.extend([tuple(a) for a in v]);self.f.extend([tuple(n+i for i in a) for a in f]);self.mi.extend([ALL.index(m)]*len(f))
 def sphere(self,c,r,m,seg=12,rings=8,rot=None):
  c=Vector(c);v=[]
  for j in range(rings+1):
   t=pi*j/rings
   for i in range(seg):
    p=Vector((r[0]*sin(t)*cos(2*pi*i/seg),r[1]*sin(t)*sin(2*pi*i/seg),r[2]*cos(t)))
    v.append(c+(rot@p if rot is not None else p))
  f=[]
  for j in range(rings):
   for i in range(seg):a=j*seg+i;b=j*seg+(i+1)%seg;f.append((a,a+seg,b+seg,b))
  self.add(v,f,m)
 def tube(self,pts,r,m,sides=8):
  pts=[Vector(p) for p in pts];v=[];f=[]
  for j,p in enumerate(pts):
   d=(pts[min(j+1,len(pts)-1)]-pts[max(0,j-1)]).normalized()
   ref=Vector((0,0,1)) if abs(d.z)<.9 else Vector((1,0,0))
   u=d.cross(ref).normalized();w=d.cross(u).normalized();rad=r[j] if isinstance(r,list) else r
   for i in range(sides):v.append(p+rad*(u*cos(i*2*pi/sides)+w*sin(i*2*pi/sides)))
  for j in range(len(pts)-1):
   for i in range(sides):a=j*sides+i;b=j*sides+(i+1)%sides;f.append((a,b,b+sides,a+sides))
  f.append(tuple(range(sides-1,-1,-1)));f.append(tuple((len(pts)-1)*sides+i for i in range(sides)))
  self.add(v,f,m)
 def build(self):return mesh_obj(self.name,self.v,self.f,ALL,self.mi)

def curve_points(pts,steps=5):
 p=[Vector(q) for q in pts];out=[]
 for i in range(len(p)-1):
  a=p[max(i-1,0)];b=p[i];c=p[i+1];d=p[min(i+2,len(p)-1)]
  for j in range(steps):
   t=j/steps
   out.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
 out.append(p[-1]);return out

def long_bone(mb,a,b,r):
 a,b=Vector(a),Vector(b);d=b-a
 pts=[a+d*t for t in [0,.07,.17,.35,.65,.83,.93,1]]
 mb.tube(pts,[r*x for x in [.87,1.22,.85,.60,.59,.85,1.25,.9]],BONE,12)
 rot=d.normalized().to_track_quat('Z','Y').to_matrix()
 for c in [a,b]:mb.sphere(c,(r*1.22,r*.9,r*.85),BONE,12,8,rot)

# Spine and anatomically suggestive rib cage, modeled as curved solids rather than flat strips.
bones=Mesh('Skeleton_Body');ribpaths=[]
for i in range(18):
 z=.57+i*.027; y=.064+.023*sin(i/18*pi)
 bones.sphere((0,y,z),(.027,.025,.014),BONE)
 bones.tube([(-.039,y+.006,z),(0,y+.018,z+.004),(.039,y+.006,z)],.006,BONE)
 bones.tube([(0,y+.014,z),(0,y+.047,z-.01)],.005,BONE)
for side in [-1,1]:
 for i in range(10):
  z=1.025-i*.025;w=[.125,.15,.17,.182,.184,.179,.169,.155,.137,.116][i]
  pts=curve_points([(side*.018,.073,z),(side*w*.66,.087,z+.008),(side*w,.005,z-.008),(side*w*.76,-.103,z-.035),(side*.025,-.132,z-.045)],6)
  if i>7:pts=pts[:int(len(pts)*.81)]
  bones.tube(pts,.0065 if i<7 else .0055,BONE,8);ribpaths.append(pts)
 long_bone(bones,(side*.025,-.075,1.047),(side*.192,-.005,1.039),.012)
 # Scapula: a curved triangular blade with a narrow spine.
 bones.add([(side*.05,.105,1.02),(side*.17,.095,1.01),(side*.11,.12,.887),(side*.10,.123,.982)],[(0,1,3),(1,2,3),(2,0,3),(0,2,1)],BONE)
bones.tube([(0,-.12,1.03),(0,-.142,.98),(0,-.141,.91),(0,-.128,.84)],[.019,.013,.011,.006],BONE,10)

# Open pelvis with paired ilium shells and pubic arches, leaving the central holes open.
for side in [-1,1]:
 v=[];f=[];rows=7;cols=12
 for j in range(rows):
  t=j/(rows-1)
  for k in range(cols):
   a=-1.25+2.5*k/(cols-1)
   x=side*(.038+.09*sin(t*pi*.65)+.017*cos(a))
   y=.028+.065*sin(a)*(1-.22*t);z=.515+.13*t+.012*cos(a)
   v.append((x,y,z))
 for j in range(rows-1):
  for k in range(cols-1):a=j*cols+k;f.append((a,a+1,a+cols+1,a+cols))
 bones.add(v,f,BONE)
 p=curve_points([(side*.09,.012,.555),(side*.112,-.045,.52),(side*.072,-.075,.487),(side*.026,-.068,.501),(side*.025,-.053,.548),(side*.09,.012,.555)],5)
 bones.tube(p,.009,BONE,10)
 long_bone(bones,(side*.105,.0,.54),(side*.145,-.405,.47),.023)
 bones.sphere((side*.145,-.428,.47),(.019,.012,.022),BONE)
 long_bone(bones,(side*.145,-.405,.449),(side*.147,-.463,.105),.016)
 long_bone(bones,(side*.171,-.405,.448),(side*.173,-.457,.11),.008)
 bones.sphere((side*.15,-.465,.085),(.028,.039,.028),BONE)
 # Five metatarsals and articulated toes.
 for j in range(5):
  x=side*(.119+j*.014);end=-.594+.012*j
  long_bone(bones,(x,-.474,.071),(x,end,.042),.0065)
  long_bone(bones,(x,end,.042),(x,end-.028,.035),.005)
  long_bone(bones,(x,end-.028,.035),(x,end-.043,.031),.004)
 # Upper arms, paired radius and ulna, and fingers resting above knees.
 shoulder=(side*.203,-.003,1.018);elbow=(side*.245,-.20,.772);wrist=(side*.173,-.393,.591)
 long_bone(bones,shoulder,elbow,.017)
 long_bone(bones,(side*.247,-.20,.768),(side*.181,-.393,.595),.009)
 long_bone(bones,(side*.231,-.209,.768),(side*.163,-.392,.591),.009)
 for j in range(4):
  x=side*(.139+j*.014)
  long_bone(bones,(side*.172,-.394,.591),(x,-.447,.551),.005)
  long_bone(bones,(x,-.447,.551),(x,-.468,.527),.0045)
  long_bone(bones,(x,-.468,.527),(x,-.473,.505),.0036)
  long_bone(bones,(x,-.473,.505),(x,-.469,.493),.003)
 long_bone(bones,(side*.151,-.415,.57),(side*.114,-.444,.55),.0055)
 long_bone(bones,(side*.114,-.444,.55),(side*.109,-.466,.535),.0045)
body=bones.build()

# Head: smooth cranium with actual Boolean eye and nasal cavities, separate jaw and teeth.
headrot=Matrix.Rotation(math.radians(14),3,'X')
headcenter=Vector((0,-.055,1.205))
def hp(v):return headcenter+headrot@Vector(v)
def ellipsoid_obj(name,loc,scale,mtl,seg=40,rings=24):
 mb=Mesh(name);mb.sphere(loc,scale,mtl,seg,rings);return mb.build()
skull=ellipsoid_obj('Skull_Cranium',(0,0,.025),(.092,.097,.116),BONE)
def apply(ob,mod):
 bpy.context.view_layer.objects.active=ob;ob.select_set(True);bpy.ops.object.modifier_apply(modifier=mod.name);ob.select_set(False)
def boolean(ob,tool,operation):
 mod=ob.modifiers.new('Anatomical cavity','BOOLEAN');mod.operation=operation;mod.solver='EXACT';mod.object=tool
 apply(ob,mod);bpy.data.objects.remove(tool,do_unlink=True)
mid=ellipsoid_obj('FaceMaxilla',(0,-.060,-.043),(.059,.060,.045),BONE)
boolean(skull,mid,'UNION')
for side in [-1,1]:
 cheek=ellipsoid_obj('Cheek',(side*.063,-.061,-.023),(.026,.037,.026),BONE,24,16)
 boolean(skull,cheek,'UNION')
rem=skull.modifiers.new('Unify skull','REMESH');rem.mode='VOXEL';rem.voxel_size=.0032;rem.use_smooth_shade=True;apply(skull,rem)
smooth=skull.modifiers.new('Soft bone contours','SMOOTH');smooth.factor=.6;smooth.iterations=4;apply(skull,smooth)
for side in [-1,1]:
 cut=ellipsoid_obj('EyeSocketTool',(side*.039,-.087,.002),(.029,.061,.029),BONE,32,20)
 boolean(skull,cut,'DIFFERENCE')
# Triangular nasal aperture through the upper jaw.
v=[(-.014,-.16,-.056),(.014,-.16,-.056),(0,-.16,-.022),(-.014,-.035,-.056),(.014,-.035,-.056),(0,-.035,-.022)]
cut=mesh_obj('NoseTool',v,[(0,2,1),(3,4,5),(0,1,4,3),(1,2,5,4),(2,0,3,5)],[BONE])
boolean(skull,cut,'DIFFERENCE')
skull.data.transform(Matrix.Translation(headcenter)@headrot.to_4x4())
for p in skull.data.polygons:p.use_smooth=True
jaw=Mesh('Skull_JawAndTeeth')
localjaw=curve_points([(-.067,.008,-.042),(-.066,-.015,-.105),(-.044,-.072,-.117),(0,-.092,-.119),(.044,-.072,-.117),(.066,-.015,-.105),(.067,.008,-.042)],6)
jaw.tube([hp(q) for q in localjaw],.009,BONE,10)
for side in [-1,1]:
 jaw.tube([hp((side*.069,-.005,-.033)),hp((side*.081,-.039,-.018)),hp((side*.066,-.075,-.025))],.007,BONE,10)
for level in [-.076,-.102]:
 for j in range(12):
  a=-1.15+j*2.3/11;x=.047*sin(a);y=-.073-.031*cos(a)
  jaw.sphere(hp((x,y,level)),(.0054,.006,.008),TOOTH,10,6,headrot)
jaw.build()

# Rebuild the reference's narrow curved plastic chair as a continuous solid shell.
profile=curve_points([(-.30,.455,0),(-.18,.427,0),(0,.43,0),(.15,.48,0),(.23,.64,0),(.26,.83,0),(.245,1.035,0)],4)
v=[];f=[];nx=14
for j,p in enumerate(profile):
 y,z=p.x,p.y;width=.25*(1-.09*j/(len(profile)-1))
 for i in range(nx+1):
  u=2*i/nx-1;v.append((u*width,y,z+.025*u*u))
for j in range(len(profile)-1):
 for i in range(nx):a=j*(nx+1)+i;f.append((a,a+1,a+nx+2,a+nx+1))
chair=mesh_obj('Chair_CurvedShell',v,f,[CHAIR])
sub=chair.modifiers.new('Shell smooth','SUBSURF');sub.levels=1;apply(chair,sub)
sol=chair.modifiers.new('Plastic thickness','SOLIDIFY');sol.thickness=.013;apply(chair,sol)
bev=chair.modifiers.new('Rounded shell rim','BEVEL');bev.width=.004;bev.segments=2;apply(chair,bev)
legs=Mesh('Chair_TaperedLegs')
for x in [-.195,.195]:
 for y in [-.18,.15]:legs.tube([(x*1.17,y*1.35,.015),(x,y,.445)],[.011,.019],CHAIR,12)
legs.build()

# Geometric daisies, closed buds, small leaves, lichen rosettes and hanging filaments.
flowers=Mesh('Flowers_PetalsAndPollen');stems=Mesh('Flowers_StemsAndLeaves');moss=Mesh('Growth_MossAndLichen');threads=Mesh('Growth_HangingMycelium')
def leaf(base,direction,length=.025):
 base=Vector(base);d=Vector(direction).normalized();u=d.cross(Vector((0,0,1)))
 if u.length<.01:u=Vector((1,0,0))
 u.normalize();middle=base+d*length*.48
 stems.add([base,middle+u*length*.21,middle+Vector((0,0,length*.10)),base+d*length,middle-u*length*.21],[(0,1,2),(1,3,2),(3,4,2),(4,0,2)],LEAF)
def flower(base,height,seed,petal_index=0):
 rr=random.Random(seed);base=Vector(base);lean=Vector((rr.uniform(-.5,.5),rr.uniform(-.5,.5),1))
 end=base+lean*height
 pts=[base,base+lean*height*.35+Vector((.012,0,0)),base+lean*height*.7,end]
 stems.tube(curve_points(pts,4),[.0013*(1-.5*i/12) for i in range(13)],STEM,5)
 for j in [.3,.55]:leaf(base+lean*height*j,(rr.uniform(-1,1),rr.uniform(-1,1),rr.uniform(.1,.7)),rr.uniform(.018,.035))
 normal=Vector((rr.uniform(-.5,.5),rr.uniform(-.7,.15),1)).normalized();rot=normal.to_track_quat('Z','Y').to_matrix()
 radius=rr.uniform(.008,.014);petals=rr.randint(7,10)
 for j in range(petals):
  a=2*pi*j/petals;local=Vector((radius*.76*cos(a),radius*.76*sin(a),0))
  rmat=rot@Matrix.Rotation(a,3,'Z')
  flowers.sphere(end+rot@local,(radius*.68,radius*.25,.0014),PETAL[petal_index],8,4,rmat)
 flowers.sphere(end+normal*.001,(radius*.32,radius*.32,.0028),POLLEN,10,5,rot)
 for j in range(4):
  a=j*pi/2;flowers.sphere(end+rot@Vector((radius*.19*cos(a),radius*.19*sin(a),.003)),(.001,.001,.001),PETAL[1],6,4)

def moss_patch(c,r=.02,n=10):
 for i in range(n):
  p=Vector(c)+Vector((random.uniform(-r,r),random.uniform(-r*.7,r*.7),random.uniform(-r*.25,r*.25)))
  s=random.uniform(.003,.009);moss.sphere(p,(s,s*.8,s*.52),random.choice(MOSS),8,4)
  if i%3==0:
   for j in range(3):
    a=j*2*pi/3;moss.sphere(p+Vector((s*cos(a),s*sin(a),.001)),(s*.7,s*.5,.0015),LICHEN,8,4)
def filament(start,length,seed):
 rr=random.Random(seed);start=Vector(start);phase=rr.uniform(0,6);pts=[]
 for i in range(17):
  t=i/16;pts.append(start+Vector((.006*sin(phase+t*5)*t,.007*sin(t*7+phase)*t,-length*t)))
 threads.tube(pts,[.0011*(1-.75*i/16) for i in range(17)],STEM,5)
 for j in [3,6,9,12]:leaf(pts[j],(.4*sin(j),.35*cos(j),-.3),rr.uniform(.006,.013))

for i in range(23):
 a=random.uniform(0,2*pi);r=random.uniform(.009,.060);base=hp((r*cos(a),r*sin(a),.025+.116*math.sqrt(max(0,1-(r/.092)**2))))
 flower(base,random.uniform(.06,.19),100+i,0 if i%5 else 1);moss_patch(base,.009,4)
for i in range(28):
 side=random.choice([-1,1]);idx=random.randrange(len(ribpaths));p=random.choice(ribpaths[idx][8:])
 if p.y>-.04:p.y=-.04
 flower(p,random.uniform(.05,.14),300+i,0 if i%7 else 2)
 moss_patch(p,.012,7)
for side in [-1,1]:
 for i in range(8):
  p=Vector((side*random.uniform(.17,.21),random.uniform(-.05,.01),random.uniform(1.01,1.04)))
  moss_patch(p,.015,8)
  if i<4:flower(p,random.uniform(.04,.09),500+i+(side+1)*20,0)
 for i in range(9):
  t=i/9;p=Vector((side*(.24-.07*t),-.2-.19*t,.77-.18*t))
  moss_patch(p,.010,7)
for i in range(60):
 p=Vector((random.uniform(-.13,.13),random.uniform(-.13,-.045),random.uniform(.65,.91)))
 filament(p,random.uniform(.16,.43),800+i)
 if i%3==0:moss_patch(p,.012,5)
for side in [-1,1]:
 for i in range(12):filament((side*.16+random.uniform(-.025,.025),-.425+random.uniform(-.02,.02),.57),random.uniform(.09,.24),1000+i+(side+1)*10)
for i in range(14):
 p=Vector((random.uniform(-.13,.13),random.uniform(-.12,.04),.56));moss_patch(p,.015,7)
flowers.build();stems.build();moss.build();threads.build()

# Separate pair of simple blue slide sandals in front of the figure.
slides=Mesh('Slippers_Pair')
for x in [-.125,.125]:
 slides.sphere((x,-.83,.023),(.045,.10,.019),SLIPPER,24,8)
 v=[];f=[]
 for j in range(7):
  y=-.86+j*.054/6
  for i in range(13):
   t=pi*i/12;v.append((x+.044*cos(t),y,.032+.039*sin(t)))
 for j in range(6):
  for i in range(12):a=j*13+i;f.append((a,a+1,a+14,a+13))
 slides.add(v,f,SLIPPER)
sl=slides.build();sol=sl.modifiers.new('Rubber strap thickness','SOLIDIFY');sol.thickness=.004;apply(sl,sol)

# Useful component grouping and standalone flower sample for reuse.
for ob in ASSET.objects:
 if ob.type=='MESH':
  # Remove unused material slots to keep exported primitives and draw calls bounded.
  used=sorted({p.material_index for p in ob.data.polygons});old=list(ob.data.materials)
  ids=[used.index(p.material_index) for p in ob.data.polygons]
  ob.data.materials.clear()
  for k in used:ob.data.materials.append(old[k])
  for p,i in zip(ob.data.polygons,ids):p.material_index=i
  ob['asset_role']='chair' if ob.name.startswith('Chair') else 'slippers' if ob.name.startswith('Slipper') else 'growth' if ob.name.startswith(('Growth','Flowers')) else 'skeleton'

# Preview studio with a tiled wall and floor: separate collection, excluded from model files.
TILE=mat('PREVIEW_Tile',(.30,.39,.39),.52);GROUT=mat('PREVIEW_Grout',(.095,.13,.13),.8)
def box(name,loc,scale,m,col=STAGE,bevel=0):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.scale=scale
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 for c in list(o.users_collection):c.objects.unlink(o)
 col.objects.link(o);o.data.materials.append(m)
 if bevel:q=o.modifiers.new('Edge bevel','BEVEL');q.width=bevel;q.segments=2;apply(o,q)
 return o
box('Preview_Floor',(0,-.5,-.035),(5,5,.06),GROUT)
box('Preview_Wall',(0,.43,1.15),(5,.06,2.4),GROUT)
# Compact individual geometry in a single preview mesh.
tv=[];tf=[]
def tilequad(p,normal,size):
 p=Vector(p);u=Vector((1,0,0));w=Vector((0,1,0)) if normal=='Z' else Vector((0,0,1));a=len(tv)
 tv.extend([p+u*dx*size+w*dy*size for dx,dy in [(-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5)]])
 tf.append((a,a+1,a+2,a+3))
for i in range(-10,11):
 for j in range(-12,3):tilequad((i*.22,j*.22,0),'Z',.216)
 for j in range(11):tilequad((i*.22,.395,j*.22+.11),'Y',.216)
mesh_obj('Preview_TileFaces',tv,tf,[TILE],col=STAGE,smooth=False)
world=bpy.data.worlds.new('PreviewWorld');world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.30,.40,.44,1);world.node_tree.nodes['Background'].inputs[1].default_value=.27;scene.world=world
def aim(o,target):o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
for name,loc,power,size,color in [('Key',(-2.3,-2.1,3),110,2,(.78,.88,1)),('Fill',(2,-1,1.8),45,1.5,(.72,.87,1)),('Rim',(1,.2,2.7),90,1,(1,.91,.72))]:
 d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size;d.color=color
 o=bpy.data.objects.new(name,d);STAGE.objects.link(o);o.location=loc;aim(o,(0,-.1,.8))
def camera(name,loc,target,lens=55):
 d=bpy.data.cameras.new(name);d.lens=lens;o=bpy.data.objects.new(name,d);STAGE.objects.link(o);o.location=loc;aim(o,target);return o
cam=camera('Camera_Hero',(1.85,-3.2,1.65),(0,-.16,.76),59)
close=camera('Camera_HeadDetail',(.64,-1.4,1.5),(0,-.06,1.11),69)
scene.camera=cam;scene.render.engine='CYCLES';scene.cycles.samples=48;scene.cycles.use_denoising=True
scene.cycles.max_bounces=6
try:
 pref=bpy.context.preferences.addons['cycles'].preferences;pref.compute_device_type='OPTIX';pref.get_devices()
 for d in pref.devices:d.use=(d.type=='OPTIX')
 scene.cycles.device='GPU'
except Exception as e:print('GPU fallback:',e)
scene.view_settings.view_transform='AgX'
scene.render.resolution_x=1200;scene.render.resolution_y=1400;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.shading.type='MATERIAL'

# Only mesh prop components are exported. No preview lights, floor, walls or cameras.
bpy.ops.object.select_all(action='DESELECT')
for o in ASSET.objects:o.select_set(True)
bpy.context.view_layer.objects.active=body
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,'Skeleton_Bloom.glb'),export_format='GLB',use_selection=True,export_apply=True,export_animations=False,export_cameras=False,export_lights=False)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT,'Skeleton_Bloom.fbx'),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False,mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'Skeleton_Bloom.blend'))
meshes=[o for o in ASSET.objects if o.type=='MESH'];tri=0
for o in meshes:o.data.calc_loop_triangles();tri+=len(o.data.loop_triangles)
stats={'units':'metres','forward_blender':'-Y','static_not_rigged':True,'mesh_objects':len(meshes),'triangles':tri,'materials':len({m.name for o in meshes for m in o.data.materials}),'components':[{'name':o.name,'vertices':len(o.data.vertices),'triangles':len(o.data.loop_triangles),'role':o['asset_role']} for o in meshes]}
with open(os.path.join(OUT,'model_stats.json'),'w') as f:json.dump(stats,f,indent=2)
print('MODEL_EXPORT_COMPLETE',json.dumps(stats),flush=True)
scene.render.filepath=os.path.join(OUT,'preview_full.png');bpy.ops.render.render(write_still=True)
scene.camera=close;scene.render.resolution_x=1300;scene.render.resolution_y=1100;scene.render.filepath=os.path.join(OUT,'preview_detail.png');bpy.ops.render.render(write_still=True)
print('SKELETON_BLOOM_COMPLETE',flush=True)
