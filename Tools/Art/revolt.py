"""İsyan sahneleri: toplanan halk, barikattaki isyancılar, bayrağın çevresindekiler. Kullanım:
blender -b --factory-startup --python revolt.py -- <çıkış klasörü> [sahne ...], sonra revoltpack.py"""
import sys, os, math, random
A=sys.argv[sys.argv.index("--")+1:]; OUT=A[0]; WH=A[1:]; T=os.path.dirname(os.path.abspath(__file__))
sys.argv=["x","--",OUT,"asker"]
src=open(T+"/live.py").read(); src=src[:src.index("\nif KIND")]
src=src.replace('os.path.dirname(os.path.abspath(__file__))',repr(T))
exec(compile(src,"live","exec"))
scene.cycles.samples=40
J=[mat("Ceket%d"%i,t,scale=9,rough=.95,bump=.4,wear=0) for i,t in enumerate([[(120,38,32),(98,30,26)],[(46,62,92),(36,50,76)],[(150,146,136),(128,124,114)],[(58,56,54),(42,41,40)],[(150,112,56),(126,94,46)],[(66,88,70),(52,72,58)]])]
P=[mat("Pantol%d"%i,t,scale=9,rough=.95,bump=.3,wear=0) for i,t in enumerate([[(52,60,78),(42,50,66)],[(40,40,42),(32,32,34)],[(104,92,72),(88,78,62)]])]
HAIR=mat("Saç",[(30,24,20),(22,18,15)],rough=.9,wear=0,dirt=0); BLACK=mat("Kara",[(26,26,28),(18,18,20)],rough=.95,bump=.4,wear=0,dirt=.2); SCARF=mat("Fular",[(140,30,26),(110,24,22)],rough=.95,wear=0); TYRE=mat("Lastik",[(28,28,28),(18,18,18)],rough=.9,wear=.1)
fm=None   # ülke bayraklarını oyun çizer
def civ(at,turn,j,p,arms,hold=None,step=.1,mask=False,vest=None,size=1.):
    m=mark(); pz=.92; k=lambda s:s*step
    for s in (1,-1): limb(p,[(0,s*.085,pz),(k(s)+.04,s*.1,.5),(k(s)*1.6,s*.11,.1)],[.1,.075,.055]); rod(BOOT,(k(s)*1.6-.07,s*.11,.05),(k(s)*1.6+.14,s*.12,.04),.055,.045)
    loft(j,[(pz-.1,.115,.16,0,0),(pz+.05,.12,.165,0,0),(pz+.25,.115,.17,.01,0),(pz+.45,.12,.185,.02,0),(pz+.55,.1,.17,.02,0),(pz+.62,.06,.08,.02,0)],axis="z",sq=2.4)
    if vest: loft(vest,[(pz+.12,.14,.17,.01,0),(pz+.42,.145,.18,.02,0),(pz+.5,.12,.15,.02,0)],axis="z",sq=3)
    hz=pz+.77; rod(SKIN,(.02,0,pz+.58),(.04,0,hz),.05); ball(SKIN,.05,0,hz,.092,(1.02,.85,1.18)); ball(HAIR if not mask else BLACK,.03,0,hz+.03,.1,(1.02,.92,1.05))
    if mask: ball(SCARF if mask==2 else BLACK,.065,0,hz-.04,.088,(1.05,.95,.75))
    for s,a in zip((1,-1),arms):
        e,h=a; limb(j,[(.02,s*.19,pz+.5),e,h],[.07,.055,.042]); ball(SKIN,*h,.048)
    if hold: hold()
    since(m,size,(at[0],at[1],0),turn)
UP=lambda s,h=1.0:((.1,s*.3,1.55),(.14,s*.26,1.55+.32*h)); DOWN=lambda s:((-.02,s*.29,1.15),(.12,s*.27,.92)); FW=lambda s:((.18,s*.26,1.2),(.42,s*.12,1.25))
def flag(x,y,h,w,m,z0=0,turn=-.6):
    if m is fm: return
    rod(WOOD if h<4 else GUN,(x,y,z0),(x,y,z0+h),.03 if h<4 else .05)
    N=24; V=[];Fc=[];uv=[]; hh=w*.66
    for i in range(N+1):
        d=i/N*w; q=.12*w*.5*math.sin(i/N*8.)*(i/N)
        px=x+d*math.cos(turn)-q*math.sin(turn); py=y+d*math.sin(turn)+q*math.cos(turn)
        for t in (0,1): V.append((px,py,z0+h-.05-hh*(1-t)-.1*d*d/w)); 
    for i in range(N): Fc.append((2*i,2*i+2,2*i+3,2*i+1)); uv+= [(i/N,0),((i+1)/N,0),((i+1)/N,1),(i/N,1)]
    o=put(obj("Bez",V,Fc),m); l=o.data.uv_layers.new(name="u")
    for i,c in enumerate(uv): l.data[i].uv=c
    for f in o.data.polygons: f.use_smooth=True
CAM=math.atan2(-1,.75)   # kameraya bakış yönü
def gun(up=0):
    def f():
        m=mark(); rifle(); since(m,.62,(.42,-.05,1.28)); col.objects[-1].rotation_euler=(0,-up,0)
    return f
def gunup():
    m=mark(); rifle(); since(m,.62,(.14,-.26,1.98)); col.objects[-1].rotation_euler=(0,-1.2,0)
def mil(at,turn,i,cheer=False):
    j=[BLACK,J[3],J[5],J[4]][i%4]; civ(at,turn,j,P[(i+1)%3],((UP(1) if cheer else FW(1)),(UP(-1) if cheer else ((-.05,-.3,1.16),(.24,-.08,1.22)))),gunup if cheer else gun(.05),.14,1+(i%2),VEST if i%2 else None)
def tyre(x,y,z,tilt=0):
    bpy.ops.mesh.primitive_torus_add(major_radius=.3,minor_radius=.12,location=(x,y,z),rotation=(tilt,0,random.random()*3)); o=bpy.context.object; put(o,TYRE,0,True)
def crowd(n,seed,rx,ry,flags,m):
    R=random.Random(seed); pts=[]
    while len(pts)<n:
        a,r=R.random()*6.28,R.random()**.5; q=(rx*r*math.cos(a),ry*r*math.sin(a))
        if all((q[0]-w[0])**2+(q[1]-w[1])**2>.38 for w in pts): pts.append(q)
    for i,q in enumerate(pts):
        k=R.random(); arms=(UP(1,.8+R.random()*.4) if k<.55 else DOWN(1), UP(-1,.8+R.random()*.4) if k>.3 else DOWN(-1))
        civ(q,CAM+R.uniform(-.7,.7),R.choice(J),R.choice(P),arms,None,R.uniform(.03,.14),0,None,R.uniform(.93,1.05))
        if i<flags: flag(q[0]+.1,q[1]-.25,2.9,1.25,m,.9 if False else 0,-.3)
def barricade():
    R=random.Random(4); random.seed(2)
    for i in range(9):
        x=-1.9+i*.47; tyre(x,-.75+R.uniform(-.12,.12),.13); 
        if i%4!=3: tyre(x+.12,-.75+R.uniform(-.1,.1),.36)
        if i%3==1: tyre(x+.2,-.7,.6,.4)
    for i in range(7):
        a=R.uniform(-.5,.5); x=-1.7+i*.55; box(WOOD,x,-.5,.3,.09,1.3,.05,.005,(R.uniform(.3,.9),a,R.uniform(-.8,.8)))
    for i in range(6): box(SAND,-1.6+i*.6,-1.15,0,.42,.26,.16,.05,(0,0,R.uniform(-.3,.3)))
start("zemin"); floor()
def scene_(name,make,units,ppu,h):
    if WH and name not in WH: return
    start(name); make(); os_=list(col.objects); root(os_,name); shot(name,units,ppu,h)
    for o in os_: o.hide_render=True
KB=mat("KaraBez",[(16,16,18),(24,24,26)],rough=.95,wear=0,dirt=0)
scene_("halk",lambda:crowd(20,5,2.4,1.7,2,fm),7.2,64,.9)
def isy():
    barricade()
    for i,(x,y) in enumerate([(-1.5,.25),(-.6,.5),(.35,.2),(1.3,.45),(2.0,.1)]): mil((x,y),CAM+[-.2,.25,-.1,.3,.1][i],i)
    flag(.0,1.1,3.0,1.5,KB,0,-.3)
scene_("isyanci",isy,7.2,64,.9)
def dog():
    for i in range(6): a=.2+i*1.05; mil((1.25*math.cos(a),1.05*math.sin(a)),CAM+[-.5,.2,.5,-.2,.3,0][i],i,True)
    m=mark(); crowd(16,9,2.9,2.1,0,fm)
    flag(0,0,4.6,2.5,fm,0,-.25)
scene_("dirilis",dog,8.4,60,1.6)
