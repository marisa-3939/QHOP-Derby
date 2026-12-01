"""Blender background build of the editable meadow kit and its FBX models."""
import bpy, math, random
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[2]
out=root/'Assets/Art/MeadowKingdom'
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(702)
parts=[]
def material(name,hexval):
    mat=bpy.data.materials.new(name)
    mat.diffuse_color=(*[int(hexval[i:i+2],16)/255 for i in (0,2,4)],1)
    return mat
bark=material('Walnut','896044'); moss=material('Moss','649c3b');leaf=material('Canopy','86b344');lime=material('Sunleaf','abce48')
cream=material('Plaster','fff0c8');tile=material('Clay','be5237'); shade=material('Recess','4d6473'); brass=material('Ochre','e9b25a')
stone=material('Freestone','d3c4ad'); dove=material('Dove','aca8a1'); linen=material('Linen','fff2d6');ice=material('CloudPearl','f2f7ff')
def primitive(kind,p,size,mat,n=8):
    if kind=='ico':bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=n,location=p)
    elif kind=='box':bpy.ops.mesh.primitive_cube_add(size=2,location=p)
    else:bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=1,radius2={'spire':0,'drum':1,'taper':.68}[kind],depth=2,location=p)
    o=bpy.context.object;o.scale=size;o.data.materials.append(mat);parts.append(o);return o
def blob(p,size,mat,irregular=.15,smooth=False):
    o=primitive('ico',p,size,mat,2)
    for v in o.data.vertices:v.co*=rng.uniform(1-irregular,1+irregular)
    o.rotation_euler=(rng.uniform(-.23,.23),rng.uniform(-.32,.32),rng.uniform(-3,3))
    for poly in o.data.polygons:poly.use_smooth=smooth
    return o
def limb(a,b,r,mat=bark,taper=True):
    a,b=Vector(a),Vector(b)
    o=primitive('taper' if taper else 'box',(a+b)/2,(r,r,(a-b).length/2),mat,7);o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
def join_at(objects,name,pivot):
    bpy.ops.object.select_all(action='DESELECT')
    for p in objects:p.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join()
    o=objects[0];o.name=name
    bpy.context.scene.cursor.location=pivot;bpy.ops.object.origin_set(type='ORIGIN_CURSOR');bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    return o

def finish(name,sails_start=None):
    if sails_start is None:
        o=join_at(parts,name,(0,0,0))
    else:
        rotor=join_at(parts[sails_start:],'Sails',(0,-1.83,4.95))
        o=join_at(parts[:sails_start],name,(0,0,0))
        rotor.parent=o
        rotor.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,bake_anim=False,apply_scale_options='FBX_SCALE_ALL')
    o.location.x=sum(obj.parent is None for obj in bpy.context.scene.objects)*17;parts.clear()
for name,ht,crowns in [
 ('CrookedOak',4.5,[(-1.7,.3,3.4,1.8),(.2,.15,4.8,2.2),(1.6,-.5,4,1.5),(-.5,-.9,4.1,1.5)]),
 ('SilverPoplar',6.6,[(-.45,0,3.9,1.2),(.35,.2,5.4,1.3),(.62,.1,6.6,.86)]),
 ('OrchardPear',3.7,[(-1.25,.22,2.75,1.1),(.5,.32,3.15,1.38),(.15,-.72,3.9,1.2)]),
 ('WindOak',4.2,[(-.45,.1,3.3,1.42),(1,.3,4.25,1.95),(2.6,-.25,3.95,1.13)])]:
    joint=(.38,-.08,ht*.44)
    limb((0,0,0),joint,.34 if 'Oak' in name else .20)
    for k,(x,y,z,r) in enumerate(crowns):
        limb(joint,(x,y,z),.19 if k%2 else .24)
        blob((x,y,z),(r*1.14,r*.91,r*(1.43 if 'Poplar' in name else .85)),[moss,leaf,lime,leaf][k],.12)
    for k in range(4):
        a=rng.random()*6.28;limb((math.cos(a)*.75,math.sin(a)*.75,.055),(.08,0,.65),.14)
    finish(name)
for name in ['WeatheredBoulder','SplitLedge','PebbleFan']:
    for i in range({'WeatheredBoulder':3,'SplitLedge':4,'PebbleFan':6}[name]):
        r=1.3 if i==0 else rng.uniform(.22,.87)
        blob((rng.uniform(-1.4,1.2),rng.uniform(-.75,.7),r*.39),(r*rng.uniform(.9,1.5),r*.83,r*(.55 if name=='SplitLedge' else .87)),rng.choice([stone,dove]),.23)
    finish(name)
for i in range(9):
    x,y=rng.uniform(-.8,.8),rng.uniform(-.5,.5);z=rng.uniform(.13,.42)
    limb((x,y,0),(x+.04,y,z),.019,moss)
    for k in range(5):
        a=k*math.tau/5;blob((x+.09*math.cos(a),y+.09*math.sin(a),z),(.084,.067,.032),linen,.05)
    primitive('ico',(x,y,z+.019),(.052,.052,.037),brass,1)
finish('DaisyBank')
# Tower mill, timber trim, casement windows and canvas sails.
primitive('taper',(0,0,2.65),(1.95,1.85,2.65),cream,12)
primitive('spire',(0,0,6.13),(1.82,1.76,1.15),tile,10)
primitive('box',(0,-1.72,.91),(.47,.175,.91),bark)
for x,z in [(-.92,2),(.51,3.25)]:
    primitive('box',(x,-1.48,z),(.26,.11,.42),shade)
    limb((x,-1.62,z-.43),(x,-1.62,z+.43),.027,linen,False)
sails_start=len(parts)
for k in range(4):
    a=.6+k*math.pi/2; dx,dz=math.cos(a),math.sin(a)
    limb((0,-1.83,4.95),(dx*3.9,-1.83,4.95+dz*3.9),.084,bark,False)
    panel=primitive('box',(2.47*dx-.28*dz,-1.86,4.95+2.47*dz+.28*dx),(.34,.05,1.35),linen);panel.rotation_euler.y=math.pi/2-a
    for u in [1.35,2.03,2.71,3.43]:
        limb((dx*u,-1.94,4.95+dz*u),(dx*u-dz*.60,-1.94,4.95+dz*u+dx*.60),.024,bark,False)
blob((0,-2,4.95),(.28,.19,.28),brass,.08)
finish('MillOfAlder',sails_start)
def tower(x,y,h,r,roof=True):
    primitive('drum',(x,y,h/2),(r,r,h/2),stone,11)
    for z,w in [(.35,1.18),(h-.35,1.10),(h,1.17)]:
        primitive('drum',(x,y,z),(r*w,r*w,.18),cream,11)
    for a in [0,2.1,4.2]:
        q=primitive('box',(x+math.sin(a)*r*.98,y-math.cos(a)*r*.98,h*.70),(.14,.09,.40),shade);q.rotation_euler.z=a
    if roof:
        primitive('spire',(x,y,h+r*1.15),(r*1.32,r*1.32,r*1.30),tile,9)
        limb((x,y,h+r*2.4),(x,y,h+r*3.3),.042,brass)
        primitive('box',(x+.36,y,h+r*3.1),(.38,.035,.15),tile)
def arch(x,y,z,r,w,depth):
    for k in range(11):
        a=(k+.5)*math.pi/11
        q=primitive('box',(x+r*math.cos(a),y,z+r*math.sin(a)),(r*.147,depth,w),stone if k%3 else cream);q.rotation_euler.y=math.pi/2-a
for x,h,r in [(-3.6,8,1.36),(3.6,9,1.25),(-1.1,12.7,1.38)]: tower(x,2 if h>10 else 0,h,r)
arch(0,0,3.6,2.4,.46,.75)
for x in [-2.38,2.38]:primitive('box',(x,0,1.85),(.56,.75,1.85),stone)
primitive('box',(0,0,6.5),(2.9,.8,.57),cream)
for x in range(-3,4):primitive('box',(x,0,7.30),(.26,.78,.37),stone)
finish('CrownGate')
for x in [-4,0,4]:primitive('box',(x,0,1.20),(.43,.79,1.2),stone)
for x in [-2,2]:arch(x,0,2.35,1.61,.42,.79)
primitive('box',(0,0,4.37),(4.54,.91,.32),stone)
for y in [-.86,.86]:primitive('box',(0,y,4.89),(4.50,.12,.24),cream)
finish('OldAqueduct')
for i in range(8):
    a=i*2.4; r=rng.uniform(.94,1.65)
    blob((i*.73-2.6,math.sin(a)*.68,.4+math.sin(i*.48)*.65),(r*1.32,r,r*.87),ice,.06,True)
finish('Cumulus')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'tools/sky_islands/MeadowKingdom.blend'))
