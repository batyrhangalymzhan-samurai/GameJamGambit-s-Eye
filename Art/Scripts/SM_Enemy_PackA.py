"""Blender -b -P Art/Scripts/SM_Enemy_PackA.py. +Y looks up the ribbon at the player."""
from math import sin, cos, pi, tau
from pathlib import Path
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import horse_art as H

# Role names also identify the shared Ride Surface materials in PackA.
COLORS = dict(Slate='51749B', Ink='171227', Iris='FFB632', Bone='FFF2CE', Oil='191524',
              Rift='7950FF', Wake='3BEEFF', Pale='BBCFE9', Velvet='3D386B', Silver='D6E6FF',
              Coal='373346', Lava='FF5612', Flare='FFBA1C', Walnut='773920', Brass='EBA548',
              Maw='55132F', Tongue='D65487')


def ring(n):
    return [tau*i/n for i in range(n)]


class Part(H.MeshBuilder):
    def tube(self, points, radii, role, n=5):
        H.add_tube(self, points, radii, n, role, cap_start=role, end_cap=role,
                   tip=len(radii)<len(points))

    def orb(self, centre, radii, role, n=8, rings=3):
        start = len(self.verts)
        profile = [(sin(pi*i/(rings+1)), -cos(pi*i/(rings+1))) for i in range(rings+2)]
        H.add_lathe(self, profile, n, [role]*(rings+1))
        for i in range(start,len(self.verts)):
            self.verts[i] = Vector(centre)+self.verts[i]*Vector(radii)

    def prism(self, contour, offset, role):
        front = [self.vert(p) for p in contour]
        back = [self.vert(Vector(p)+Vector(offset)) for p in contour]
        self.face(front,role)
        self.face(back[::-1],role)
        for i in range(len(front)):
            self.face((front[i-1],front[i],back[i],back[i-1]),role)

    def box(self, centre, half, role):
        x,y,z = centre
        w,d,h = half
        self.prism([(x+i*w,y+j*d,z-h) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],
                   (0,0,2*h),role)

    def aim(self, first, centre, tilt):
        matrix = Matrix.Translation(Vector(centre)) @ Matrix.Rotation(tilt,4,'X')
        self.transform(range(first,len(self.verts)),matrix)


def eyes(m, sep, y, z, color, size, slits=True):
    for s in [-1,1]:
        x=s*sep
        m.orb((x,y,z),(size,.67*size,.86*size),color,8,2)
        if slits:
            m.orb((x,y+.52*size,z),(.14*size,.17*size,.68*size),'Ink',4,2)
            m.orb((x+.12*size,y+.63*size,z+.24*size),(.105*size,)*3,'Bone',5,1)


def boggle():
    m,oil,r = Part(),Part(),Part()
    m.tube([(0,-.14,.18),(0,-.13,.32),(0,-.06,.50),(0,.035,.61)],
           [.10,.125,.155,.081],'Slate',8)
    for s in [-1,1]:
        m.tube([(s*.06,-.12,.27),(s*.267,.018,.172),(s*.29,-.10,.066),(s*.31,.047,.041)],
               [.081,.059,.038,.042],'Slate',6)
        m.tube([(s*.12,-.05,.50),(s*.248,.04,.29),(s*.20,.279,.095),(s*.195,.28,.047)],
               [.07,.050,.046,.058],'Slate',7)
        for i in [-1,0,1]:
            x = s*(.20+i*.037)
            m.tube([(x,.28,.066),(x,.365,.042),(x-s*.023,.39,.065)],[.018,.015],'Slate',4)
    start=len(m.verts)
    m.orb((0,0,.008),(.19,.15,.18),'Slate',10,5)
    m.orb((0,.081,-.080),(.142,.081,.081),'Slate')
    for s in [-1,1]:
        m.tube([(s*.144,0,.005),(s*.224,-.002,.043),(s*.32,-.014,.107)],
               [.074,.046],'Slate')
        m.tube([(s*.172,.045,.012),(s*.28,.018,.084)],[.027],'Maw',4)
        m.tube([(s*.024,.151,.034),(s*.099,.125,.093),(s*.143,.09,.047)],
               [.024,.027],'Slate')
    eyes(m,.087,.132,.014,'Iris',.050)
    m.tube([(0,.116,.021),(0,.206,-.029),(0,.215,-.067)],[.047,.038],'Slate',7)
    grin=[(i*.035,.159-.0037*i*i,-.090+.003*i*i) for i in range(-4,5)]
    m.tube(grin,[.003,.017,.024,.025,.026,.025,.024,.017,.003],'Ink',4)
    for x,y,z in grin[1:-1]:
        m.tube([(x,y+.021,z+.013),(x,y+.025,z-.013)],[.016],'Bone',4)
    m.aim(start,(0,.016,.679),.61)
    contour=[]
    for a in ring(22):
        w = 1+.09*sin(5*a)+.053*cos(8*a)
        contour.append((.367*w*cos(a), .157+.242*w*sin(a),0))
    oil.prism(contour,(0,0,.017),'Oil')
    for i,color in enumerate(('Wake','Rift')):
        points=[]
        for j in range(17):
            a=j*.31+i*pi
            w=.035+j*.005
            points.append((w*cos(a),0,w*sin(a)))
        r.tube(points,[.004+.014*sin(pi*j/17) for j in range(16)],color,3)
    r.aim(0,(0,0,0),.65)
    return dict(Body=m,Pool=oil,Portal=r)


def quickling():
    m,wind = Part(),Part()
    m.tube([(0,-.08,.30),(-.043,.015,.51),(-.073,.046,.65)],[.092,.143,.079],'Velvet',8)
    m.tube([(.054,-.071,.31),(.151,-.004,.21),(.227,.019,.053),(.212,.145,.028)],
           [.066,.045,.037,.024],'Pale')
    m.tube([(-.057,-.07,.30),(-.147,.135,.225),(-.11,-.13,.16),(-.099,-.202,.108)],
           [.066,.051,.03],'Pale')
    for s in [-1,1]:
        m.tube([(s*.047,-.03,.364),(s*.13,-.16,.275),(s*.204,-.34,.172)],
               [.085,.07],'Velvet')
        elbow=(s*.24,-s*.094,.47)
        hand=(s*.302,.08-s*.148,.391)
        m.tube([(s*.085-.041,.02,.55),elbow,hand],[.042,.04,.034],'Pale')
        m.tube([elbow,hand],[.05,.04],'Velvet')
        # Silver cuffs, pointed pauldrons and wind-torn tails of the cloak.
        m.tube([elbow,Vector(elbow).lerp(Vector(hand),.14)],[.053,.052],'Silver',6)
        m.tube([(s*.09,.01,.524),(s*.156,.01,.525),(s*.209,-.045,.57)],
               [.064,.061],'Velvet')
        m.tube([(s*.139,.01,.529),(s*.153,.01,.529)],[.063,.062],'Silver',6)
        m.tube([(s*.057,-.022,.37),(s*.167,-.123,.298),(s*.268,-.349,.288)],
               [(.061,.036),(.055,.031)],'Velvet')
        m.orb(hand,(.051,.056,.052),'Pale',6,2)
        start=len(m.verts)
        m.tube([(0,0,-.09),(0,0,.073)],[.019,.017],'Ink')
        m.tube([(-.065,0,.05),(0,0,.068),(.065,0,.05)],[.009,.017,.009],'Silver',4)
        m.tube([(0,0,.06),(s*.009,0,.146),(s*.034,0,.234),(s*.089,0,.318)],
               [(.038,.013),(.037,.012),(.021,.008)],'Silver',4)
        m.aim(start,hand, .46 if s==1 else -2.40)
        for i in range(2):
            wind.tube([(s*.095,-.061,.44-i*.12),(s*.233,-.206,.401-i*.12),
                       (s*.282,-.335,.43-i*.12),(s*.391,-.48,.45-i*.12)],
                      [.004,.019,.011],'Wake',3)
    m.tube([(0,-.051,.35),(0,-.044,.375)],[.111,.111],'Silver',8)
    m.orb((0,.07,.349),(.031,.02,.037),'Wake',4,1)
    start=len(m.verts)
    m.orb((0,0,0),(.18,.165,.193),'Velvet',10,4)
    m.tube([(0,-.09,.096),(0,-.208,.152)],[.076],'Velvet')
    m.orb((0,.124,-.022),(.116,.076,.133),'Pale',8,4)
    for s in [-1,1]:
        m.tube([(s*.125,.027,.01),(s*.195,.005,.11),(s*.26,-.045,.257)],[.043,.034],'Pale')
        m.tube([(0,.159,.116),(s*.107,.136,.074),(s*.128,.112,-.04),(s*.06,.111,-.141)],
               [.018,.014,.011],'Silver',4)
        m.tube([(s*.011,.191,.015),(s*.093,.164,.06)],[.015],'Ink',4)
        m.tube([(s*.169,.039,.082),(s*.237,-.018,.19)],[.017],'Velvet',4)
    eyes(m,.051,.184,-.005,'Wake',.026)
    m.tube([(0,.183,.003),(0,.226,-.047)],[.024],'Pale',4)
    m.tube([(-.055,.179,-.057),(0,.191,-.076),(.041,.181,-.072)],[.003,.007],'Ink',4)
    m.aim(start,(-.074,.03,.728),.58)
    return dict(Body=m,Wake=wind)


def crust(m, pos, size, n=6, rings=2):
    # Inset a raised basalt plate into each lava facet, leaving molten seams.
    first=len(m.faces)
    start=len(m.verts)
    m.orb(pos,size,'Lava',n,rings)
    for i in range(start+1,len(m.verts)-1):
        offset=m.verts[i]-Vector(pos)
        offset.rotate(Matrix.Rotation(.14*sin(i*3.17),3,'Z'))
        offset.z += .095*size[2]*cos(i*7.28)
        m.verts[i]=offset+Vector(pos)
    for face in m.faces[first:]:
        points=[m.verts[i] for i in face]
        c=sum(points,Vector())/len(points)
        outward=(c-Vector(pos)).normalized()
        edge=[m.vert(c+.91*(p-c)+outward*.004) for p in points]
        m.face(edge[::-1],'Coal')
        top=m.vert(c+outward*.024)
        for j in range(len(edge)):
            m.face((edge[j-1],edge[j],top),'Coal')


def magmin():
    m,fire,blast = Part(),Part(),Part()
    crust(m,(0,-.036,.381),(.264,.198,.264),7,3)
    for s in [-1,1]:
        m.tube([(s*.286,0,.483),(s*.374,-.064,.676)],[.063],'Coal',5)
        crust(m,(s*.149,.018,.157),(.113,.128,.144),5)
        crust(m,(s*.306,.031,.416),(.111,.15,.198),5)
        crust(m,(s*.327,.202,.271),(.136,.136,.151),5)
        for i in [-1,0,1]:
            x=s*.161+i*.054
            m.tube([(x,.071,.071),(x,.203,.005)],[.033],'Coal',4)
        for x,y,z in [(s*.307,.026,.574),(s*.129,-.083,.687),(s*.403,.16,.355)]:
            m.tube([(x,y,z),(x+s*.026,y-.015,z+.085),(x-.023*s,y,z+.171)],
                   [.046,.027],'Flare',4)
    start=len(m.verts)
    crust(m,(0,0,0),(.207,.163,.182),8,3)
    eyes(m,.09,.148,.014,'Flare',.038,False)
    for s in [-1,1]:
        m.tube([(s*.024,.158,.027),(s*.099,.138,.090),(s*.169,.077,.119)],
               [.023,.044],'Coal',5)
    m.orb((0,.142,-.066),(.137,.051,.042),'Flare',8,2)
    for i in range(-2,3):
        x=i*.048
        m.tube([(x,.179,-.033),(x,.193,-.066)],[.022],'Coal',4)
    m.aim(start,(0,.078,.605),.60)
    for a in ring(7):
        points=[(d*cos(a+b),d*sin(a+b),.012) for d,b in [(0,0),(.22,.29),(.33,.16),(.47,.28)]]
        fire.tube(points,[.011,.012,.009],'Lava',3)
    # Low jagged cone of lava inside the expanding spray.
    peak=blast.vert((0,0,.13))
    skirt=[blast.vert((.42*w*cos(a),.42*w*sin(a),.018))
           for a,w in zip(ring(18),[1,.72,.92,.68,.89,.63]*3)]
    blast.face(skirt[::-1],'Lava')
    for i in range(len(skirt)):
        blast.face((skirt[i-1],skirt[i],peak),'Lava')
    for a in ring(10):
        blast.tube([(.21*cos(a),.21*sin(a),.012),(.455*cos(a),.455*sin(a),.204)],[.038],'Flare',4)
    return dict(Body=m,Embers=fire,Burst=blast)


def mimic():
    m,lid,throat,fangs,tongue = [Part() for _ in range(5)]
    m.box((0,-.064,.129),(.35,.238,.129),'Walnut')
    for h in [.031,.244]:
        m.box((0,-.064,h),(.363,.248,.025),'Brass')
    for x in [-.291,.291]:
        m.box((x,-.064,.134),(.031,.244,.12),'Brass')
    for x in [-.294,.294]:
        for z in [.051,.207]:
            m.orb((x,.182,z),(.013,.009,.013),'Brass',6,1)
        for a in [pi*.23,pi*.5,pi*.77]:
            lid.orb((x,.24+.252*cos(a),.019+.20*sin(a)),(.014,.013,.012),'Brass',6,1)
    for a in [pi*.21,pi*.42,pi*.63,pi*.84]:
        lid.box((0,.24+.239*cos(a),.019+.188*sin(a)),(.259,.003,.003),'Ink')
    for z in [.102,.167]:
        m.box((0,.174,z),(.341,.002,.004),'Ink')
    # Local origin of lid and upper fangs is the rear hinge.
    for x,w,role in [(-.35,.70,'Walnut'),(-.324,.064,'Brass'),(.26,.064,'Brass')]:
        r=.24 if role=='Walnut' else .252
        arc=[(x,.24+r*cos(pi*j/10),.019+.79*r*sin(pi*j/10)) for j in range(11)]
        lid.prism(arc,(w,0,0),role)
    lid.box((0,.24,.017),(.363,.245,.017),'Brass')
    lid.box((0,.491,0),(.067,.021,.071),'Brass')
    lid.orb((0,.514,.016),(.018,.004,.021),'Ink',6,2)
    lid.box((0,.513,-.014),(.01,.003,.02),'Ink')
    fangs.box((0,.235,0),(.323,.204,.014),'Maw')
    throat.box((0,-.064,.267),(.325,.209,.016),'Maw')
    throat.orb((0,-.179,.364),(.293,.117,.131),'Maw',8,3)
    for i in range(-4,5):
        x=i*.07
        length=.13 if abs(i)==3 else .079+(i%2)*.019
        fangs.tube([(x,.409,-.006),(x,.403,-length*.41),(x,.373,-length)],[.030,.025],'Bone',6)
        if abs(i)>=2:
            throat.tube([(x,.113,.278),(x,.105,.28+length*.74)],[.030],'Bone',5)
    for s in [-1,1]:
        for j in range(3):
            throat.tube([(s*.284,.041-j*.08,.274),(s*.26,.02-j*.08,.339)],[.025],'Bone',4)
        m.tube([(s*.35,-.16,.167),(s*.377,-.15,.115),(s*.377,.03,.115),
                (s*.35,.04,.167)],[.014]*4,'Brass',4)
    for i in [-1,0,1]:
        start=len(throat.verts)
        throat.orb((0,0,0),(.054,.033,.047),'Iris',7,2)
        throat.orb((0,.03,0),(.009,.009,.032),'Ink',4,2)
        throat.orb((.006,.039,.013),(.006,)*3,'Bone',5,1)
        throat.aim(start,(i*.119,-.096,.447-abs(i)*.037),.66)
    tongue.tube([(0,-.07,.327),(0,.096,.361),(.013,.219,.325),(.051,.269,.19),
                 (.054,.337,.115),(.006,.396,.106),(-.058,.404,.146),(-.071,.39,.205)],
                [.073,.077,.069,.061,.048,.034,.023],'Tongue',8)
    return dict(Body=m,Lid=lid,Throat=throat,Fangs=fangs,Tendril=tongue)


def export(name,builder):
    H.reset_scene(name)
    H.THEMES[H.DEFAULT_THEME].update({role: ('#'+rgb,.35) for role,rgb in COLORS.items()})
    root=bpy.data.objects.new(name,None)
    bpy.context.collection.objects.link(root)
    parts=[]
    for key,m in builder().items():
        obj=m.build(key,parent=root,smooth=True)
        if key == 'Portal':
            obj.location=(.342,-.21,.41)
        if key in ('Lid','Fangs'):
            obj.location=(0,-.304,.269)
        bm=bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
        bm.to_mesh(obj.data)
        bm.free()
        for poly in obj.data.polygons:
            if m.roles[poly.material_index] in ('Coal','Brass','Walnut','Silver'):
                poly.use_smooth=False
        parts.append(obj)
    bpy.context.view_layer.update()
    bottom=min((o.matrix_world@v.co).z for o in parts for v in o.data.vertices)
    for obj in parts:
        obj.location.z -= bottom
        H.bake_ao(obj,distance=.135,samples=48,ground_z=0)
    H.report(name,parts,(1,1500))
    assert H.tri_count(parts)<=1500, name
    points=[o.matrix_world@v.co for o in parts for v in o.data.vertices]
    assert max(max(abs(v.x),abs(v.y)) for v in points)<=.501, name
    H.export_fbx([root],name+'.fbx')


if __name__ == '__main__':
    H.MODELS_DIR=str(Path(H.MODELS_DIR)/'Enemies')
    for name,builder in [('Boggle',boggle),('Quickling',quickling),('Magmin',magmin),('MimicChest',mimic)]:
        export('SM_Enemy_'+name,builder)
