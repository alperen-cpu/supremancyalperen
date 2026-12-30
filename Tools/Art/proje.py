"""Kalkınma zaferinin üç projesi ve roket; ışığı, malzemesi ve çizicisi city.py ile aynı.
Kullanım: blender -b --factory-startup --python proje.py -- <png klasörü> [ad ...]
Sonra: python3 cityadd.py <png klasörü> <Art klasörü>. Boylar şehirden büyük, atlasa sığsın diye çözünürlük biraz düşük: olcu.json yazar."""
import json, os, sys
T = os.path.dirname(os.path.abspath(__file__)); SEHIR = open(T + "/city.py").read().replace("os.path.dirname(os.path.abspath(__file__))", repr(T))
BAS = SEHIR.index("JOBS=[]"); SON = SEHIR.index("# ---- yıkık", BAS); exec(compile(SEHIR[:BAS], "city", "exec"))
HULL=mat("Gövde",[(232,230,224),(214,212,206)],rough=.45,bump=.1,wear=.05,dirt=.1); BLK=mat("Siyah",[(34,35,38),(24,25,28)],rough=.6,wear=.05); ORG=mat("Turuncu",[(196,92,34),(168,74,26)],rough=.7,wear=.2)
def rocket(x,y,z,s=1):
    k=mark()
    cyl(HULL,0,0,.75,.17,1.5,n=40); cyl(BLK,0,0,.95,.173,.1,n=40,bevel=0); cyl(RED,0,0,1.32,.173,.07,n=40,bevel=0); cyl(BLK,0,0,1.55,.15,.12,n=40)
    cyl(HULL,0,0,1.95,.14,.72,n=40); cyl(RED,0,0,2.2,.143,.05,n=40,bevel=0)
    loft(HULL,[(2.3,.14,.14,0,0),(2.38,.18,.18,0,0),(2.62,.18,.18,0,0),(2.8,.13,.13,0,0),(2.93,.06,.06,0,0),(3.0,.012,.012,0,0)],axis="z")
    for a in (0,1.571,3.142,4.712):
        c,q=math.cos(a+.5),math.sin(a+.5); cyl(HULL,.25*c,.25*q,.5,.085,1.0,n=24); cyl(HULL,.25*c,.25*q,1.1,.085,.22,n=24,r2=.01); cyl(BLK,.25*c,.25*q,.06,.088,.12,n=24); cyl(DARK,.25*c,.25*q,-.05,.07,.1,n=20,r2=.045)
    cyl(DARK,0,0,-.06,.12,.13,n=24,r2=.07); since(k,s,(x,y,z))
def lattice(x,y,h,w=.15,m=ORG):
    for a in (-w,w):
        for b in (-w,w): rod(m,(x+a,y+b,0),(x+a,y+b,h),.016,n=6)
    n=int(h/.28)
    for i in range(n):
        z=i*h/n; zz=(i+1)*h/n
        for p,q in (((-w,-w),(w,-w)),((w,-w),(w,w)),((w,w),(-w,w)),((-w,w),(-w,-w))):
            rod(m,(x+p[0],y+p[1],z),(x+q[0],y+q[1],zz),.009,n=5); rod(m,(x+p[0],y+p[1],zz),(x+q[0],y+q[1],zz),.009,n=5)
def dish(x,y,s=1):
    k=mark(); rod(STEEL,(0,0,0),(0,0,.3),.03); d=loft(HULL,[(0,.03,.03,0,0),(.03,.16,.16,0,0),(.1,.28,.28,0,0)],axis="z"); d.location=(0,0,.36); d.rotation_euler=(.85,0,.5); since(k,s,(x,y,0))
def bigcrane(X,Y,h,a):
    for p in (-.06,.06):
        for q in (-.06,.06): rod(YELL,(X+p,Y+q,0),(X+p,Y+q,h),.014,n=6)
    for i in range(int(h/.2)): rod(YELL,(X-.06,Y-.06,i*.2),(X+.06,Y-.06,i*.2+.2),.009,n=5); rod(YELL,(X+.06,Y-.06,i*.2),(X+.06,Y+.06,i*.2+.2),.009,n=5)
    c,s=math.cos(a),math.sin(a); rod(YELL,(X-.5*c,Y-.5*s,h),(X+1.5*c,Y+1.5*s,h),.026,n=6); rod(YELL,(X,Y,h),(X,Y,h+.3),.02,n=6); rod(YELL,(X,Y,h+.3),(X+1.2*c,Y+1.2*s,h),.007,n=5); box(CONC,X-.42*c,Y-.42*s,h-.18,.18,.16,.16,.004); rod(DARK,(X+1.1*c,Y+1.1*s,h),(X+1.1*c,Y+1.1*s,h-.7),.007,n=5)
def nukleer():
    patch(2.25,1.7,DCONC,1); cooling(-1.25,.85,1.9,.62); cooling(.05,1.15,1.9,.62)
    for x in (-.55,.45):
        cyl(CONC,x,-.25,.36,.4,.72,n=48); ball(HULL,x,-.25,.72,.4,(1,1,.72)); ring(YELL,x,-.25,.7,.402,.014); ring(STEEL,x,-.25,.36,.402,.01)
    hall(.95,2.0,-.2,.42,.5,[]); chimney(1.25,.75,1.9,.06); tanksilo(1.6,.75); tanksilo(-1.45,-.35); flatb(-1.35,-1.0,.7,.34,2,PLA[1])
    for z in (.2,.32): rod(STEEL,(-.55,-.72,z),(1.4,-.72,z),.026)
    for i in range(4): x=.0+i*.42; box(STEEL,x,-1.2,0,.16,.16,.2,.005); rod(DARK,(x,-1.2,.2),(x,-1.2,.42),.01,n=6)
    lattice(1.75,-1.15,1.1,.09,STEEL)
def liman():
    patch(2.35,1.65,WATER,6,-.03); box(DCONC,-.1,.6,-.03,3.9,1.5,.1,.01); R=random.Random(4)
    for i in range(9):
        for j in range(3):
            for l in range(R.randint(1,4)): box(R.choice([RED,OLIVE,ORG,NAVY,HULL,YELL]),-1.75+i*.36,.75+j*.2,.07+l*.13,.33,.15,.125,.004)
    for x in (-1.15,.0,1.15):
        for a in (-.22,.22):
            for y in (.05,.48): rod(RED,(x+a,y,.07),(x+a,y,1.25),.028,n=8)
            rod(RED,(x+a,.05,.7),(x+a,.48,.7),.02,n=6)
        box(RED,x,.26,1.25,.5,.5,.07,.004); box(RED,x,-.35,1.28,.12,1.7,.07,.004); rod(RED,(x,.3,1.3),(x,.3,1.75),.025,n=8); rod(RED,(x,.3,1.75),(x,-1.1,1.33),.009,n=5); box(HULL,x,-.1,1.12,.16,.16,.13,.004); rod(DARK,(x,-.6,1.28),(x,-.6,.75),.006,n=5)
    k=mark(); flat(NAVY,[(-1.55,-.22),(1.25,-.22),(1.7,0),(1.25,.22),(-1.55,.22)],0,.3,.02); flat(RED,[(-1.56,-.225),(1.25,-.225),(1.705,0),(1.25,.225),(-1.56,.225)],-.03,.05,.0)
    for i in range(10):
        for j in range(3):
            for l in range(R.randint(1,3)): box(R.choice([RED,OLIVE,ORG,NAVY,HULL,YELL]),-1.05+i*.23,-.14+j*.14,.3+l*.12,.21,.125,.115,.004)
    box(HULL,-1.36,0,.3,.26,.4,.52,.01); windows([-1.3],-.205,.6,.12,.06); cyl(ORG,-1.42,0,.92,.06,.2,n=16); since(k,1,(.05,-.6,0))
    flatb(1.65,1.05,.4,.4,4,PLA[1])
def uzay(l):
    patch(2.3,1.75,DCONC,4); cyl(CONC,.55,-.25,.05,.78,.12,n=48); ring(YELL,.55,-.25,.112,.7,.012); box(DARK,.55,-.25,.1,.44,.44,.03,.004); box(CONC,.55,-.95,-.01,.4,.9,.05,.004)
    k=mark(); box(HULL,0,0,0,.95,.8,1.45,.012); box(BLK,0,-.405,.05,.5,.02,1.25,.003); box(RED,-.39,-.405,1.0,.09,.02,.32,.002); box(STEEL,.2,.1,1.45,.3,.3,.09,.004); wins(0,0,.95,.8,.1,1.2,5,.19,.05,.3) if 0 else None; since(k,1,(-1.45,.75,0))
    flatb(-1.35,-.75,.8,.4,2,PLA[1]); dish(-.55,-1.1,1.1); dish(-.55,1.15,1.3)
    for y in (.75,1.2): ball(HULL,1.7,y,.3,.24); 
    for y in (.75,1.2):
        for a in range(4): rod(STEEL,(1.7+.15*math.cos(a*1.57),y+.15*math.sin(a*1.57),0),(1.7+.15*math.cos(a*1.57),y+.15*math.sin(a*1.57),.2),.014,n=6)
    for x,y in ((-.15,-1.15),(1.3,-1.1),(1.45,.35),(-.1,.45)): rod(STEEL,(x,y,0),(x,y,2.3 if l==2 else 1.2),.018,.008); 
    if l==2:
        lattice(1.05,-.05,2.9,.16)
        for z in (.9,1.7,2.4): box(ORG,.82,-.13,.0+z,.3,.09,.05,.004)
        if not globals().get("BOS"): rocket(.55,-.25,.16,.92)
    else:
        lattice(1.05,-.05,1.35,.16); k=mark(); cyl(HULL,0,0,.5,.17,1.0,n=40); cyl(BLK,0,0,.95,.173,.1,n=40,bevel=0); cyl(DARK,0,0,1.0,.15,.02,n=30); since(k,.92,(.55,-.25,.16))
        for z in (.3,.6,.9):
            for a in (-.26,.26):
                rod(YELL,(.55+a,-.51,z),(.55+a,.01,z),.012,n=6); rod(YELL,(.29,-.25+a,z),(.81,-.25+a,z),.012,n=6)
        for a in (-.26,.26):
            for b in (-.26,.26): rod(YELL,(.55+a,-.25+b,.1),(.55+a,-.25+b,1.05),.012,n=6)
        bigcrane(-.25,.35,2.5,-.55); bigcrane(1.5,-.75,2.0,2.5)
        for i in range(3): box(RUST,-.05+i*.2,-.95,.0,.16,.3,.1,.004)
def uzay3():
    global BOS
    BOS=1; uzay(2); BOS=0
PPU = 92
SIZE = {"proje-santral": (nukleer, 5.4, .6), "proje-liman": (liman, 5.4, .4), "proje-uzay1": (lambda: uzay(1), 5.6, .85), "proje-uzay2": (uzay3, 5.6, .7), "roket": (lambda: rocket(0, 0, 0), 3.8, 1.45)}
JOBS = [(n, f, m, sc, cz) for n, (f, sc, cz) in SIZE.items() for m in (("",) if n == "roket" else ("", "_g"))]
json.dump({n: dict(ppu=PPU, cz=cz) for n, (f, sc, cz) in SIZE.items()}, open(os.path.join(OUTD, "olcu.json"), "w"))
exec(compile(SEHIR[SON:], "city", "exec"))
