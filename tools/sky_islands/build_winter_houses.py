"""Regenerate the two snow-country houses with Blender in background mode."""
from pathlib import Path
import random
from math import sin, cos, tau
import bpy

out = Path(__file__).resolve().parents[2] / 'Assets/Art/SkyKit'
bpy.ops.wm.read_factory_settings(use_empty=True)
materials = {name: bpy.data.materials.new(name) for name in
             ('Freestone', 'Dove', 'Plaster', 'Slate', 'Clay', 'Cedar', 'Gold', 'Boot', 'Snow',
              'HearthBrick', 'RussetBrick', 'FiredBrick', 'ChimneySmoke')}


class House:
    def __init__(self, seed):
        self.rng = random.Random(seed)
        self.points, self.faces, self.colors = [], [], []

    def solid(self, points, faces, color):
        offset = len(self.points)
        self.points.extend(points)
        self.faces.extend([tuple(offset+i for i in face) for face in faces])
        self.colors.extend([color]*len(faces))

    def block(self, x, y, z, w, d, h, color, bevel=.04):
        # Dimensions are full widths; z is the base. Chamfer the four stone corners.
        a, b = w/2, d/2
        k = min(bevel, a*.32, b*.32)
        ring = [(-a+k,-b),(a-k,-b),(a,-b+k),(a,b-k),(a-k,b),(-a+k,b),(-a,b-k),(-a,-b+k)]
        points = [(x+u,y+v,z+t) for t in (0,h) for u,v in ring]
        faces = [tuple(reversed(range(8))),tuple(range(8,16))]
        faces += [(i,(i+1)%8,8+(i+1)%8,8+i) for i in range(8)]
        self.solid(points,faces,color)

    def gable(self, x,y,w,d,eave,rise,base,color):
        pts = [(x+u,y+v,z) for v in (-d/2,d/2)
               for u,z in [(-w/2,base),(w/2,base),(w/2,eave),(0,eave+rise),(-w/2,eave)]]
        self.solid(pts,[(0,1,2,3,4),(9,8,7,6,5)]+
                   [(i,i+5,5+(i+1)%5,(i+1)%5) for i in range(5)],color)

    def roof(self, x,y,w,d,eave,rise):
        over=.22
        for h,coat,pad,col in [(0,.14,0,'Slate'),(.145,.16,.025,'Snow')]:
            for side in (-1,1):
                edge=w/2+over+pad
                ends=[(0,eave+rise+h),(side*edge,eave-rise*(over+pad)/(w/2)+h)]
                points=[(x+u,y+v,z+t) for t in (0,coat)
                        for u,z in ends for v in (-d/2-over-pad,d/2+over+pad)]
                faces=[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]
                self.solid(points,faces if side>0 else [f[::-1] for f in faces],col)

    def walls(self,x,y,w,d,eave,rise,brick):
        self.gable(x,y,w,d,eave,rise,-.24,'Dove')
        rows=round(eave/(.27 if brick else .36))
        height=eave/rows
        for row in range(rows):
            palette=('HearthBrick','RussetBrick','HearthBrick','FiredBrick') if brick and row>=2 else ('Freestone','Dove','Freestone')
            for side in (-1,1):
                for front,length in [(True,w),(False,d)]:
                    cursor=-length/2
                    while cursor<length/2-.001:
                        span=self.rng.uniform(.39,.68) if brick else self.rng.uniform(.53,.84)
                        if cursor==-length/2 and row%2: span*=.63
                        if length/2-cursor<span+.25:span=length/2-cursor
                        mid=cursor+span/2
                        self.block(x+(mid if front else side*w/2),y+(side*d/2 if front else mid),
                                   row*height,span-.024 if front else .11,.11 if front else span-.024,
                                   height-.028,self.rng.choice(palette))
                        cursor+=span
        self.roof(x,y,w,d,eave,rise)

    def window(self,x,y,z,face='front'):
        def trim(dx,depth,dz,w,d,h,mat):
            if face in ('left','right'):
                self.block(x+depth*(1 if face=='left' else -1),y+dx,z+dz,d,w,h,mat)
            else:self.block(x+dx,y+depth*(1 if face=='front' else -1),z+dz,w,d,h,mat)
        trim(0,0,0,.78,.16,.90,'Cedar')
        trim(0,-.095,.10,.56,.06,.68,'Gold')
        trim(0,-.135,.10,.055,.04,.68,'Cedar')
        trim(0,-.135,.43,.57,.04,.055,'Cedar')
        trim(0,-.03,-.07,.92,.26,.12,'Freestone')

    def attic_vent(self,x,y,z):
        self.block(x,y,z,.47,.13,.55,'Freestone')
        self.block(x,y-.075,z+.07,.32,.06,.40,'Boot')
        for dz in (.14,.25,.36):
            self.block(x,y-.115,z+dz,.34,.06,.045,'Cedar')

    def door(self,x,y):
        self.block(x,y,0,.94,.24,1.74,'Freestone')
        self.block(x,y-.13,0,.72,.09,1.53,'Cedar')
        self.block(x+.20,y-.19,.74,.08,.07,.08,'Gold')
        self.block(x,y-.22,-.07,1.12,.56,.17,'Slate')

    def chimney(self,x,y,base,top):
        self.block(x,y,base,.57,.58,top-base,'Clay')
        for z in [base+.36,top-.55,top-.29]:
            self.block(x,y,z,.62,.63,.09,'Freestone')
        self.block(x,y,top-.12,.77,.75,.16,'Slate')
        self.block(x,y,top+.04,.73,.72,.075,'Snow')
        self.block(x,y,top+.116,.40,.36,.015,'Boot')
        # Stagger the puffs downwind. Unequal lobes give the plume a soft,
        # broken contour while each puff stays a closed, flat-shaded mesh.
        drift=-1 if x>0 else 1
        last_top=top+.131
        for i,r in enumerate((.15,.19,.23,.27,.31,.34)):
            # Measure the clear gap between the actual puff surfaces.
            bottom=last_top+.075+.115*i
            dz=bottom+r-top
            last_top=top+dz+.94*r
            dx=.26*(dz-.27)
            dy=.08*dx
            points=[];faces=[]
            for h,w,phase in [(-.76,.55,.1),(-.12,1,.36),(.58,.81,.05)]:
                for j in range(7):
                    a=tau*j/7+phase
                    radius=r*w*self.rng.uniform(.93,1.07)
                    points.append((x+dx*drift+cos(a)*radius*1.18,y+dy+sin(a)*radius,top+dz+h*r))
            points.extend([(x+dx*drift,y+dy,top+dz-r),(x+dx*drift+.10*r,y+dy,top+dz+r*.94)])
            for j in range(7):
                k=(j+1)%7
                faces.extend([(21,k,j),(j,k,k+7,j+7),(j+7,k+7,k+14,j+14),(j+14,k+14,22)])
            self.solid(points,faces,'ChimneySmoke')

    def export(self,name):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.points,[],self.faces)
        for mat in materials.values():mesh.materials.append(mat)
        indices={k:i for i,k in enumerate(materials)}
        for f,c in zip(mesh.polygons,self.colors):f.material_index=indices[c]
        mesh.update()
        obj=bpy.data.objects.new(name,mesh)
        bpy.context.collection.objects.link(obj)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active=obj
        bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,bake_anim=False,
                                 apply_scale_options='FBX_SCALE_ALL')


small=House(391)
small.walls(0,0,3.1,2.7,2.05,1.10,False)
small.door(-.53,-1.43)
small.window(.80,-1.44,.78)
small.window(1.62,.15,.82,'right')
small.window(-1.62,-.12,.82,'left')
small.window(.15,1.43,.83,'back')
small.attic_vent(0,-1.40,2.16)
small.chimney(.79,.44,2.27,3.73)
small.export('WinterStoneCottage')

large=House(148)
large.walls(-.65,.15,3.8,3.85,3.5,1.55,True)
large.walls(1.56,-.40,1.98,2.85,2.13,.85,False)
large.door(-.64,-1.85)
for x in (-1.86,.57):
    for z in (.64,2.29):large.window(x,-1.86,z)
large.window(1.62,-1.91,.76)
large.window(2.62,-.40,.85,'right')
large.window(1.32,.95,2.35,'right')
for z in (.72,2.30):
    large.window(-2.62,-.70,z,'left')
    large.window(-2.62,.94,z,'left')
    large.window(-.65,2.15,z,'back')
large.attic_vent(-.65,-1.83,3.79)
large.chimney(-1.42,.86,4.02,5.68)
large.export('WinterBrickHall')

