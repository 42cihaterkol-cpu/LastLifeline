"""
Last Lifeline: "Kabuk" tarzi modullerin uretimi (kokpit, 6 modul, kapali enkaz, kenetlenme baglantisi, siluet ikonlari).

Calistirma (Blender 5.x veya `pip install bpy`):
    blender --background --python Tools/Blender/build_shell_modules.py -- <proje klasoru>
Yazdigi yerler: Assets/_Project/Models/Wagon_*.fbx, Resources/Wagons/{Wagon_Closed,Docking_Link}.fbx,
Resources/Hud/Silhouette_*.png. Unity'de malzemeler .fbx.meta icindeki eslesmeyle baglanir (Materials/Wagons).

Eksen: burun = -Y, yukari = +Z (Unity'de burun +Z). Metre. Modul y = -1.2 .. 1.2, araligi 2.5.
Kural: normal modellerde sari ve turuncu kullanilmaz; sari yalniz arizali modulundur.
Oyun kodunun bekledigi yerler: itici agzi x +-0.53, z -0.235, y 0.62 (TrainThrusters); yakit agzi z 0.57, tam orta (FuelHose);
tamir kiskaci x 0.47-0.65, z >= 0, |y| 0.22-0.62 bos kalir, kanatlar bunun altindadir (RepairArm); taret pivotlari
(0,0,0.187) ve (0,-0.117,0.398) (ModuleView).
"""
import math
import os
import sys

import bpy  # bmesh ve mathutils bundan sonra bulunur
import bmesh
from mathutils import Matrix, Vector

# kisa ad -> Unity malzemesi (Materials/Wagons/Wagon_<ad>.mat), renk, parilti
MATERIALS = {
    "W": ("Mat_Hull_OffWhite", (.80, .82, .86), 1.0), "G": ("Mat_Panel_WarmGrey", (.58, .60, .65), .80),
    "N": ("Mat_Module_Navy", (.12, .19, .36), .50), "D": ("Mat_Chassis_DarkSlate", (.22, .245, .29), .42),
    "T": ("Mat_BioCryo_Cyan", (.08, .42, .48), .72), "L": ("Mat_Module_Glass", (.03, .07, .13), .36),
    "I": ("Mat_Passenger_WarmWindow", (.45, .55, .62), 1.0),
}
W, G, N, D, T, L, I = (MATERIALS[k][0] for k in "WGNDTLI")


class M:
    def __init__(s): s.bm=bmesh.new(); s.mats=[]
    def mi(s,m):
        if m not in s.mats: s.mats.append(m)
        return s.mats.index(m)
    def _fin(s,faces,mat,bev=0,edges=None):
        i=s.mi(mat)
        bmesh.ops.recalc_face_normals(s.bm,faces=faces)
        for f in faces: f.material_index=i
        if bev:
            es=list({e for f in faces for e in f.edges if len(e.link_faces)==2 and e.calc_face_angle(0)>.6})
            r=bmesh.ops.bevel(s.bm,geom=es,offset=bev,segments=1,affect='EDGES',profile=.5,clamp_overlap=True)
            for f in r['faces']: f.material_index=i
    def loft(s,secs,mat,bev=0,closed=True):
        rows=[[s.bm.verts.new(p) for p in sec] for sec in secs]; F=[]; n=len(rows[0])
        for a,b in zip(rows,rows[1:]):
            for k in range(n): F.append(s.bm.faces.new((a[k],a[(k+1)%n],b[(k+1)%n],b[k])))
        if closed: F+= [s.bm.faces.new(rows[0]),s.bm.faces.new(rows[-1])]
        s._fin(F,mat,bev)
    def prism(s,prof,y0,y1,mat,bev=0): s.loft([[(x,y,z) for x,z in prof] for y in (y0,y1)],mat,bev)
    def prismx(s,prof,x0,x1,mat,bev=0): s.loft([[(x,y,z) for y,z in prof] for x in (x0,x1)],mat,bev)
    def box(s,c,d,mat,bev=0,rot=None):
        P=[(-1,-1),(1,-1),(1,1),(-1,1)]; R=rot or Matrix.Identity(3); C=Vector(c)
        s.loft([[C+R@Vector((px*d[0]/2,py*d[1]/2,z*d[2]/2)) for px,py in P] for z in (-1,1)],mat,bev)
    def tube(s,rings,mat,axis='y',c=(0,0,0),seg=14,closed=True,rot0=.5):
        """rings: [(konum, yaricap)]"""
        secs=[]
        for t,r in rings:
            q=[]
            for k in range(seg):
                a=2*math.pi*(k+rot0)/seg; u,v=r*math.cos(a),r*math.sin(a)
                p={'y':(u,t,v),'z':(u,v,t),'x':(t,u,v)}[axis]; q.append((c[0]+p[0],c[1]+p[1],c[2]+p[2]))
            secs.append(q)
        s.loft(secs,mat,0,closed)
    def bell(s,y0,y1,r0,r1,c,seg,outer,inner,glow):
        """Ici gorunen can: dis yuzey, ic yuzey, parlayan dip"""
        t=.018; ym=y0+(y1-y0)*.45; rm=r0+(r1-r0)*.62
        s.tube([(y0,r0),(ym,rm),(y1,r1),(y1,r1-t),(ym,rm-t),(y0+.03,r0-t)],outer,'y',c,seg)
        yg=y0+(y1-y0)*.35; rg=r0+(r1-r0)*.5-t
        s.tube([(yg,rg),(yg+.012,rg)],glow,'y',c,seg)
    def obj(s,name):
        me=bpy.data.meshes.new(name); bmesh.ops.triangulate(s.bm,faces=s.bm.faces); s.bm.to_mesh(me); s.bm.free()
        for m in s.mats: me.materials.append(bpy.data.materials[m])
        o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o)
        for p in me.polygons: p.use_smooth=True
        me.set_sharp_from_angle(angle=math.radians(24)); return o


def octo(hw,z0,z1,c): return [(-hw+c,z0),(hw-c,z0),(hw,z0+c),(hw,z1-c),(hw-c,z1),(-hw+c,z1),(-hw,z1-c),(-hw,z0+c)]
R=lambda a,ax:Matrix.Rotation(math.radians(a),3,ax)
E=1.2
def pods(m,mat=D):
    for s in(-1,1):
        c=(s*.53,0,-.235)
        m.tube([(-.62,.05),(-.52,.0978),(.42,.0978),(.52,.08),(.62,.08)],mat,'y',c,10)
        m.tube([(.608,.06),(.626,.06)],T,'y',c,10)
        for y in(-.35,.3): m.box((s*.45,y,-.19),(.16,.18,.10),G)
def grips(m,x=.494,z=.035):
    for s in(-1,1):
        for y in(-.42,.42): m.box((s*x,y,z),(.02,.40,.07),G)
def ridge_dome(m,x,y,z,r,sq=1):
    m.tube([(z-.03,r+.035),(z+.03,r+.035),(z+.045,r+.01)],N,'z',(x,y,0),16)
    m.tube([(z+.03,r),(z+.03+r*.42*sq,r*.92),(z+.03+r*.75*sq,r*.68),(z+.03+r*.95*sq,r*.34),(z+.03+r*sq,r*.08)],T,'z',(x,y,0),16)
    for a in(0,90):
        q=R(a+45,'Z'); P=[(-1.04,0),(-.95,.45),(-.70,.80),(-.3,1.02),(.3,1.02),(.70,.80),(.95,.45),(1.04,0)]
        sec=[]
        for u,h in P: 
            o=Vector((x,y,z+.03)); sec.append([o+q@Vector((u*r*k,w,h*r*k*sq)) for k,w in((1.03,-.014),(1.03,.014),(.9,.014),(.9,-.014))])
        m.loft(sec,W)
def gun():
    y=M(); y.tube([(.19,.31),(.235,.29)],D,'z',(0,0,0),16)
    for s in(-1,1):
        y.prismx([(-.20,.235),(.27,.235),(.34,.42),(.20,.62),(-.08,.62),(-.33,.40)],*sorted((s*.215,s*.335)),W,.03)
        y.box((s*.343,-.02,.40),(.016,.24,.05),N)
    y.prismx([(-.10,.235),(.24,.235),(.32,.34),(.28,.50),(.08,.545),(-.06,.47)],-.215,.215,N)
    y.box((0,.10,.555),(.15,.17,.075),G,.015); y.box((0,.01,.56),(.10,.02,.045),T)
    g=M(); g.tube([(-.205,.085),(.205,.085)],D,'x',(0,-.117,.398),10)
    for s in(-1,1):
        q=(s*.105,0,.398); g.box((s*.105,-.25,.398),(.15,.26,.15),G,.02)
        g.tube([(-.74,.042),(-.34,.05)],W,'y',q,10); g.tube([(-.86,.068),(-.72,.068)],N,'y',q,10); g.tube([(-.70,.058),(-.665,.058)],T,'y',q,10)
    return [y.obj('Turret_Yaw_Body'),g.obj('Gun_Pitch_Body')]
def wing(m,pts,z,mat,edge=True,x0=.5):
    for s in(-1,1):
        m.loft([[(s*x,y,zz) for x,y in pts] for zz in(z-.02,z+.02)],mat)
        if edge:
            a,b=Vector((*pts[1],0)),Vector((*pts[2],0)); d=b-a; c=(a+b)/2
            m.box((s*c.x,c.y,z),(.022,d.length,.05),T,0,Matrix.Rotation(-s*math.atan2(d.x,d.y),3,'Z'))
# ============ B: KABUK — tek parca, keskin kenarli zirh govde ============
UP=[(.60,-.09),(.60,-.045),(.49,.02),(.46,.22),(.28,.41)]
def upsec(y,k=1,h=1,z0=-.09,top=None):
    r=[(x*k,y,z0+(z-z0)*h) for x,z in(top or UP)]; return r+[(-x,yy,z) for x,yy,z in reversed(r)]
def B_belly(m,y0=-E,y1=E):
    m.prism([(-.44,-.10),(-.36,-.28),(-.28,-.32),(.28,-.32),(.36,-.28),(.44,-.10)],y0,y1,N)
    for s in(-1,1): m.box((s*.602,0 if y0==-E else (y0+y1)/2,-.067),(.014,y1-y0,.024),T)
    pods(m,N)
def B_seam(m):
    pass
def B_shell(m,parts=((-E,E),),stripe=True):
    for a,b in parts: m.loft([upsec(a),upsec(b)],W)
    B_seam(m); grips(m,.49,.045)
    if stripe:
        for a,b in parts: m.box((0,(a+b)/2,.41),(.17,b-a,.016),N)
def B_line(m,ys,mat=N,w=.012):
    for y in ys: m.loft([[(x*1.003,yy,z+.002) for x,_,z in upsec(0)] for yy in(y-w/2,y+w/2)],mat)
def slope(s,t,o):  # sirt egimi uzerinde nokta
    a=Vector((.46,0,.22)); b=Vector((.28,0,.41)); d=b-a; n=Vector((d.z,0,-d.x)).normalized(); p=a+d*t+n*o; return s*p.x,p.z
def patch(m,s,t0,t1,y0,y1,mat,h=.012):
    m.loft([[(slope(s,t,o)[0],y,slope(s,t,o)[1]) for t,o in((t0,-.01),(t1,-.01),(t1,h),(t0,h))] for y in(y0,y1)],mat)
def B_Hull():
    m=M()
    m.loft([[(x,y,z) for x,z in((-a,-.10),(a,-.10),(b,c),(-b,c))] for y,a,b,c in((-1.10,.10,.07,-.16),(-.55,.36,.28,-.30),(-.2,.44,.32,-.32),(1.2,.44,.32,-.32))],N)
    m.loft([upsec(-1.32,.06,.12),upsec(-1.02,.36,.36),upsec(-.55,.80,.80),upsec(-.20,1,1),upsec(E)],W)
    top=[(.42,.20),(.34,.34),(.19,.545)]
    f=lambda y,k,h:[(x*k,y,.18+(z-.18)*h) for x,z in top]+[(-x*k,y,.18+(z-.18)*h) for x,z in reversed(top)]
    m.loft([f(-.62,.45,.25),f(-.16,1,1),f(.42,1,1),f(1.05,.62,.62)],W)
    wing(m,[(.40,-.70),(.92,-.05),(.92,.14),(.56,.20)],-.067,W)
    # tek parca kanopi
    m.loft([[(-.12,-.72,.17),(.12,-.72,.17),(.10,-.72,.215),(-.10,-.72,.215)],[(-.30,-.36,.30),(.30,-.36,.30),(.17,-.38,.43),(-.17,-.38,.43)],[(-.35,-.12,.34),(.35,-.12,.34),(.195,-.14,.565),(-.195,-.14,.565)]],L)
    for s in(-1,1):
        m.loft([[(s*.60*k,y,z) for y,z,k in((0,0,0),)] and [(s*a,y,-.075),(s*(a+.014),y,-.075),(s*(a+.014),y,-.045),(s*a,y,-.045)] for y,a in((-1.0,.225),(-.55,.483),(-.2,.60),(E,.60))],T)
        # geriye supuruk kanatciklar
        m.loft([[(s*.30,.45,.40),(s*.35,.45,.36),(s*.35,1.10,.36),(s*.30,1.10,.40)],[(s*.50,.88,.665),(s*.525,.88,.65),(s*.525,1.18,.65),(s*.50,1.18,.665)]],N)
        m.box((s*.513,1.03,.668),(.03,.28,.016),T)
        for y in(.0,.2): m.loft([[(s*(.345-(z-.34)*.73+o),yy,z) for z,o in((.38,-.02),(.38,.012),(.48,.012),(.48,-.02))] for yy in(y-.07,y+.07)],L)
    m.tube([(.53,.155),(.558,.155)],N,'z',(0,.03,0),14); m.tube([(.545,.10),(.570,.10)],T,'z',(0,0,0),14)
    grips(m,.49,.045); pods(m,N)
    return[m.obj('Hull')]
def B_BioCargo():
    m=M(); B_belly(m); B_shell(m,stripe=False)
    m.box((0,0,.41),(.50,1.96,.02),N)
    for y in(-.64,0,.64): ridge_dome(m,0,y,.40,.255,.78)
    for s in(-1,1):
        for y in(-.32,.32): patch(m,s,.25,.75,y-.10,y+.10,G)
        for y in(-.64,0,.64): patch(m,s,.3,.62,y-.16,y+.16,T)
    return[m.obj('Bio')]
def B_Passenger():
    m=M(); B_belly(m); B_shell(m)
    for s in(-1,1):
        patch(m,s,.14,.86,-1.0,1.0,L)
        for i in range(9): patch(m,s,.28,.72,-.93+i*.2106,-.93+i*.2106+.165,I,.02)
        m.box((s*.482,0,.13),(.012,.24,.16),G)
    m.loft([[(x*k,y,.40+h) for x,h in((-.17,0),(.17,0),(.13,.09),(-.13,.09))] for y,k in((-.80,.7),(-.62,1),(.62,1),(.80,.7))],W)
    for y in(-.36,0,.36): m.box((0,y,.492),(.15,.24,.014),I)
    return[m.obj('Pass')]
def B_Freight():
    m=M(); B_belly(m)
    for a,b in((-E,-1.02),(1.02,E)): m.loft([upsec(a),upsec(b)],W)
    B_seam(m)
    m.prism([(-.60,-.09),(.60,-.09),(.60,-.045),(.46,.03),(-.46,.03),(-.60,-.045)],-1.02,1.02,W); m.box((0,0,.06),(.80,2.04,.08),D)
    # ambar: govde kesitini tamamlayan uc dev sandik
    cs=[(-.455,.085),(.455,.085),(.455,.27),(.31,.475),(-.31,.475),(-.455,.27)]
    for i,y in enumerate((-.68,0,.68)):
        m.prism(cs,y-.295,y+.295,W,.016); o=G
        for e in(-1,1):
            m.loft([[(x*1.012,yy,z+.006*(z>.1)) for x,z in cs] for yy in sorted((y+e*.295,y+e*.245))],N)
            for k in(-.10,.10): m.box((e*.456,y+k*1.0,.175),(.016,.15,.13),o)
        m.box((0,y,.478),(.44,.36,.016),o); m.box((0,y,.487),(.30,.05,.014),W if o==G else G); m.box((.20,y-.10,.488),(.07,.09,.014),T)
    for y in(-1.0,-.34,.34,1.0):                                      # kelepce kaburgalari
        q=[(-.485,.02),(-.485,.28),(-.325,.51),(.325,.51),(.485,.28),(.485,.02),(.44,.02),(.44,.26),(.30,.455),(-.30,.455),(-.44,.26),(-.44,.02)]
        for (a,b) in((0,1),(1,2),(2,3),(3,4),(4,5)):
            ia={0:11,1:10,2:9,3:8,4:7,5:6}; m.loft([[(q[j][0],yy,q[j][1]) for j in(a,b,ia[b],ia[a])] for yy in(y-.035,y+.035)],D)
        for s in(-1,1): m.box((s*.405,y,.41),(.05,.085,.11),T,0,R(-s*38,'Y'))
    grips(m,.49,.045); return[m.obj('Freight')]
def B_Turret():
    m=M(); B_belly(m)
    lo=[(.60,-.09),(.60,-.045),(.49,.02),(.46,.12),(.40,.165)]
    m.loft([upsec(-E),upsec(-1.10),upsec(-.94,top=lo),upsec(.94,top=lo),upsec(1.10),upsec(E)],W)
    B_seam(m); grips(m,.49,.045)
    m.tube([(.12,.40),(.172,.40),(.186,.37)],N,'z',(0,0,0),20); m.tube([(.17,.345),(.192,.345)],T,'z',(0,0,0),20)
    for s in(-1,1):
        m.box((s*.20,.70,.20),(.30,.34,.13),N,.02); m.box((s*.20,.70,.268),(.20,.05,.012),T); m.box((s*.22,-.70,.18),(.26,.30,.06),G,.012)
    return[m.obj('Turret_Body')]+gun()
def B_FuelCryo():
    m=M(); B_belly(m)
    for a,b in((-E,-.98),(.98,E)): m.loft([upsec(a),upsec(b)],W)
    B_seam(m); m.prism([(-.60,-.09),(.60,-.09),(.60,-.045),(.49,.03),(.42,.09),(-.42,.09),(-.49,.03),(-.60,-.045)],-1.0,1.0,W)
    for x,z,r in((-.245,.235,.215),(.245,.235,.215)):                 # govdeye gomulu uzun tanklar
        c=(x,0,z); m.tube([(-.98,.12),(-.90,r),(.90,r),(.98,.12)],W,'y',c,14)
        for y in(-.78,-.26,.26,.78): m.tube([(y-.03,r+.012),(y+.03,r+.012)],N,'y',c,14)
        for y in(-.52,0,.52):
            m.box((x+(.09 if x>0 else -.09),y,z+r-.012),(.09,.36,.03),T,0,R(24 if x>0 else -24,'Y'))
    m.box((0,0,.38),(.09,1.9,.06),G,.015)
    grips(m,.49,.045); return[m.obj('Cryo')]
def B_Thruster():
    m=M(); B_belly(m)
    m.loft([upsec(-E),upsec(-.45),upsec(.05,1,.62),upsec(E,1,.55)],W)
    grips(m,.49,.045)
    wing(m,[(.56,-.85),(1.02,.18),(1.02,.46),(.56,.52)],-.067,W); wing(m,[(.60,-.45),(.90,.20),(.90,.36),(.60,.40)],-.060,N,False)
    m.box((0,-.82,.41),(.17,.74,.016),N)
    for s in(-1,1):
        c=(s*.27,0,.335)
        m.tube([(-.72,.07),(-.52,.16),(-.30,.205),(.34,.205),(.48,.17)],W,'y',c,14)
        m.tube([(-.20,.216),(-.08,.216)],N,'y',c,14); m.tube([(.22,.216),(.30,.216)],N,'y',c,14)
        m.tube([(.47,.13),(.62,.10)],D,'y',c,12); m.tube([(.50,.152),(.525,.152)],T,'y',c,14)
        m.bell(.60,1.19,.115,.232,c,16,G,D,T); m.tube([(.86,.195),(.885,.20)],T,'y',c,16)
        m.box((s*.27,.05,.555),(.03,.44,.12),N)
    return[m.obj('Thr')]
def B_link():
    m=M(); p=[(x*.985,z-.004) for x,z in UP]; r=p+[(-x,z) for x,z in reversed(p)]
    m.prism(r,-.12,.12,W); m.prism([(x*1.008,z+.003) for x,z in r],-.010,.010,N); m.prism(octo(.37,-.30,-.085,.06),-.12,.12,N)
    for s in(-1,1): m.box((s*.596,0,-.067),(.014,.24,.022),T)
    return[m.obj('Link')]

def B_Closed():
    """Kapali enkaz: ayni kabuk, gri ve muhurlu; hicbir isik yanmaz"""
    m=M(); m.prism([(-.44,-.10),(-.36,-.28),(-.28,-.32),(.28,-.32),(.36,-.28),(.44,-.10)],-E,E,N)
    m.loft([upsec(-E),upsec(E)],G)
    for s in(-1,1):
        m.box((s*.602,0,-.067),(.014,2*E,.024),D)                        # sonmus can hatti
        c=(s*.53,0,-.235)
        m.tube([(-.62,.05),(-.52,.0978),(.42,.0978),(.52,.08),(.62,.08)],D,'y',c,10)
        for y in(-.35,.3): m.box((s*.45,y,-.19),(.16,.18,.10),G)
        for y in(-.62,0,.62): # kapali zirh kepenkleri
            patch(m,s,.08,.92,y-.235,y+.235,D,.012)
            for k in range(4): patch(m,s,.14+k*.195,.14+k*.195+.13,y-.205,y+.205,N,.026)
        for y in(-.42,.42): m.box((s*.49,y,.045),(.02,.40,.07),W)
    band=[(x*1.02,z+.008*(z>.1)) for x,z in UP[2:]]; r=band+[(-x,z) for x,z in reversed(band)]
    for y in(-.93,-.31,.31,.93):                                         # beyaz muhur kusaklari
        m.loft([[(x,yy,z) for x,z in r] for yy in(y-.045,y+.045)],W)
        for s in(-1,1): m.box((s*.482,y,.12),(.03,.14,.10),D,.008)
    m.tube([(.40,.225),(.445,.225),(.462,.205)],N,'z',(0,0,0),8)         # sirttaki kilit
    m.tube([(.455,.135),(.485,.125)],D,'z',(0,0,0),12)
    for a,z in((45,.492),(135,.488)): m.box((0,0,z),(.36,.055,.026),W,0,R(a,'Z'))
    m.tube([(.48,.06),(.516,.05)],G,'z',(0,0,0),8)
    for y in(-.62,.62): m.box((0,y,.412),(.30,.34,.022),D); m.box((0,y,.424),(.22,.05,.014),W)
    return[m.obj('Closed')]


MODULES = {
    "Hull": B_Hull, "BioCargo": B_BioCargo, "Passenger": B_Passenger, "Freight": B_Freight,
    "Turret": B_Turret, "FuelCryo": B_FuelCryo, "Thruster": B_Thruster, "Closed": B_Closed,
}
YAW = Vector((0, 0, .187))
PITCH = Vector((0, -.117, .398))


def reset(flat=False):
    """Bos sahne ve malzemeler. flat: ikon icin gri tonlu, isiksiz."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, color, tone in MATERIALS.values():
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value = (0, 0, 0, 1) if flat else (*color, 1)
        if flat:
            shader.inputs["Specular IOR Level"].default_value = 0
            shader.inputs["Emission Color"].default_value = (tone, tone, tone, 1)
            shader.inputs["Emission Strength"].default_value = 1


def empty(name, parent=None, at=(0, 0, 0)):
    o = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(o)
    o.parent = parent
    o.location = at
    return o


def build(kind):
    """Modulu Unity'deki hiyerarsiyle kurar: kok, govde; tarette ayrica doner kule ve namlu pivotu."""
    parts = MODULES[kind]() if kind in MODULES else B_link()
    root = empty(kind)
    parts[0].name = parts[0].data.name = kind + "_Body"
    parts[0].parent = root
    if kind == "Turret":
        yaw = empty("Turret_Yaw", root, YAW)
        pitch = empty("Gun_Pitch", yaw, PITCH - YAW)
        for part, parent, pivot in ((parts[1], yaw, YAW), (parts[2], pitch, PITCH)):
            part.data.transform(Matrix.Translation(-pivot))
            part.parent = parent
    if kind == "Link":  # boyu 1 birim: oyun, aradaki bosluga gore uzatir
        parts[0].data.transform(Matrix.Diagonal((1, 1 / .24, 1, 1)))
    bpy.context.view_layer.update()
    return root


def export(kind, path):
    reset()
    build(kind)
    # Eksen burada cevrilir (Unity: yukari +Y, burun +Z); Blender'in "bake" secenegi ic ice pivotlari kaydiriyor
    turn = Matrix.Rotation(math.radians(-90), 4, "X")
    for o in bpy.data.objects:
        o.location = turn @ o.location
        if o.type == "MESH":
            o.data.transform(turn)
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=path, object_types={"EMPTY", "MESH"}, axis_forward="-Z", axis_up="Y",
                             use_space_transform=False, bake_space_transform=False, apply_scale_options="FBX_SCALE_ALL",
                             mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False)


def icon_shape(kind):
    """HUD ikonu: govde seridi altta, modulu ayirt eden parca ustte; kucuk boyda okunsun diye sadelestirilmistir."""
    m = M()

    def flat(profile, mat, layer=0):
        m.prismx(profile, -.05 * layer - .04, -.05 * layer, mat)

    def rect(y0, y1, z0, z1, mat, layer=0, cut=0.0):
        flat([(y0 + cut, z0), (y1 - cut, z0), (y1, z0 + cut), (y1, z1 - cut), (y1 - cut, z1), (y0 + cut, z1),
              (y0, z1 - cut), (y0, z0 + cut)] if cut else [(y0, z0), (y1, z0), (y1, z1), (y0, z1)], mat, layer)

    def arc(y, z, r, a0, a1, steps=12):
        return [(y + r * math.cos(math.radians(a0 + (a1 - a0) * k / steps)),
                 z + r * math.sin(math.radians(a0 + (a1 - a0) * k / steps))) for k in range(steps + 1)]

    if kind == "Hull":  # sivri burun, geriye supuruk kuyruk
        flat([(1.2, -.42), (-.55, -.42), (-1.28, -.16), (-1.28, -.10), (-.55, .16), (-.18, .40), (.42, .40), (.80, .22), (1.2, .18)], W)
        flat([(.35, .38), (.80, .22), (1.2, .18), (1.2, .58), (.92, .58)], G)
        flat([(-.58, .12), (-.24, .33), (-.02, .33), (-.02, .12)], L, 1)
        rect(.12, .30, .10, .26, L, 1)
        rect(.40, .58, .10, .26, L, 1)
        rect(-.45, 1.2, -.27, -.19, N, 1)
        return m.obj("Icon")

    flat([(-1.2, -.42), (1.2, -.42), (1.2, -.12), (1.12, -.04), (-1.12, -.04), (-1.2, -.12)], W)
    rect(-1.2, 1.2, -.29, -.21, N, 1)
    if kind == "BioCargo":  # uc kubbe
        for y in (-.72, 0, .72):
            flat(arc(y, .02, .33, 0, 180), G)
            flat(arc(y, .02, .33, 78, 102) + arc(y, .02, .0, 102, 78, 1), W, 1)
            rect(y - .36, y + .36, -.05, .06, W, 1)
    elif kind == "Passenger":  # uzun kabin, pencere sirasi
        flat([(-1.08, -.05), (1.08, -.05), (1.08, .16), (.86, .40), (-.86, .40), (-1.08, .16)], W)
        for k in range(6):
            rect(-.87 + k * .30, -.87 + k * .30 + .22, .04, .24, L, 1)
    elif kind == "Freight":  # uc sandik, kelepceler
        for y in (-.70, 0, .70):
            rect(y - .30, y + .30, -.02, .52, W, 0, .04)
            rect(y - .18, y + .18, .12, .38, G, 1)
        for y in (-1.05, -.35, .35, 1.05):
            rect(y - .035, y + .035, -.05, .58, N)
    elif kind == "Turret":  # doner kule, one bakan cift namlu
        rect(-.42, .42, -.05, .06, G)
        flat([(-.30, .06), (.36, .06), (.46, .28), (.24, .56), (-.10, .56), (-.38, .30)], W)
        rect(-1.08, -.30, .33, .42, W)
        rect(-1.08, -.30, .17, .26, G)
        rect(-1.18, -1.0, .15, .44, N, 1)
        rect(.62, 1.0, -.05, .20, G)
    elif kind == "FuelCryo":  # ust uste iki yatay tank
        for z, mat in ((.10, W), (.40, W)):
            flat(arc(-.88, z, .14, 270, 90, 8) + arc(.88, z, .14, 90, -90, 8), mat)
        for y in (-.62, 0, .62):
            rect(y - .05, y + .05, -.05, .56, N, 1)
    elif kind == "Thruster":  # motor govdesi ve acilan can
        flat([(-.95, .20), (-.70, .40), (-.40, .48), (.35, .48), (.52, .36), (.52, .10), (.35, -.02), (-.40, -.02), (-.70, .04)], W)
        flat([(.52, .32), (.52, .14), (1.2, -.03), (1.2, .52)], G)
        for y in (-.30, .20):
            rect(y - .05, y + .05, -.02, .48, N, 1)
    return m.obj("Icon")


SPAN = 2.62
ICON_BOTTOM = .047
ICON_TOPS = {"Hull": .953, "BioCargo": .922, "Passenger": .938, "Freight": 1, "Turret": 1, "FuelCryo": .844, "Thruster": .891}


def icon(kind, path, width=128, height=64):
    """Yalniz gri tonlar vardir; oyun ikonu durumuna gore kendi rengiyle boyar."""
    reset(flat=True)
    shape = icon_shape(kind)
    # Can cubugu ikonu bu yukseklikler arasinda doldurur (WagonBar.SilhouetteBottom / SilhouetteTops)
    zs = [v.co.z for v in shape.data.vertices]
    low, high = ((f - .5) * SPAN * height / width for f in (ICON_BOTTOM, ICON_TOPS[kind]))
    for v in shape.data.vertices:
        v.co.z = low + (v.co.z - min(zs)) * (high - low) / (max(zs) - min(zs))
    scene = bpy.context.scene
    cam = bpy.data.cameras.new("c")
    cam.type = "ORTHO"
    cam.ortho_scale = SPAN
    o = bpy.data.objects.new("c", cam)
    bpy.context.collection.objects.link(o)
    o.rotation_euler = (math.radians(90), 0, math.radians(-90))  # burun sagda
    o.location = (-6, -.04 if kind == "Hull" else 0, 0)
    scene.camera = o
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 64
    scene.cycles.use_denoising = False
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Raw"
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main(project):
    assets = os.path.join(project, "Assets", "_Project")
    for kind in MODULES:
        folder = "Resources/Wagons" if kind == "Closed" else "Models"
        export(kind, os.path.join(assets, folder, "Wagon_" + kind + ".fbx"))
        if kind != "Closed":
            icon(kind, os.path.join(assets, "Resources", "Hud", "Silhouette_" + kind + ".png"))
    export("Link", os.path.join(assets, "Resources", "Wagons", "Docking_Link.fbx"))


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd())
