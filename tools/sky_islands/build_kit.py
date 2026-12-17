"""Run with blender -b --factory-startup -P tools/sky_islands/build_kit.py."""
import bpy
import math
from pathlib import Path
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
out = root / "Assets/Art/SkyKit"
out.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete()
palette = {}
def paint(name, color):
    if name not in palette:
        mat = bpy.data.materials.new(name)
        mat.diffuse_color = (*color, 1)
        palette[name] = mat
    return palette[name]

wood = paint('Cedar', (.30,.135,.063))
skin = paint('Skin', (.92,.59,.38))
cream = paint('Ivory', (.95,.83,.58))
navy = paint('Boot', (.10,.13,.18))
silk = paint('Silk', (.08,.42,.51))
slate = paint('Slate', (.32,.39,.43))
snow = paint('Snow', (.81,.92,.98))
grass = paint('Leaf', (.18,.48,.13))
light = paint('Bud', (.44,.65,.16))
amber = paint('Amber', (.91,.32,.055))
gold = paint('Gold', (.98,.61,.095))
parts = []
exported = []
def shape(kind, at, scale, mat, sides=8):
    if kind=='rock':
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, location=at)
    elif kind=='box':
        bpy.ops.mesh.primitive_cube_add(size=2,location=at)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=1, radius2=.72 if kind=='post' else 0, depth=2,location=at)
    o=bpy.context.object
    o.scale=scale
    o.data.materials.append(mat)
    parts.append(o)
    return o
def join_parts(name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join()
    obj=bpy.context.object
    obj.name=name
    bpy.context.scene.cursor.location=(0,0,0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    parts.clear()
    return obj

def export(name, upper=None):
    obj=join_parts('LowerBody' if upper else name)
    if upper:
        upper.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,add_leaf_bones=False,bake_anim=False,apply_scale_options='FBX_SCALE_ALL')
    exported.append(name)
    obj.location.x=len(exported)*8
    if upper:
        upper.location.x=obj.location.x

for name, foliage, tip in [('Grove',grass,light),('Maple',amber,gold)]:
    shape('post',(0,0,1.25),(.28,.32,1.25),wood)
    for x,y,z,r,m in [(-.72,.1,2.5,1.15,foliage),(.8,-.12,2.9,1.25,foliage),(0,.1,3.75,1.38,tip)]:
        shape('rock',(x,y,z),(r,r*.92,r),m)
    export(name)
shape('post',(0,0,.7),(.24,.26,.7),wood)
for z,r in [(1.7,1.35),(2.6,1.05),(3.35,.72)]:
    shape('cone',(0,0,z),(r,r,.96),grass)
    shape('cone',(0,0,z+.22),(r*.82,r*.82,.78),snow)
export('Fir')
for x,y,z,r in [(-.6,0,.32,.72),(.4,.1,.5,.95),(.9,-.55,.21,.39)]:
    shape('rock',(x,y,z),(r,r*.8,r*.77),slate)
export('Crag')
for x,y,z in [(0,0,.3),(.32,.05,.4),(-.22,.13,.24)]:
    shape('post',(x,y,z/2),(.035,.035,z/2),grass)
    shape('rock',(x,y,z),(.14,.14,.08),cream)
export('Flowers')
shape('box',(0,0,1.2),(1.5,1.1,1.2),cream)
roof=shape('cone',(0,0,3.05),(2.55,1.98,.85),wood,4)
roof.rotation_euler.z=math.pi/4
shape('box',(0,-1.11,.85),(.42,.04,.85),wood)
for x in [-.95,.95]: shape('box',(x,-1.11,1.45),(.27,.045,.37),silk)
export('Lodge')
# Both rigid pieces pivot at the seat. Unity leans only the upper piece.
shape('post',(0,0,.28),(.235,.16,.31),silk)
shape('rock',(0,0,.77),(.17,.155,.21),skin)
shape('rock',(0,0,.92),(.205,.19,.145),silk)
shape('box',(0,-.14,.89),(.173,.11,.025),navy)
upper=join_parts('UpperBody')
shape('rock',(0,0,-.025),(.205,.132,.087),cream)
for sign in [-1,1]:
    hip=Vector((sign*.14,0,.015))
    knee=Vector((sign*.38,-.22,-.235))
    heel=Vector((sign*.39,-.115,-.57))
    thigh=shape('rock',(hip+knee)/2,(.14,.14,.285),cream)
    thigh.rotation_euler=(hip-knee).to_track_quat('Z','Y').to_euler()
    boot=shape('post',(heel+knee)/2,(.092,.11,.20),navy)
    boot.rotation_euler=(knee-heel).to_track_quat('Z','Y').to_euler()
    shape('rock',(sign*.39,-.20,-.57),(.105,.18,.095),navy)
export('Jockey',upper)
# Landmark silhouettes and small scenery clusters share the same palette.
def beam(a,b,width,mat):
    a,b=Vector(a),Vector(b)
    obj=shape('box',(a+b)/2,(width,width,(b-a).length/2),mat)
    obj.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
    return obj

shape('post',(0,0,2.65),(1.4,1.4,2.65),cream,9)
shape('cone',(0,0,5.85),(1.65,1.65,.85),wood,9)
shape('box',(0,-1.15,1),(.46,.22,.97),wood)
for k in range(4):
    a=.42+k*math.pi/2
    dx,dz=math.cos(a),math.sin(a)
    beam((0,-1.40,4.3),(dx*3.15,-1.4,4.3+dz*3.15),.075,wood)
    panel=shape('box',(dx*2.1-dz*.18,-1.45,4.3+dz*2.1+dx*.18),(.24,.055,.94),cream)
    panel.rotation_euler.y=math.pi/2-a
shape('rock',(0,-1.53,4.3),(.28,.23,.28),slate)
export('Windmill')

for sign in (-1,1):
    for i in range(4):
        shape('box',(sign*1.5,0,.31+i*.61),(.45,.57,.29),slate)
    shape('box',(sign*1.5,0,.12),(.59,.69,.14),slate)
for k in range(9):
    a=k*math.pi/8
    o=shape('box',(1.51*math.cos(a),0,2.26+1.51*math.sin(a)),(.31,.58,.37),slate)
    o.rotation_euler.y=math.pi/2-a
for x in (-1.52,1.4):
    shape('rock',(x,-.26,2.3),(.54,.53,.22),grass)
export('StoneArch')

for x,y,z,r in [(-.6,0,.43,.66),(.1,.08,.68,.92),(.7,-.12,.38,.58)]:
    shape('rock',(x,y,z),(r,r*.82,r*.76),grass)
for k in range(7):
    a=k*2.4
    shape('rock',(.85*math.cos(a),.56*math.sin(a),.78+.19*math.sin(a*2)),(.12,.12,.13),amber)
export('BerryBush')
for k in range(4):
    a=k*2.4
    o=shape('cone',(.46*math.cos(a),.35*math.sin(a),.6+k*.1),(.22,.24,.72+k*.08),snow,5)
    o.rotation_euler.y=math.cos(a)*.24
shape('rock',(0,0,.20),(.96,.72,.31),slate)
export('IceSpire')
for x,y,z,r in [(-.64,0,.45,.49),(.41,0,.45,.5),(-.1,0,1.24,.45)]:
    shape('box',(x,y,z),(r,.66,r*.88),gold)
    for off in [-.36,.36]:shape('box',(x,y+off,z),(r+.012,.033,r*.9),wood)
beam((-1.25,-.4,0),(-.82,-.4,1.72),.046,wood)
export('HayBales')
for x,y in [(-.5,.2),(.48,-.1),(0,.55)]:
    o=shape('post',(x,y,.64),(.36,.36,.64),wood,9)
    for z in [.3,.98]:shape('post',(x,y,z),(.367,.367,.064),slate,9)
export('Barrels')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'tools/sky_islands/SkyKit.blend'))
