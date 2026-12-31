"""Ticaret yollarının konteyner TIR'ı ve yük gemisi, live.py'nin sahnesiyle; tradepack.py ikisini oyuna dizer.
Kullanım: blender -b --factory-startup --python trade.py -- <klasör> yok"""
import os, random
T=os.path.dirname(os.path.abspath(__file__)); src=open(T+"/live.py").read().replace("os.path.dirname(os.path.abspath(__file__))",repr(T)); i=src.index('if KIND == "tank":'); exec(compile(src[:i],"live","exec"))
HULLW=mat("Beyaz",[(236,234,228),(222,220,214)],rough=.5,bump=.08,wear=.04,dirt=.15); NAV=mat("Lacivert",[(30,62,104),(24,50,88)],rough=.55,wear=.08,dirt=.2); ORG=mat("Turuncu",[(214,104,34),(190,88,28)],rough=.65,wear=.12,dirt=.2); GRN=mat("Yeşil",[(48,116,84),(38,98,70)],rough=.65,wear=.12,dirt=.2); REDC=mat("Kırmızı2",[(176,46,38),(152,38,32)],rough=.6,wear=.12,dirt=.2)
def boya(n,c,r=.38): return mat(n,[c,dark(c,.93)],rough=r,bump=.03,wear=.02,dirt=.12)
AK=boya("Ak",(226,226,222)); LAC=boya("Lac",(24,48,92)); KIR=boya("Kir",(150,28,26)); YES=boya("Yes",(34,78,62)); GRI=boya("Gri",(120,126,132),.5); KOYU=boya("Koyu",(38,41,46),.6); SAC=mat("Krom",[(196,200,204),(176,180,186)],.9,.22,bump=.02,wear=0,dirt=.1); LAS=mat("Lastik",[(24,24,26),(18,18,20)],rough=.92,bump=.2,wear=0,dirt=.35); BRN=mat("Branda",[(176,168,146),(160,152,130)],rough=.95,bump=.35,grain=70,wear=.03,dirt=.25); STOP=mat("Stop",[(190,24,20)],rough=.3,wear=0,dirt=0); KONT=boya("Kont",(34,92,120),.6); PAS=boya("Pas",(146,66,36),.65)
def teker(x,r=.2,cift=False):
    for s in (-1,1):
        cyl(LAS,x,s*.4,r,r,.17,(pi/2,0,0),40,bevel=.035); cyl(SAC,x,s*.487,r,r*.58,.016,(pi/2,0,0),28); cyl(KOYU,x,s*.492,r,r*.36,.02,(pi/2,0,0),20); cyl(SAC,x,s*.5,r,r*.17,.03,(pi/2,0,0),12)
def cekici(R,S):   # Avrupa tipi yüksek kabin; R gövde, S şerit; burun +x, ön yüz x=2.12
    box(KOYU,1.25,0,.27,1.75,.42,.13,.02); teker(1.8); teker(.78)
    poly(R,[(1.36,.4),(2.1,.36),(2.13,.52),(2.12,.86),(2.04,1.28),(1.95,1.4),(1.36,1.44)],-.45,.45,.045)
    poly(R,[(1.3,1.38),(1.98,1.38),(1.84,1.52),(1.52,1.66),(1.3,1.68)],-.41,.41,.04)
    box(GLASS,2.075,0,.88,.03,.8,.36,.012,(0,-.2,0)); box(KOYU,2.1,0,.835,.05,.84,.035,.006,(0,-.2,0)); box(S,2.0,0,1.27,.14,.86,.045,.015,(0,-.2,0))
    box(KOYU,2.128,0,.55,.02,.66,.24,.01)
    for z in (.58,.65,.72): box(SAC,2.141,0,z,.012,.6,.018,.003)
    box(S,2.12,0,.27,.09,.94,.2,.025); box(KOYU,2.166,0,.3,.01,.4,.1,.004)
    for s in (-1,1):
        box(LIT,2.165,s*.35,.35,.016,.17,.075,.006); box(SAC,2.158,s*.35,.335,.016,.2,.105,.01)
        box(GLASS,1.8,s*.452,.9,.36,.014,.3,.01); box(KOYU,1.585,s*.452,.62,.012,.012,.62,0); box(SAC,1.65,s*.462,.8,.07,.012,.02,.003); box(GLASS,1.46,s*.452,.98,.13,.012,.2,.008)
        rod(KOYU,(2.0,s*.45,1.22),(2.1,s*.57,1.2),.011); box(KOYU,2.09,s*.575,.94,.045,.075,.25,.012)
        box(KOYU,1.8,s*.43,.4,.52,.06,.05,.015); box(S,1.62,s*.456,.5,.5,.012,.09,.003)
        cyl(SAC,1.18,s*.36,.36,.115,.42,(0,pi/2,0),28,bevel=.02); box(LIT,1.76+0*s,s*.3,1.575,.03,.06,.025,.004)
    box(KOYU,.85,0,.42,.62,.6,.05,.015); box(KOYU,1.27,0,.5,.05,.7,.75,.01)
    for s in (-1,1): cyl(SAC,1.26,s*.38,1.1,.03,1.2,n=16)
def dorse(x0=-2.35,x1=1.12):
    box(KOYU,(x0+x1)/2,0,.4,x1-x0,.5,.09,.01); teker(-1.9); teker(-1.46); teker(-1.02)
    for s in (-1,1):
        box(KOYU,-1.46,s*.43,.42,1.34,.12,.03,.01); box(GRI,-.2,s*.46,.22,.98,.02,.2,.008); rod(KOYU,(.62,s*.3,.05),(.62,s*.3,.42),.03,n=10)
    box(KOYU,x0,0,.24,.05,.9,.13,.01)
    for s in (-1,1): box(STOP,x0-.03,s*.36,.27,.012,.14,.07,.004)
def kasa(m,x0,x1,z0,z1,y=.47): box(m,(x0+x1)/2,0,z0,x1-x0,y*2,z1-z0,.025)
def konteyner():   # lacivert çekici, iki ayrı konteyner
    cekici(LAC,AK); dorse()
    for m,a,b in ((KONT,-2.35,-.66),(PAS,-.6,1.08)):
        kasa(m,a,b,.49,1.5,.455)
        n=int((b-a)/.088)
        for s in (-1,1):
            for i in range(1,n): box(m,a+i*(b-a)/n,s*.46,.56,.042,.022,.87,.006)
            for z in (.5,1.445): box(m,(a+b)/2,s*.462,z,b-a,.03,.055,.006)
            for x in (a+.03,b-.03): box(m,x,s*.462,.5,.06,.03,1.0,.006)
            box(AK,(a+b)/2+.42,s*.4745,1.17,.42,.004,.13,.001)
        for i in range(1,n): box(m,a+i*(b-a)/n,0,1.495,.042,.8,.014,.004)
        for x in (a,b):
            for y in (-.25,-.1,.1,.25): rod(SAC,(x,y,.55),(x,y,1.44),.009,n=8)
def gemi():
    R=random.Random(7)
    flat(NAV,[(-2.5,-.36),(-2.6,-.2),(-2.6,.2),(-2.5,.36),(1.9,.4),(2.45,.2),(2.75,0),(2.45,-.2),(1.9,-.4)],0,.42,.03)
    flat(REDC,[(-2.51,-.365),(-2.61,-.2),(-2.61,.2),(-2.51,.365),(1.9,.405),(2.46,.2),(2.77,0),(2.46,-.2),(1.9,-.405)],-.05,.1,0)
    flat(HULLW,[(1.95,-.34),(2.4,-.17),(2.66,0),(2.4,.17),(1.95,.34)],.42,.1,.01)
    for i in range(9):
        for j in range(4):
            for l in range(R.choice([2,3,3,4])): box(R.choice([ORG,GRN,REDC,HULLW,NAV,ORG]),-1.45+i*.38,-.285+j*.19,.42+l*.165,.36,.18,.158,.006)
    box(HULLW,-2.12,0,.42,.5,.72,.85,.02); box(HULLW,-2.08,0,1.27,.36,.86,.14,.015); box(GLASS,-1.895,0,1.3,.012,.8,.08,.002)
    for z in (.6,.8,1.0): box(GLASS,-1.866,0,z,.012,.6,.07,.002)
    cyl(ORG,-2.4,0,1.3,.11,.4,n=24); rod(HULLW,(-2.05,0,1.4),(-2.05,0,1.75),.018)
for n,f,u,q in (("konteyner",konteyner,5.4,95),("gemi",gemi,6.4,60)):
    start(n); f(); e=root(list(col.objects),n); pin(e); os_=list(col.objects)
    for k in range(0,16): face(e,k,16); shot(f"{n}_{k:02}",u,q,.6)
    for o in os_: o.hide_render=True
