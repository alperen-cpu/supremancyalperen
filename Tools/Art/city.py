"""Yaşayan şehirler: mahalleler ve üç düzeyli binalar; her biri düz, yıkık (_y) ve gece ışığı (_g).
Kullanım: blender -b --factory-startup --python city.py -- <png klasörü> [yalnızca,bunlar]   sonra: citypack.py"""
import sys,os,random
A=sys.argv[sys.argv.index("--")+1:]; OUTD=A[0]; WANT=A[1].split(",") if len(A)>1 else None; PPU=114
sys.argv=["x","--","-","-","yok"]
src=open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'icons.py')).read()
src=src[:src.index("made = {}")]; exec(src)
import math
FLAME=mat('Alev',[(255,150,50)],wear=0,dirt=0); FLAME.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(1,.4,.06,1); FLAME.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=1.6
rnd=random.Random(3)
PLA=[mat("Sıva1",[(196,184,158),(176,164,140)],rough=.9,bump=.2,wear=.1),mat("Sıva2",[(206,202,192),(184,180,170)],rough=.9,bump=.2,wear=.1),mat("Sıva3",[(186,152,112),(164,132,98)],rough=.9,bump=.2,wear=.1),mat("Sıva4",[(164,170,172),(146,152,156)],rough=.9,bump=.2,wear=.1)]
TILE=mat("Kiremit",[(156,84,58),(126,66,48)],scale=6,rough=.85,ribs="X",wear=.15); WATER=mat("Havuz",[(44,74,92),(36,62,80)],.2,.12,bump=.05,wear=0,dirt=0); LEAF=mat("Yaprak",[(66,84,44),(48,64,36)],scale=9,rough=1,bump=1,grain=30,wear=0); GROUND=mat("ŞehirZemini",[(126,120,104),(106,104,90)],scale=2,rough=1,bump=.5,wear=0,dirt=.4); GRASS=mat("Çim",[(92,104,60),(78,90,52)],scale=4,rough=1,bump=.8,wear=0,dirt=.3)
def quads(m,Q):   # tek ağda çok sayıda pencere: (köşe, u, v)
    V=[];F=[]
    for p,u,v in Q:
        n=len(V);p,u,v=map(Vector,(p,u,v));V+=[p,p+u,p+u+v,p+v];F.append((n,n+1,n+2,n+3))
    if V: put(obj("Camlar",V,F),m)
def tree(x,y,s=.07):
    rod(WOOD,(x,y,0),(x,y,s*1.6),s*.18,n=6); ball(LEAF,x,y,s*2,s,(1,1,1.25)); ball(LEAF,x+s*.5,y-s*.3,s*1.6,s*.7)
def wins(x,y,w,d,z0,h,fl,step=.085,ww=.05,wh=.55,m=None):
    Q=[];fh=h/fl
    for f in range(fl):
        z=z0+f*fh+fh*.25
        n=max(1,int(w/step));o=(w-(n-1)*step-ww)/2
        for i in range(n): Q.append(((x-w/2+o+i*step,y-d/2-.004,z),(ww,0,0),(0,0,fh*wh)))
        n=max(1,int(d/step));o=(d-(n-1)*step-ww)/2
        for i in range(n): Q.append(((x+w/2+.004,y-d/2+o+i*step,z),(0,ww,0),(0,0,fh*wh)))
    quads(m or GLASS,Q)
def house(x,y,w=.36,d=.26,h=.17,turn=False):
    p=rnd.choice(PLA[:3]); k=mark(); box(p,0,0,0,w,d,h,.004); gable(TILE,-w/2,w/2,0,d/2,h,h+d*.42,.025)
    for s in (-1,1): put(obj("Alın",[(s*w/2,-d/2,h),(s*w/2,d/2,h),(s*w/2,0,h+d*.4)],[(0,1,2)]),p)
    wins(0,0,w,d,.02,h,1,.11,.055,.6); box(BRICK,w*.25,d*.18,h+.02,.035,.035,d*.42,.002)
    since(k,1,(x,y,0),pi/2 if turn else 0)
def flatb(x,y,w,d,fl,p=None,fh=.115):
    p=p or rnd.choice(PLA); h=fl*fh+.03; box(p,x,y,0,w,d,h,.006); box(DCONC,x,y,h,w+.02,d+.02,.018,.002); box(DCONC,x,y,h+.018,w-.05,d-.05,.004,0); wins(x,y,w,d,.03,h-.03,fl)
    for i in range(1,fl): box(CONC,x,y,.03+i*fh-.012,w+.012,d+.012,.01,0)
    box(CONC,x+w*.15,y+d*.1,h+.02,.12,.1,.08,.003); box(STEEL,x-w*.25,y-d*.2,h+.02,.07,.06,.05,.003); rod(DARK,(x-w*.1,y+d*.3,h),(x-w*.1,y+d*.3,h+.2),.004,n=5)
def towerb(x,y,w,d,h,p=None):
    p=p or PLA[3]; box(p,x,y,0,w,d,h,.006); fl=int(h/.1); wins(x,y,w,d,.03,h-.05,fl,.052,.044,.72); box(CONC,x,y,h,w+.015,d+.015,.03,.003); box(STEEL,x,y,h+.03,w*.5,d*.5,.09,.004); rod(DARK,(x,y,h),(x,y,h+.42),.007,n=6); ball(RED,x,y,h+.42,.013)
B=.8   # yarım ada + yol
def base(g=GROUND):
    box(ASPH,0,0,-.045,1.66,1.66,.045,.03); box(g,0,0,0,1.36,1.36,.012,.012)
    Q=[]
    for i in range(7): t=-.72+i*.22; Q+=[((t,-.765,.002),(.1,0,0),(0,.012,0)),((.755,t,.002),(0,.1,0),(.012,0,0))]
    quads(WHITE,Q)
def ev1():
    base(GRASS)
    for x,y,t in ((-.42,.42,0),(.08,.44,1),(.46,.36,0),(-.44,-.06,1),(.0,-.02,0),(.45,-.12,1),(-.38,-.48,0),(.12,-.47,0)): house(x,y,turn=t)
    for x,y in ((-.18,.2),(.27,.12),(-.6,.2),(.6,-.5),(-.1,-.28),(.3,-.3)): tree(x,y,rnd.uniform(.05,.075))
def ev2():
    base(GRASS); house(-.4,.38,.42,.3,.2); house(.4,.42,turn=True); flatb(.02,.1,.36,.3,2); house(-.46,-.35,turn=True); house(.42,-.18); house(.06,-.46,.4)
    for x,y in ((-.05,.5),(-.45,.02),(.55,.1),(-.2,-.2),(.5,-.5),(.2,-.25),(-.62,-.6)): tree(x,y,rnd.uniform(.055,.08))
def ap1():
    base(); flatb(-.38,.38,.46,.36,5); flatb(.3,.42,.56,.3,4); flatb(-.42,-.22,.34,.5,4); flatb(.3,-.12,.4,.36,6,PLA[1]); flatb(.18,-.52,.7,.22,3)
    for x,y in ((-.05,.1),(-.04,-.2),(.6,.12),(-.15,-.58)): tree(x,y)
def ap2():
    base(); flatb(-.36,.36,.5,.4,6,PLA[0]); flatb(.36,.36,.38,.44,5,PLA[3]); flatb(-.3,-.3,.6,.4,4,PLA[1]); flatb(.42,-.34,.34,.5,5,PLA[2])
    for x,y in ((.05,.05),(.1,-.05),(.08,-.6)): tree(x,y)
def ku1():
    base(); towerb(-.32,.32,.42,.42,1.35); towerb(.34,.36,.36,.36,1.0,PLA[1]); flatb(-.36,-.36,.46,.4,5,PLA[1]); towerb(.32,-.24,.34,.4,.8,PLA[0]); 
    for x,y in ((0,0),(.04,-.5),(.6,-.6),(0,.1)): tree(x,y)
def ku2():
    base(); towerb(.28,.3,.46,.4,1.6); towerb(-.38,.34,.34,.4,.95,PLA[1]); flatb(-.32,-.32,.56,.42,6,PLA[0]); flatb(.4,-.38,.36,.4,4,PLA[1])
    for x,y in ((0,-.0),(.1,-.5),(.62,-.08)): tree(x,y)
def depo(x,y,r=.36,h=.34):   # beyaz petrol tankı, çatısı hafif konik, yanında merdiven
    cyl(WHITE,x,y,h/2,r,h,n=48); cyl(STEEL,x,y,h+.025,r+.006,.05,n=48,r2=.05)
    for z in (.1,.22,h-.01): ring(STEEL,x,y,z,r+.002,.007)
    for i in range(9): a=-2.4+i*.13; rod(DARK,(x+(r+.03)*math.cos(a),y+(r+.03)*math.sin(a),.02+i*h/9),(x+(r+.03)*math.cos(a+.13),y+(r+.03)*math.sin(a+.13),.02+(i+1)*h/9),.012,n=6)
def kule(x,y,h,r=.085):   # damıtma kulesi, platformlu
    cyl(SHEETX,x,y,h/2,r,h,n=28); ball(STEEL,x,y,h,r,(1,1,.7))
    for z in (h*.35,h*.6,h*.85): cyl(YELL,x,y,z,r+.07,.018,n=24,bevel=0); ring(YELL,x,y,z+.08,r+.07,.007)
    rod(DARK,(x+r+.03,y-.03,.02),(x+r+.03,y-.03,h),.014,n=6)
def pompa(x,y):   # at başı pompa
    box(CONC,x,y,0,.95,.26,.05,.005)
    for dy in (-.09,.09): rod(RED,(x-.13,y+dy,.05),(x,y,.56),.022,n=8); rod(RED,(x+.13,y+dy,.05),(x,y,.56),.022,n=8)
    rod(RED,(x-.42,y,.46),(x+.36,y,.68),.036,n=8); poly(RED,[(x+.33,.78),(x+.45,.74),(x+.49,.6),(x+.44,.46),(x+.37,.52),(x+.33,.6)],y-.03,y+.03,.004)
    rod(STEEL,(x+.47,y,.52),(x+.47,y,.05),.01,n=6); cyl(DARK,x-.36,y,.2,.13,.07,(1.5708,0,0),n=24); rod(DARK,(x-.36,y,.2),(x-.4,y,.46),.016,n=6); box(OLIVE,x-.36,y,.03,.2,.16,.1,.005)
def petrol():
    patch(1.75,1.35,DCONC,4)
    depo(-1.05,.62); depo(-.22,.78); depo(-.95,-.22,.3,.3)
    kule(.55,.72,1.35); kule(.85,.62,1.75,.1); kule(1.15,.5,1.1,.075)
    rod(STEEL,(1.3,.95,0),(1.3,.95,2.05),.035,n=12); ball(FLAME,1.3,.95,2.2,.085,(1,1,1.9)); ball(FLAME,1.33,.95,2.38,.05,(1,1,1.7))
    for a in (0,2.1,4.2): rod(DARK,(1.3,.95,1.6),(1.3+.3*math.cos(a),.95+.4*math.sin(a),0),.007,n=5)
    for z,y in ((.13,.12),(.2,.2),(.27,.28)): rod(SHEETY,(-.62,y,z),(1.25,y,z),.02,n=12)
    for x in (-.4,.1,.6,1.1): box(DCONC,x,.2,0,.06,.3,.12,.004)
    for x,y in ((.55,.72),(.85,.62),(1.15,.5)): rod(RUST,(x,y,.13),(x,.12,.13),.026,n=10)
    rod(RUST,(-.22,.78,.1),(-.22,.2,.1),.03,n=10)
    pompa(.05,-.55); pompa(.95,-.35)
    for i in range(5): cyl((RED,OLIVE,RUST)[i%3],-.35+i*.0-.12*(i%2),-.95+i*.0+.12*(i//2)-.05,.075,.05,.15,n=16)
    box(BRICK,1.25,-.88,0,.42,.26,.22,.006); box(DCONC,1.25,-.88,.22,.46,.3,.03,.005); windows([1.12,1.26,1.4],-1.015,.08,.08,.09)
def meydan():   # hükümet konağı, meydan ve ağaçlar
    base(); box(CONC,0,.3,0,1.05,.42,.36,.008); wins(0,.3,1.05,.42,.05,.3,2,.1); box(PLA[1],0,.3,.36,1.09,.46,.03,.004); box(PLA[1],0,.12,0,.4,.16,.4,.004)
    for i in range(5): cyl(WHITE,-.16+i*.08,.02,.19,.018,.38,n=12)
    poly(PLA[1],[(-.22,.39),(.22,.39),(0,.52)],.0,.2,.004); box(CONC,0,-.02,0,.5,.1,.03,.003); cyl(PLA[1],0,.3,.46,.16,.14,n=24); d=ball(TILE,0,.3,.53,.16,(1,1,.8)); d.data.materials[0]=STEEL
    cyl(CONC,0,-.36,.02,.2,.04,n=32); cyl(WATER,0,-.36,.035,.17,.03,n=32); cyl(CONC,0,-.36,.08,.03,.14,n=12)
    for x in (-.58,-.4,.4,.58):
        for y in (-.15,-.36,-.57): tree(x,y,.065)
def park():
    base(GRASS); cyl(WATER,-.2,.1,.012,.3,.02,n=40).scale=(1.2,.8,1)
    for i in range(24):
        a=rnd.uniform(0,2*pi); r=rnd.uniform(.42,.62); tree(max(-.62,min(.62,math.cos(a)*r*1.2)),max(-.62,min(.62,math.sin(a)*r*1.1)),rnd.uniform(.06,.1))
    house(.42,-.42,.3,.22,.15)
# ---- binalar, üç düzey
def saw(x0,n,y,w,d,h):
    box(BRICK,x0+n*w/2,y,0,n*w,d,h,.008)
    for i in range(n):
        x=x0+i*w; poly(ROOFX,[(x,h),(x+w,h),(x,h+.29)],y-d/2,y+d/2,.006); box(GLASS,x-.004,y,h+.04,.012,d-.08,.2,.002)
    windows([x0+.1+i*.2 for i in range(int(n*w/.2))],y-d/2-.005,.22,.12,.2); box(CONC,x0+n*w/2,y,h-.02,n*w+.04,d+.04,.03,.005)
def tanksilo(x,y,r=.18,h=.66):
    cyl(SHEETX,x,y,h/2,r,h,n=32); cyl(STEEL,x,y,h+.04,r+.005,.1,n=32,r2=.03)
    for z in (.12,.34,.56): ring(STEEL,x,y,z,r+.002,.009)
def cooling(x,y,h=1.5,r=.5):
    n=40; Z=[i/16 for i in range(17)]; loft(CONC,[(z*h,)+(r*(.62+.95*(z-.72)**2*.78),)*2+(x,y) for z in Z],n=n,axis="z"); cyl(DARK,x,y,h+.002,r*.62,.004,n=40,bevel=0)
def sanayi(l):
    if l==1: patch(1.0,.85,DCONC,1); saw(-.75,2,.05,.425,.9,.5); chimney(.4,.4,1.35); tanksilo(.45,-.2); box(RUST,-.4,-.62,0,.3,.2,.1,.006); return
    patch(1.5 if l==2 else 2.0,1.15 if l==2 else 1.55,DCONC,1); k=mark(); saw(-1.2,4,.1,.425,1.2,.55); chimney(.78,.6,1.9); chimney(1.08,.55,1.6); tanksilo(.8,-.1); tanksilo(1.2,-.1)
    for z in (.3,.42): rod(RUST,(.5,.3,z),(1.28,.3,z),.03)
    for i in range(3): box(RUST,-.9+i*.24,-.82,0,.2,.32,.1+.05*(i%2),.008)
    if l==3: since(k,1,(-.45,-.3,0)); cooling(-.95,1.0); cooling(.1,1.1,1.35,.45); chimney(1.0,.75,2.2); tanksilo(1.35,.2,.24,.4); tanksilo(1.35,-.4,.24,.4); rod(RUST,(-.9,.6,.35),(1.3,.6,.35),.03)
def hall(x0,x1,y,hw,h,doors):
    c=(x0+x1)/2; box(SHEETX,c,y,0,x1-x0,2*hw,h,.008); gable(ROOFX,x0,x1,y,hw,h-.02,h+.26)
    for x in (x0+.01,x1-.01): put(obj("Alın",[(x,y-hw,h),(x,y+hw,h),(x,y,h+.25)],[(0,1,2)]),SHEETX)
    for x in doors: box(DARK,x,y-hw-.005,0,.66,.02,.62,.003); box(YELL,x-.35,y-hw-.02,0,.035,.03,.65,.004); box(YELL,x+.35,y-hw-.02,0,.035,.03,.65,.004)
    windows([x0+.12+i*.17 for i in range(int((x1-x0-.1)/.17))],y-hw-.005,h-.12,.11,.07)
    for i in range(int((x1-x0)/.5)): cyl(STEEL,x0+.3+i*.5,y,h+.28,.07,.12,n=20); cyl(STEEL,x0+.3+i*.5,y,h+.36,.1,.03,n=20,r2=.03)
def minitank(x,y,a=-1.57,s=.4): k=mark(); tank(); since(k,s,(x,y,.01),a)
def crane2():
    for x in (.95,1.35):
        for y in (-.85,-.3): rod(YELL,(x,y,0),(x,-.575+(y+.575)*.25,.75),.018)
    box(YELL,1.15,-.575,.74,.56,.06,.06,.004); rod(DARK,(1.1,-.575,.74),(1.1,-.575,.4),.005); box(RUST,1.1,-.575,.3,.22,.1,.1,.006)
def fabrika(l):
    if l==1: patch(1.0,.95,DCONC,3); hall(-.75,.65,.3,.45,.72,[-.1]); minitank(-.1,-.55); box(WOOD,.65,-.4,0,.2,.2,.15,.005); return
    if l==2: patch(1.5,1.2,DCONC,3); hall(-1.2,1.0,.35,.55,.82,[-.7,.3]); chimney(1.2,.7,1.45,.075); minitank(-.72,-.62); minitank(.22,-.62); return
    patch(2.0,1.65,DCONC,3); hall(-1.5,.9,1.05,.42,.95,[]); hall(-1.7,1.1,-.1,.5,.8,[-1.2,-.35,.5]); chimney(1.35,1.0,1.7); chimney(1.6,.85,1.45); k=mark(); crane2(); since(k,1.1,(.25,-.2,0))
    for x in (-1.2,-.35,.5): minitank(x,-1.02)
    for i in range(3): box(OLIVE,1.35+.0*i,.2-i*.24,0,.36,.18,.18,.01)
def shelter(cx,y=.25):
    pts=[(cx+.4*math.cos(a),.42*math.sin(a)) for a in [pi*i/24 for i in range(25)]]; poly(SHEETY,pts,y,y+.75,.004); poly(DARK,[(cx+(x-cx)*.86,z*.88) for x,z in pts],y-.008,y+.01,0)
    for t in (0,.25,.5,.75): poly(STEEL,[(cx+(x-cx)*1.03,z*1.03) for x,z in pts],y+t-.012,y+t+.012,0)
def minijet(x,y,a,s=.3): k=mark(); jet(); since(k,s,(x,y,-.03),a)
def ctower(X,Y):
    k=mark(); box(CONC,-.1,-.02,0,.75,.42,.28,.008); windows([-.37+i*.14 for i in range(5)],-.233,.1,.09,.1); box(CONC,0,0,.28,.2,.2,.62,.008); cyl(CONC,0,0,.92,.13,.06,n=8,r2=.2); cyl(GLASS,0,0,1.01,.18,.13,n=8,r2=.215); cyl(CONC,0,0,1.09,.24,.035,n=8); rod(DARK,(0,0,1.1),(0,0,1.42),.008)
    d=loft(STEEL,[(0,.02,.02,0,0),(.03,.1,.1,0,0),(.08,.16,.16,0,0)],axis="z"); d.location=(-.4,-.02,.42); d.rotation_euler=(.9,0,.4); rod(STEEL,(-.4,-.02,.27),(-.4,-.02,.42),.02); since(k,1,(X,Y,0))
def runway(L,y=-.55):
    box(ASPH,0,y,-.01,L,.62,.03,.004)
    for i in range(int(L/.3)-1): box(WHITE,-L/2+.35+i*.3,y,.02,.16,.025,.003,0)
    for i in range(4): box(WHITE,-L/2+.12,y-.21+i*.14,.02,.13,.06,.003,0)
    Q=[]
    for i in range(int(L/.2)): 
        for s in (-.3,.3): Q.append(((-L/2+.1+i*.2,y+s,.024),(.025,0,0),(0,.025,0)))
    quads(LIT,Q)
def hava(l):
    if l==1: patch(1.25,.95,None,4); runway(2.2,-.45); ctower(-.45,.4); shelter(.55,.1); minijet(.5,-.12,-1.5); return
    if l==2: patch(1.65,1.2,None,4); runway(3.0); box(ASPH,.45,-.02,-.01,1.5,.6,.025,.004); shelter(.15); shelter(1.0); ctower(-.75,.52); minijet(.15,-.02,-1.45); minijet(.95,-.05,-1.7); return
    patch(2.25,1.6,None,4); runway(4.1,-.95); box(ASPH,.35,-.25,-.01,2.8,.9,.025,.004)
    for x in (-.55,.3,1.15): shelter(x,.2); minijet(x,-.1,-1.5)
    hall(-.6,1.2,1.2,.3,.5,[]); ctower(-1.35,.35); minijet(1.75,-.25,2.4); tanksilo(1.75,.5,.17,.3); tanksilo(1.75,.95,.17,.3)
def hut(x,y,L=2.1):
    box(CONC,x,y,0,L,.5,.36,.008); gable(GROOF,x-L/2,x+L/2,y,.25,.35,.56)
    for s in (-1,1): put(obj("Alın",[(x+s*L/2,y-.25,.36),(x+s*L/2,y+.25,.36),(x+s*L/2,y,.55)],[(0,1,2)]),CONC)
    n=int(L/.21)-1; windows([x-(n-1)*.105+i*.21 for i in range(n)],y-.252,.14,.1,.13)
def tent(x,y,s=.3): gable(CLOTH,x-s*.7,x+s*.7,y,s*.5,.0,s*.7,.0); put(obj("Çadır",[(x+s*.7,y-s*.5,0),(x+s*.7,y+s*.5,0),(x+s*.7,y,s*.68)],[(0,1,2)]),OLIVE)
def minitruck(x,y,a): k=mark(); truck(); since(k,.36,(x,y,.01),a)
def watch(x,y):
    for a in (-.1,.1):
        for b in (-.1,.1): rod(WOOD,(x+a*1.4,y+b*1.4,0),(x+a,y+b,.75),.014,n=6)
    box(WOOD,x,y,.75,.3,.3,.1,.004); 
    for a in (-.12,.12):
        for b in (-.12,.12): rod(WOOD,(x+a,y+b,.8),(x+a,y+b,1.02),.01,n=6)
    gable(GROOF,x-.16,x+.16,y,.16,1.0,1.12,.02)
def kisla(l):
    if l==1: patch(1.0,.85,None,2); hut(-.05,.35,1.4); tent(-.45,-.35); tent(.15,-.38); minitruck(.6,-.3,-1.2); sandbags([(-.8,-.5),(-.75,-.7),(-.3,-.75)]); return
    if l==2: patch(1.5,1.1,None,2); hut(.1,.55); hut(-.1,-.2); minitruck(.35,-.78,2.9); rod(STEEL,(1.2,.2,0),(1.2,.2,1.5),.014,.006); sandbags([(-1.2,-.62),(-1.2,-.92),(-.6,-.92)]); return
    patch(2.05,1.6,None,2); hut(-.4,1.05); hut(-.4,.3); box(ASPH,.0,-.65,-.01,2.3,.95,.025,.004); hut(1.35,.6,.9); watch(1.65,-.5); watch(-1.7,-.9); 
    for i in range(3): minitruck(-.75+i*.5,-.45,-1.57)
    minitank(.95,-.6,-1.57,.36); tent(-1.45,-.25); rod(STEEL,(.6,-.1,0),(.6,-.1,1.5),.014,.006); sandbags([(-1.2,-1.3),(-.2,-1.35),(.8,-1.3)])
def sur(l):
    k=mark(); fort()
    if l==3:
        for x,y in ((-1.45,.75),(1.45,.75)): watch(x,y)
        hedgehog(-1.0,-1.3,.2,.4); hedgehog(1.0,-1.3,.2,1.0)
    since(k,(.62,.8,.95)[l-1])
def tersane(l):
    k=mark(); shipyard()
    if l==1: since(k,.66); return
    if l==2: since(k,.9); return
    since(k,1,(-.35,-.15,0)); patch(1.95,1.45,DCONC,6,-.012); hall(-.9,.9,1.05,.35,.6,[]); tanksilo(1.45,.75,.2,.4); tanksilo(1.45,.25,.2,.4); chimney(1.2,1.1,1.2,.075)
def insaat():   # iskele, tuğla ve kule vinç
    patch(.95,.85,EARTH,7); 
    for z in (0,.3,.6):
        if z: box(CONC,-.1,.1,z,1.0,.75,.04,.004)
        for x in (-.55,-.1,.35):
            for y in (-.2,.45): box(DCONC,x,y,z,.06,.06,.3,.003)
    for i in range(6):
        x=-.65+i*.22; rod(YELL,(x,-.33,0),(x,-.33,.98),.012,n=6)
    for z in (.2,.5,.8): rod(YELL,(-.68,-.33,z),(.48,-.33,z),.01,n=6); box(WOOD,-.1,-.32,z,1.15,.12,.015,.002)
    X,Y=.62,.45
    for a in (-.05,.05):
        for b in (-.05,.05): rod(YELL,(X+a,Y+b,0),(X+a,Y+b,2.0),.012,n=6)
    for i in range(12): z=i*.165; rod(YELL,(X-.05,Y-.05,z),(X+.05,Y-.05,z+.165),.008,n=5); rod(YELL,(X+.05,Y-.05,z),(X+.05,Y+.05,z+.165),.008,n=5)
    rod(YELL,(X+.45,Y+.2,2.0),(X-1.45,Y-.65,2.0),.022,n=6); rod(YELL,(X,Y,2.25),(X-1.1,Y-.49,2.02),.006,n=5); rod(YELL,(X,Y,2.0),(X,Y,2.27),.02,n=6); rod(YELL,(X,Y,2.25),(X+.42,Y+.18,2.0),.006,n=5); box(CONC,X+.36,Y+.16,1.84,.16,.14,.14,.004); box(YELL,X,Y,1.9,.14,.14,.12,.004); rod(DARK,(X-1.1,Y-.49,2),(X-1.1,Y-.49,1.15),.006,n=5); box(RUST,X-1.1,Y-.49,1.05,.3,.08,.09,.003)
    for i in range(3): box(BRICK,.55,-.35-i*.17,0,.2,.12,.1,.004)
BLOCK={"ev1":ev1,"ev2":ev2,"ap1":ap1,"ap2":ap2,"ku1":ku1,"ku2":ku2,"meydan":meydan,"park":park}
JOBS=[]
for n,f in BLOCK.items(): JOBS+=[(n,f,m,3.4,.45) for m in ("","_y","_g")]
for n,f in (("sanayi",sanayi),("fabrika",fabrika),("hava",hava),("kisla",kisla),("sur",sur),("tersane",tersane)):
    for l in (1,2,3): JOBS+=[(f"{n}{l}",(lambda f=f,l=l:f(l)),m,5.6,.5) for m in ("","_y","_g")]
JOBS+=[("petrol",petrol,m,5.6,.5) for m in ("","_y","_g")]
JOBS.append(("insaat",insaat,"",5.6,.5))
# ---- yıkık: küre ısırıkları, is
BIT=[]
for m in MATS.values():
    t=m.node_tree;N=t.nodes;L=t.links.new;P=N["Principled BSDF"];out=next(n for n in N if n.type=="OUTPUT_MATERIAL")
    def nd(k,op=None,**i):
        n=N.new("ShaderNode"+k)
        if op:n.operation=op
        for a,v in i.items():
            if hasattr(v,"links"):L(v,n.inputs[int(a[1:])])
            else:n.inputs[int(a[1:])].default_value=v
        return n
    pos=nd("NewGeometry");no=nd("TexNoise");no.inputs["Scale"].default_value=5;no.inputs["Detail"].default_value=4;fz=nd("VectorMath","MULTIPLY");L(pos.outputs["Position"],fz.inputs[0]);fz.inputs[1].default_value=(1,1,.0);L(fz.outputs[0],no.inputs["Vector"])
    prev=None;cs=[]
    for i in range(5):
        c=nd("CombineXYZ");r=nd("Value");zz=nd("SeparateXYZ");L(pos.outputs["Position"],zz.inputs[0]);lo=nd("Math","MINIMUM",_0=zz.outputs[2]);low=nd("SeparateXYZ");L(c.outputs[0],low.inputs[0]);L(low.outputs[2],lo.inputs[1]);pp=nd("CombineXYZ",_0=zz.outputs[0],_1=zz.outputs[1],_2=lo.outputs[0]);L(pp.outputs[0],(d:=nd("VectorMath","DISTANCE")).inputs[0]);L(c.outputs[0],d.inputs[1]);s=nd("Math","SUBTRACT",_0=d.outputs["Value"],_1=r.outputs[0]);cs.append((c,r));prev=s.outputs[0] if prev is None else nd("Math","MINIMUM",_0=prev,_1=s.outputs[0]).outputs[0]
    dist=nd("Math","ADD",_0=prev,_1=nd("Math","MULTIPLY",_0=nd("Math","SUBTRACT",_0=no.outputs[0],_1=.5).outputs[0],_1=.6).outputs[0]).outputs[0]
    z=nd("SeparateXYZ");L(pos.outputs["Position"],z.inputs[0]); cut=nd("Math","MULTIPLY",_0=nd("Math","LESS_THAN",_0=dist,_1=0).outputs[0],_1=nd("Math","GREATER_THAN",_0=z.outputs[2],_1=.07).outputs[0]).outputs[0]
    on=nd("Value");on.outputs[0].default_value=0
    so=nd("MapRange");L(dist,so.inputs["Value"]);so.inputs["From Min"].default_value=.55;so.inputs["From Max"].default_value=0;so.inputs["To Min"].default_value=.35;so.inputs["To Max"].default_value=.93
    ink=nd("Math","MAXIMUM",_0=so.outputs[0],_1=nd("Math","MULTIPLY",_0=pos.outputs["Backfacing"],_1=.85).outputs[0]).outputs[0]
    bc=P.inputs["Base Color"].links[0].from_socket;mx=N.new("ShaderNodeMix");mx.data_type="RGBA";L(nd("Math","MULTIPLY",_0=ink,_1=on.outputs[0]).outputs[0],mx.inputs[0]);L(bc,mx.inputs[6]);mx.inputs[7].default_value=(.017,.014,.012,1);L(mx.outputs[2],P.inputs["Base Color"])
    ms=N.new("ShaderNodeMixShader");L(nd("Math","MULTIPLY",_0=cut,_1=on.outputs[0]).outputs[0],ms.inputs[0]);L(P.outputs[0],ms.inputs[1]);L(N.new("ShaderNodeBsdfTransparent").outputs[0],ms.inputs[2]);L(ms.outputs[0],out.inputs[0]);BIT.append((cs,on))
for m,st in ((GLASS,1.7),(LIT,7)):   # gece ışığı: camların çoğu yanar
    t=m.node_tree;N=t.nodes;L=t.links.new;P=N["Principled BSDF"];P.inputs["Emission Color"].default_value=(1,.56,.2,1);g=N.new("ShaderNodeNewGeometry");q=N.new("ShaderNodeMath");q.operation="GREATER_THAN";L(g.outputs["Random Per Island"],q.inputs[0]);q.inputs[1].default_value=.42 if m is GLASS else -1;z=N.new("ShaderNodeMath");z.operation="MULTIPLY";z.name="GECE";L(q.outputs[0],z.inputs[0]);z.inputs[1].default_value=0;L(z.outputs[0],P.inputs["Emission Strength"]);m["st"]=st
scene.cycles.transparent_max_bounces=24; scene.cycles.samples=32; 
lamps=[o for o in scene.objects if o.type=="LIGHT"]; bg=w.node_tree.nodes["Background"]
d=Vector((.75,-1,.82)); q=(-d).to_track_quat("-Z","Y"); cam.rotation_euler=q.to_euler(); cd.clip_end=100
made={}
for name,f,m,sc,cz in JOBS:
    if WANT and name+m not in WANT: continue
    if name not in made:
        for c in made.values():
            for o in list(c.objects): bpy.data.objects.remove(o)
        made.clear(); rnd.seed(name); col=bpy.data.collections.new(name); scene.collection.children.link(col); f(); made[name]=col
    ruin,night=m=="_y",m=="_g"; big=sc>5; R2=random.Random(name+"y")
    spots=[(R2.uniform(-1,1)*(1.3 if big else .5),R2.uniform(-1,1)*(.8 if big else .5),R2.uniform(.45,.9) if big else R2.uniform(.4,1.1),R2.uniform(.38,.6) if big else R2.uniform(.26,.42)) for _ in range(5)]
    extra=mark()
    if ruin:
        for i in range(46 if big else 34):
            a=spots[i%5]; s=R2.uniform(.03,.1); lim=1.2 if big else .62; o=box(R2.choice([DCONC,BRICK,CONC,DARK]),max(-lim,min(lim,a[0]+R2.gauss(0,.2))),max(-min(lim,1),min(lim,a[1]-.1+R2.gauss(0,.18))),0,s*1.5,s,s*.8,.004,(R2.uniform(-.5,.5),R2.uniform(-.5,.5),R2.uniform(0,3)))
        for i in range(8): a=spots[i%5]; x,y=a[0]+R2.gauss(0,.15),a[1]+R2.gauss(0,.15); rod(RUST,(x,y,.05),(x+R2.gauss(0,.15),y+R2.gauss(0,.15),R2.uniform(.2,.5)),.01,n=5)
    for cs,on in BIT:
        on.outputs[0].default_value=1 if ruin else 0
        for (c,r),p in zip(cs,spots):
            for i in range(3): c.inputs[i].default_value=p[i]
            r.outputs[0].default_value=p[3]
    for o in lamps: o.hide_render=night
    bg.inputs[1].default_value=0 if night else .8
    for g_ in (GLASS,LIT): g_.node_tree.nodes["GECE"].inputs[1].default_value=g_["st"] if night else 0
    cd.ortho_scale=sc; scene.render.resolution_x=scene.render.resolution_y=round(sc*PPU); cam.location=Vector((0,0,cz))+d.normalized()*12
    scene.render.filepath=os.path.join(OUTD,name+m+".png"); bpy.ops.render.render(write_still=True)
    for o in list(col.objects)[extra:]: bpy.data.objects.remove(o)
