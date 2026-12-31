"""Madalyalar, vitrin ve rütbe levhaları: eskitilmiş metal, oyunun kendi modellerinden kabartma, kadife.
Kullanım: blender -b --factory-startup --python medal.py -- <iş> ...
  tek <klasör> <ad,ad|hepsi>   her madalyanın üç metali büyük;  vitrin <klasör> <yok|bronz|gumus|altin>;  rutbe <klasör> <en>
Sonra: python3 medalpack.py <klasör>"""
import sys, os, math, random
A=sys.argv[sys.argv.index("--")+1:]; T=os.path.dirname(os.path.abspath(__file__))
sys.argv=["x","--","-","-","yok"]; exec(compile(open(T+"/icons.py").read(),"icons","exec"))
p=open(T+"/proje.py").read(); i=p.index("HULL=mat("); exec(p[i:p.index("def lattice")])
q=open(T+"/trade.py").read(); src=q[q.index("HULLW=mat("):q.index("\n",q.index("HULLW=mat("))]; exec(src); exec(q[q.index("def gemi"):q.index("for n,f,u,q in")])
for o in list(bpy.data.objects):
    if o.type in("LIGHT","CAMERA"): bpy.data.objects.remove(o)
S=scene; ROOT=bpy.data.collections.new("Sahne"); S.collection.children.link(ROOT); sin,cos=math.sin,math.cos
FONT=bpy.data.fonts.load(T+"/../../Assets/Game/UI/Fonts/Lato-Black.ttf")
def nmat(n): m=bpy.data.materials.new(n); m.use_nodes=True; t=m.node_tree; return m,t,t.nodes["Principled BSDF"],t.links.new
def antique(n,hi,lo,rough=.3):   # çukurda patina, sırtta parlak metal, ince çizik
    m,t,b,L=nmat(n); N=t.nodes.new; ao=N("ShaderNodeAmbientOcclusion"); ao.samples=8; ao.inputs["Distance"].default_value=.09
    no=N("ShaderNodeTexNoise"); no.inputs["Scale"].default_value=9; no.inputs["Detail"].default_value=9; no.inputs["Roughness"].default_value=.7
    ad=N("ShaderNodeMath"); ad.operation="MULTIPLY_ADD"; ad.inputs[1].default_value=.42; L(no.outputs[0],ad.inputs[0]); pw=N("ShaderNodeMath"); pw.operation="SUBTRACT"; pw.inputs[1].default_value=.21; L(ao.outputs["AO"],pw.inputs[0]); L(pw.outputs[0],ad.inputs[2])
    r=N("ShaderNodeValToRGB"); e=r.color_ramp.elements; e[0].position=.42; e[0].color=lin(lo); e[1].position=.86; e[1].color=lin(hi); L(ad.outputs[0],r.inputs[0]); L(r.outputs[0],b.inputs["Base Color"])
    b.inputs["Metallic"].default_value=1; mr=N("ShaderNodeMapRange"); mr.inputs[1].default_value=.35; mr.inputs[2].default_value=.95; mr.inputs[3].default_value=.72; mr.inputs[4].default_value=rough; L(ad.outputs[0],mr.inputs[0]); L(mr.outputs[0],b.inputs["Roughness"])
    s=N("ShaderNodeTexNoise"); s.inputs["Scale"].default_value=55; s.inputs["Detail"].default_value=4; bu=N("ShaderNodeBump"); bu.inputs["Strength"].default_value=.12; bu.inputs["Distance"].default_value=.012; L(s.outputs[0],bu.inputs["Height"]); L(bu.outputs[0],b.inputs["Normal"]); return m
MET={"altin":antique("AntikAltın",(226,176,92),(44,27,12)),"gumus":antique("AntikGümüş",(196,198,200),(30,32,36)),"bronz":antique("AntikBronz",(170,104,62),(30,18,12),.36)}
def enamel(c): m,t,b,L=nmat("Mine"); b.inputs["Base Color"].default_value=lin(c); b.inputs["Roughness"].default_value=.22; b.inputs["Coat Weight"].default_value=.5; return m
def cloth_(cols):   # şeritli, dokuma kurdele; şerit x'e göre
    m,t,b,L=nmat("Kurdele"); N=t.nodes.new; uv=N("ShaderNodeUVMap"); sp=N("ShaderNodeSeparateXYZ"); L(uv.outputs[0],sp.inputs[0]); r=N("ShaderNodeValToRGB"); r.color_ramp.interpolation="CONSTANT"; e=r.color_ramp.elements; tot=sum(c[1] for c in cols); x=0
    e.remove(e[1])
    for k,(c,w) in enumerate(cols):
        z=e[0] if k==0 else e.new(x/tot); z.position=x/tot; z.color=lin(c); x+=w
    L(sp.outputs[0],r.inputs[0]); wv=N("ShaderNodeTexWave"); wv.bands_direction="Y"; wv.inputs["Scale"].default_value=17; wv.inputs["Distortion"].default_value=.6; wv.inputs["Detail"].default_value=2; L(uv.outputs[0],wv.inputs[0])
    n2=N("ShaderNodeTexNoise"); n2.inputs["Scale"].default_value=5; n2.inputs["Detail"].default_value=8; mx=N("ShaderNodeMix"); mx.data_type="RGBA"; mx.blend_type="MULTIPLY"; mx.inputs[0].default_value=.75; g=N("ShaderNodeMapRange"); g.inputs[3].default_value=.45; g.inputs[4].default_value=1.15; mu=N("ShaderNodeMath"); mu.operation="ADD"; mu.use_clamp=True; mu.inputs[1].default_value=0; ml=N("ShaderNodeMath"); ml.operation="MULTIPLY_ADD"; ml.inputs[1].default_value=.35; L(wv.outputs["Fac"],ml.inputs[0]); L(n2.outputs[0],ml.inputs[2]); L(ml.outputs[0],g.inputs[0]); L(r.outputs[0],mx.inputs[6]); L(g.outputs[0],mx.inputs[7]); L(mx.outputs[2],b.inputs["Base Color"])
    b.inputs["Roughness"].default_value=.9; b.inputs["Sheen Weight"].default_value=.35; bu=N("ShaderNodeBump"); bu.inputs["Strength"].default_value=.5; bu.inputs["Distance"].default_value=.006; L(wv.outputs["Fac"],bu.inputs["Height"]); L(bu.outputs[0],b.inputs["Normal"]); return m
def velvet(c,sheen=.5):
    m,t,b,L=nmat("Kadife"); N=t.nodes.new; b.inputs["Roughness"].default_value=1; b.inputs["Specular IOR Level"].default_value=.1; b.inputs["Sheen Weight"].default_value=sheen; b.inputs["Sheen Roughness"].default_value=.4; b.inputs["Sheen Tint"].default_value=lin(tuple(min(255,int(v*2+30)) for v in c)); no=N("ShaderNodeTexNoise"); no.inputs["Scale"].default_value=2.2; no.inputs["Detail"].default_value=7; r=N("ShaderNodeValToRGB"); r.color_ramp.elements[0].position=.35; r.color_ramp.elements[1].position=.7; r.color_ramp.elements[0].color=lin(tuple(int(v*.62) for v in c)); r.color_ramp.elements[1].color=lin(c); L(no.outputs[0],r.inputs[0]); L(r.outputs[0],b.inputs["Base Color"])
    f=N("ShaderNodeTexNoise"); f.inputs["Scale"].default_value=170; bu=N("ShaderNodeBump"); bu.inputs["Strength"].default_value=.35; bu.inputs["Distance"].default_value=.01; L(f.outputs[0],bu.inputs["Height"]); L(bu.outputs[0],b.inputs["Normal"]); return m
# ---- yapı taşları: ön yüz -y, x sağ, z yukarı
def P(pts,m,h0,h1,bev=.01): o=poly(m,pts,-h0,-h1,bev); 
def circ(r,n=96,cx=0,cz=0): return [(cx+r*cos(2*pi*i/n),cz+r*sin(2*pi*i/n)) for i in range(n)]
def lathe(m,prof,n=128):   # (yarıçap, yükseklik)
    V=[(r*cos(2*pi*i/n),-h,r*sin(2*pi*i/n)) for r,h in prof for i in range(n)]; F=[(k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i) for k in range(len(prof)-1) for i in range(n)]; o=put(obj("Torna",V,F),m,0,True); e=o.modifiers.new("k","EDGE_SPLIT"); e.split_angle=.6
def star(k,R,r,h,m,h0=0,a0=pi/2,tr=None):
    V=[(0,-h0-h,0)]+[((R if i%2==0 else r)*cos(a0+pi*i/k),-h0-(0 if i%2==0 else h*.3),(R if i%2==0 else r)*sin(a0+pi*i/k)) for i in range(2*k)]; n=2*k; V+=[(x,.0-h0+.012,z) for x,_,z in V[1:]]
    o=put(obj("Yıldız",V,[(0,1+i,1+(i+1)%n) for i in range(n)]+[(1+i,1+(i+1)%n,n+1+(i+1)%n,n+1+i) for i in range(n)]),m,.003)
    if tr: o.location=(tr[0],0,tr[1])
def spears(k,R0,Rs,m,w=.8):   # farklı boyda, sırtlı ışınlar
    for i in range(k):
        a=2*pi*i/k+pi/2; q=Rs[i%len(Rs)]; d=pi/k*w; V=[(R0*cos(a-d),-.0,R0*sin(a-d)),(R0*cos(a+d),-.0,R0*sin(a+d)),(q*cos(a+d*.72),-.0,q*sin(a+d*.72)),((q+.035)*cos(a),0,(q+.035)*sin(a)),(q*cos(a-d*.72),0,q*sin(a-d*.72)),(R0*cos(a),-.024,R0*sin(a)),(q*.985*cos(a),-.03,q*.985*sin(a))]
        put(obj("Işın",V,[(0,5,6,4),(1,2,6,5),(2,3,6),(3,4,6),(0,1,5)]),m,.002)
def leaf(m,x,z,a,L,w,h):
    n=8; V=[]; F=[]
    for i in range(n+1):
        u=i/n; b=w*sin(pi*min(1,u**.8))**.9 if 0<u<1 else 0; y=h+.022*sin(pi*u)
        for v,d in ((-b,-.008),(0,.012),(b,-.008)): V.append((x+u*L*cos(a)-v*sin(a),-(y+d),z+u*L*sin(a)+v*cos(a)))
    for i in range(n):
        for j in(0,1): k=i*3+j; F.append((k,k+1,k+4,k+3))
    o=put(obj("Yaprak",V,F),m,0,True); s=o.modifiers.new("s","SOLIDIFY"); s.thickness=.008
def wreath(m,R,h,n=13,L=.15,w=.032,end=.86):
    for s in(-1,1):
        for i in range(n):
            a=-pi/2+s*(.1+i*(pi*end)/(n-1)); x,z=R*cos(a),R*sin(a); t=a+s*pi/2
            for k,l in((.5,1),(-.5,1),(0,.8)): leaf(m,x,z,t+k,L*l*(1-.25*i/n),w,h+(.01 if k==0 else 0))
        rod(m,(R*cos(-pi/2),-h,R*sin(-pi/2)),(R*cos(-pi/2+s*.1),-h,R*sin(-pi/2+s*.1)),.008)
def text(m,s,x,z,size,h,rot=0,d=.012):
    c=bpy.data.curves.new("Yazı","FONT"); c.body=s; c.font=FONT; c.size=size; c.align_x="CENTER"; c.align_y="CENTER"; c.extrude=d; c.bevel_depth=.0018; c.resolution_u=4; o=bpy.data.objects.new("Yazı",c); col.objects.link(o); c.materials.append(m); o.matrix_world=Matrix.Translation((x,-h,z))@Matrix.Rotation(-rot,4,"Y")@Matrix.Rotation(pi/2,4,"X")
def stars(m,R,n,step,size,h):
    for i in range(n): a=-pi/2+(i-(n-1)/2)*step; star(5,size,size*.42,.014,m,h,a+pi if 0 else pi/2,(R*cos(a),R*sin(a)))
def sink(k,by=.05):   # taban parçalarını madalyonun arkasına iter
    for o in list(col.objects)[k:]: o.location.y+=by
def arc(m,s,R,size,h,top=True,step=.155):
    n=len(s); 
    for i,ch in enumerate(s):
        t=(i-(n-1)/2)*step; a=pi/2-t if top else -pi/2+t
        if ch!=" ": text(m,ch,R*cos(a),R*sin(a),size,h,a-pi/2 if top else a+pi/2)
def relief(m,f,view,size,h,depth=.07,cx=0,cz=0,skip=0,roll=0):   # modeli yassıltıp madalyaya basar
    global col
    keep=col; tmp=bpy.data.collections.new("Geçici"); S.collection.children.link(tmp); col=tmp; f(); col=keep; bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get()
    d=Vector(view).normalized(); q=(-d).to_track_quat("-Z","Y").to_matrix().transposed().to_4x4(); q=Matrix.Rotation(roll,4,"Z")@q; M=[]
    for o in list(tmp.objects)[skip:]:
        if o.type!="MESH": continue
        e=o.evaluated_get(dg); me=bpy.data.meshes.new_from_object(e); me.transform(q@o.matrix_world); M.append(me)
    X=[v.co for me in M for v in me.vertices]; lo=[min(c[k] for c in X) for k in range(3)]; hi=[max(c[k] for c in X) for k in range(3)]; s=size/max(hi[0]-lo[0],(hi[1]-lo[1])*1.25); zs=depth/(hi[2]-lo[2])
    F=Matrix(((s,0,0,cx-s*(lo[0]+hi[0])/2),(0,0,-zs,-h+zs*lo[2]),(0,s,0,cz-s*(lo[1]+hi[1])/2),(0,0,0,1)))
    for me in M: me.transform(F); me.materials.clear(); me.materials.append(m); o=bpy.data.objects.new("Kabartma",me); keep.objects.link(o); [setattr(p,"material_index",0) for p in me.polygons]
    for o in list(tmp.objects): bpy.data.objects.remove(o)
    bpy.data.collections.remove(tmp)
def sword(m,a,L,h):   # göbekte madalyonun altında kalır
    c,s=cos(a),sin(a); W=lambda u,v:(u*c-v*s,u*s+v*c); V=[(*W(-L*.62,.03),0),(*W(-L*.62,-.03),0),(*W(L*.86,-.022),0),(*W(L,0),0),(*W(L*.86,.022),0),(*W(-L*.62,0),.022),(*W(L*.86,0),.018)]
    put(obj("Kılıç",[(x,-h-y,z) for x,z,y in V],[(0,5,6,4),(1,2,6,5),(2,3,6),(3,4,6),(0,1,5)]),m,.0015)
    A,B=W(-L*.62,-.13),W(-L*.62,.13); rod(m,(A[0],-h-.01,A[1]),(B[0],-h-.01,B[1]),.02); A,B=W(-L*.62,0),W(-L*.88,0); rod(m,(A[0],-h-.01,A[1]),(B[0],-h-.01,B[1]),.022); ball(m,B[0],-h-.01,B[1],.034)
def patte(m,R,h0,h1,k=0,a0=0):   # kolları kavisli haç
    for i in range(4):
        a=i*pi/2+a0; c,s=cos(a),sin(a); up=[(.1+(R-k-.1)*u,(.075-k*.3)+(R*.52-k*1.2-.075)*u**1.9) for u in [j/9 for j in range(10)]]; E=[(R-k+.035*(1-(v/9*2-1)**2),(R*.52-k*1.2)*(1-2*v/9)) for v in range(1,9)]; pts=up+E+[(x,-y) for x,y in reversed(up)]
        P([(u*c-v*s,u*s+v*c) for u,v in pts],m,h0,h1,.012)
def coin(M,R=.5,field=None,ring=True):
    f=field or M; k=R/.5
    lathe(M,[(0,.0),(R*.98,.0),(R,.012),(R,.062),(R-.012,.076),(R-.034*k,.076),(R-.046*k,.06),(R-.05*k,.046)]); lathe(f,[(R-.05*k,.047),(R*.70,.047)] if ring else [(R-.05*k,.047),(.0001,.047)])
    if ring: lathe(M,[(R*.71,.044),(R*.705,.058),(R*.69,.064),(R*.675,.058),(R*.67,.036)]); lathe(f,[(R*.68,.034),(R*.4,.030),(.0001,.028)])
    n=int(60*k)
    for i in range(n): a=2*pi*i/n; ball(M,(R-.058*k)*cos(a),-.05,(R-.058*k)*sin(a),.0085*k)
def hang(M,top,cols,L=.62,w=.29):   # kurdele, iğne barı, askı; top: madalyanın tepesi
    z0=top+.15; z1=z0+L; n,k=60,20; V=[];F=[];UV=[]
    for i in range(n+1):
        u=i/n; z=z1-(z1-z0)*u
        for j in range(k+1): v=j/k; V.append(((v*2-1)*w,-.035-.012*sin(v*7+u*2)*(1-u*.4)-.012*sin(u*5+v),z)); UV.append((v,u*L/(2*w)))
    for i in range(n):
        for j in range(k): a=i*(k+1)+j; F.append((a,a+1,a+k+2,a+k+1))
    o=put(obj("Kurdele",V,F),cloth_(cols),0,True); ul=o.data.uv_layers.new(name="UV")
    for l in o.data.loops: ul.data[l.index].uv=UV[l.vertex_index]
    s=o.modifiers.new("s","SOLIDIFY"); s.thickness=.014
    for z,hh in((z1,.05),(z0,.035)):
        P([(-w-.03,z-hh/2),(w+.03,z-hh/2),(w+.03,z+hh/2),(-w-.03,z+hh/2)],M,.012,.075,.012)
        for s_ in(-1,1): ball(M,s_*(w+.035),-.045,z,hh*.62)
    for x in(-1,1): rod(M,(x*.13,-.045,z0-.01),(x*.028,-.045,top+.045),.013)
    ring(M,0,-.045,top+.04,.046,.013,(pi/2,0,0)); ball(M,0,-.03,top-.004,.03)
def cargo(): gemi()
def roket(): rocket(0,0,0,1)
def crowned(f): return f
D=dict
def m_sanayi(M,E): coin(M,.52); relief(M,industry,(.45,-1,.42),.60,.03,.1,0,.03,skip=1); wreath(M,.44,.05,14,.13,.03,.62); text(M,"SANAYİ",0,-.245,.085,.036); return .52
def m_ticaret(M,E): spears(48,.3,[.6,.53,.56,.53],M); coin(M,.45); relief(M,cargo,(.5,-1,.35),.56,.03,.1,0,.05); arc(M,"TİCARET",.36,.078,.052,True,.2); stars(M,.36,3,.3,.036,.046); return .6
def m_baris(M,E):
    coin(M,.5); arc(M,"BARIŞ",.4,.085,.052,True,.22); stars(M,.4,3,.3,.036,.046)
    pts=[(-.2,-.2),(-.09,-.1),(.0,.02),(.09,.13),(.2,.2)]
    for a,b in zip(pts,pts[1:]): rod(M,(a[0],-.055,a[1]),(b[0],-.055,b[1]),.011)
    for i in range(6):
        u=.3+i/5*3.65; k=int(u); f=u-k; x=pts[k][0]+(pts[k+1][0]-pts[k][0])*f; z=pts[k][1]+(pts[k+1][1]-pts[k][1])*f
        for s in(-1,1): leaf(M,x,z,.85+s*(.75+.1*(i%2)),.2-.012*i,.036,.055+.006*(i%2))
        if i%3==1: ball(M,x+.045,-.07,z-.035,.022)
    return .5
def m_uzay(M,E): k=mark(); star(5,.68,.37,.06,M); sink(k,.034); coin(M,.36); relief(M,roket,(.2,-1,.1),.46,.03,.1,.0,.0,roll=-.5); arc(M,"UZAY",.287,.066,.05,True,.26); stars(M,.302,3,.32,.03,.046); return .66
def m_fatih(M,E): spears(40,.3,[.56,.5,.53,.5],M,.95); k=mark(); sword(M,pi/4,.78,.0); sword(M,pi*3/4,.78,.012); sink(k,.012); coin(M,.42); relief(M,tank,(.8,-1,.45),.52,.03,.12,0,.0); arc(M,"FATİH",.336,.074,.052,True,.23); stars(M,.336,3,.3,.036,.046); return .56
def m_deniz(M,E): k=mark(); star(8,.62,.4,.06,M); star(8,.56,.36,.05,M,-.012,pi/2+pi/8); sink(k,.034); coin(M,.43); relief(M,warship,(.55,-1,.3),.54,.03,.1,0,.0); arc(M,"DENİZ",.343,.076,.052,True,.23); stars(M,.343,3,.3,.036,.046); return .62
def m_hava(M,E):
    k=mark()
    for s in(-1,1):   # iki kat tüy, kökleri madalyonun altında
        for i in range(8): u=i/7; b=.34-.62*u; leaf(M,s*.3,.13-.24*u,b if s>0 else pi-b,.66-.3*u,.034,.012+.002*i)
        for i in range(6): u=i/5; b=.3-.5*u; leaf(M,s*.3,.11-.2*u,b if s>0 else pi-b,.36-.12*u,.032,.034+.002*i)
    sink(k,.03); coin(M,.42); relief(M,jet,(0,-.15,1),.42,.03,.1,0,0,roll=pi/2); arc(M,"HAVA",.336,.076,.052,True,.24); stars(M,.336,3,.3,.036,.046); return .42
def bastion(R,k):   # beş tabyalı yıldız kale
    Q=[]
    for i in range(5):
        a=pi/2+2*pi*i/5
        for d,r in((-.3,.74),(-.2,.76),(-.17,.98) if 0 else (-.215,.9),(0,1.12),(.215,.9),(.2,.76),(.3,.74)): Q.append(((R*r-k)*cos(a+d),(R*r-k)*sin(a+d)))
    return Q
def m_kale(M,E): k=mark(); P(bastion(.6,0),M,0,.045,.012); P(bastion(.6,.035),E,.03,.05,.004); P(bastion(.6,.085),M,.03,.062,.01); sink(k,.03); coin(M,.42); relief(M,fort,(.35,-1,.4),.54,.03,.12,0,.01,skip=1); arc(M,"KALE",.336,.076,.052,True,.24); stars(M,.336,3,.3,.036,.046); return .64
BK=(26,28,31); CR=(172,160,134)
RIB={"sanayi":[(BK,3),((112,74,38),2),(BK,1),((112,74,38),2),(BK,3)],"ticaret":[((26,52,78),4),(CR,1),((26,52,78),1),(CR,1),((26,52,78),4)],"baris":[(CR,2),((38,82,62),3),(CR,1),((38,82,62),3),(CR,2)],"uzay":[((32,32,58),4),((146,150,158),1),(BK,2),((146,150,158),1),((32,32,58),4)],
 "fatih":[((104,22,24),4),((158,122,56),1),((104,22,24),2),((158,122,56),1),((104,22,24),4)],"deniz":[((20,34,58),3),(CR,1),((20,34,58),4),(CR,1),((20,34,58),3)],"hava":[((70,96,118),3),((22,30,46),2),((70,96,118),1),((22,30,46),2),((70,96,118),3)],"kale":[((58,64,38),4),((104,26,26),1),(BK,1),((104,26,26),1),((58,64,38),4)]}
EN={"fatih":(74,12,16),"kale":(34,40,24)}
def medal(n,metal,L=.62):
    M=MET[metal]; top=globals()["m_"+n](M,enamel(EN[n]) if n in EN else M); hang(M,top,RIB[n],L); return top
def light(loc,to,e,sx,sy,c=(1,1,1)):
    l=bpy.data.lights.new("L","AREA"); l.shape="RECTANGLE"; l.energy=e; l.size=sx; l.size_y=sy; l.color=c; o=bpy.data.objects.new("L",l); ROOT.objects.link(o); o.location=loc; o.rotation_euler=(Vector(to)-Vector(loc)).to_track_quat("-Z","Y").to_euler()
def camera(loc,to,lens=None,ortho=None,f=None):
    c=bpy.data.cameras.new("K"); o=bpy.data.objects.new("K",c); ROOT.objects.link(o); o.location=loc; o.rotation_euler=(Vector(to)-Vector(loc)).to_track_quat("-Z","Y").to_euler(); S.camera=o; c.sensor_fit="VERTICAL"
    if ortho: c.type="ORTHO"; c.ortho_scale=ortho
    else: c.lens=lens
    if f: c.dof.use_dof=True; c.dof.focus_distance=(Vector(to)-Vector(loc)).length; c.dof.aperture_fstop=f
W_=w.node_tree; tc=W_.nodes.new("ShaderNodeTexCoord"); mp=W_.nodes.new("ShaderNodeMapping"); mp.inputs["Rotation"].default_value=(.5,.3,.4); wt=W_.nodes.new("ShaderNodeTexNoise"); wt.inputs["Scale"].default_value=1.7; wr=W_.nodes.new("ShaderNodeValToRGB"); wr.color_ramp.elements[0].position=.47; wr.color_ramp.elements[0].color=(.05,.055,.065,1); wr.color_ramp.elements[1].position=.62; wr.color_ramp.elements[1].color=(.95,.93,.9,1); W_.links.new(tc.outputs["Generated"],mp.inputs[0]); W_.links.new(mp.outputs[0],wt.inputs[0]); W_.links.new(wt.outputs[0],wr.inputs[0]); W_.links.new(wr.outputs[0],W_.nodes["Background"].inputs[0]); W_.nodes["Background"].inputs[1].default_value=.42
S.view_settings.exposure=0
def new(): 
    global col
    col=bpy.data.collections.new("c"); ROOT.children.link(col); return col
def field(x0,x1,z0,z1,step,f,m):   # yükseklik alanı kadife
    nx,nz=int((x1-x0)/step),int((z1-z0)/step); V=[(x0+i*step,-f(x0+i*step,z0+j*step),z0+j*step) for j in range(nz+1) for i in range(nx+1)]; me=bpy.data.meshes.new("Kadife"); me.from_pydata(V,[],[(j*(nx+1)+i,j*(nx+1)+i+1,(j+1)*(nx+1)+i+1,(j+1)*(nx+1)+i) for j in range(nz) for i in range(nx)]); me.update(); o=bpy.data.objects.new("Kadife",me); col.objects.link(o); me.materials.append(m); me.polygons.foreach_set("use_smooth",[True]*len(me.polygons))
def smooth(t): t=max(0,min(1,t)); return t*t*(3-2*t)
def well(x,z,R,top,L,soft=.05,pad=.06):   # madalya yuvası derinliği 0..1
    d=math.hypot(x,z)-R-pad; bx,bz=abs(x)-.34-pad*.5,abs(z-(top+.15+L/2-.06))-(L/2+.15); r=math.hypot(max(bx,0),max(bz,0))+min(max(bx,bz),0); return smooth(1-(min(d,r)+soft)/(2*soft))
JOB=A[0]
def render(path,W,H,n,transp=False): S.render.resolution_x=W; S.render.resolution_y=H; S.render.resolution_percentage=100; S.cycles.samples=n; S.render.film_transparent=transp; S.render.filepath=path; S.cycles.use_adaptive_sampling=True; bpy.ops.render.render(write_still=True)
BRASS=MET["altin"]; ADLAR=["sanayi","baris","ticaret","uzay","kale","fatih","deniz","hava"]
def clear():
    for o in list(ROOT.all_objects): bpy.data.objects.remove(o)
    for c in list(ROOT.children): bpy.data.collections.remove(c)
if JOB=="tek":
    for n in (ADLAR if A[2]=="hepsi" else A[2].split(",")):
        for metal in ("bronz","gumus","altin"):
            clear(); new(); medal(n,metal,.66); fold=lambda x,z:-.05+.05*sin(x*1.3+z*.8+1)+.035*sin(z*2.1-x*1.7)
            field(-2,2,-2.2,3.4,.03,lambda x,z:fold(x,z)*smooth((math.hypot(x,z-.3)-.7)/1.1)-.125,velvet((64,20,24),.5))
            light((-2.6,-2.4,3.2),(0,0,.4),260,1.0,1.0,(1,.9,.76)); light((2.6,-1.0,1.6),(0,0,.3),36,.25,2.4,(.72,.84,1)); light((0,-1.4,-3.2),(0,0,0),14,2.4,.4,(1,.86,.68)); light((-.3,-4.2,2.4),(0,0,.4),26,2.6,.5)
            camera((.0,-9.0,-1.35),(0,0,.42),80,f=.5); render(f"{A[1]}/{n}-{metal}.png",900,1200,20)
if JOB=="rutbe":
    out=A[1]; W=int(A[2])
    for k in(1,2,3):
        c=new(); M=BRASS; ST=antique("Çelik",(74,78,80),(12,14,15),.42); K=[(-.46,.6),(-.36,.7),(.36,.7),(.46,.6),(.46,-.36),(0,-.7),(-.46,-.36)]; P(K,M,0,.05,.012); P([(x*.92,z*.935) for x,z in K],ST,.03,.062,.008); z0={1:-.12,2:-.24,3:-.38}[k]
        for i in range(k):
            z=z0+i*.215; arcp=[(.33*u,z+.2*abs(u)) for u in(-1,-.5,0,.5,1)]; P([(-.33,z+.19),(0,z),(.33,z+.19),(.33,z+.305),(0,z+.115),(-.33,z+.305)],M,.05,.11,.014)
        if k==3: star(5,.165,.066,.06,M,.06,pi/2,(0,.43))
        for x,z in((-.36,.6),(.36,.6)): ball(M,x,-.06,z,.022)
        light((-2,-2.5,2.6),(0,0,0),110,1,1,(1,.92,.8)); light((2.2,-1.4,.4),(0,0,0),30,.3,2,(.75,.86,1)); light((0,-4,1.5),(0,0,0),30,2.5,.5); camera((0,-6,0),(0,0,0),ortho=1.5); render(f"{out}/r{k}.png",W,W,64,True)
        for o in list(ROOT.objects): bpy.data.objects.remove(o)
        c.hide_render=True
if JOB=="vitrin":   # sekiz yuva, hepsi aynı durumda; medalpack.py gözlere böler
    st=A[2]; new(); L=.34; CW,CH=2.36,2.16; pos=lambda i:((i%2-.5)*CW,(1.5-i//2)*CH-.13); k_=1.05
    R=dict(zip(ADLAR,(.5,.48,.6,.62,.6,.56,.6,.44))); TOP=dict(zip(ADLAR,(.52,.5,.6,.66,.64,.56,.62,.42)))
    def f(x,z):
        i=(0 if x<0 else 1)+2*max(0,min(3,int((2*CH-z)//CH))); cx,cz=pos(i); n=ADLAR[i]; u,v=(x-cx)/k_,(z-cz)/k_; q=well(u,v,R[n],TOP[n],L)
        if n=="hava": q=max(q,smooth((1.02-math.hypot(u/1.02,(v-.12)/.36))/.12))
        return -.085*q+.004*sin(x*3+z*2)
    field(-2.5,2.5,-4.5,4.5,.022,f,velvet((74,24,28),.6)); base=col
    for i,n in enumerate(ADLAR):
        x,z=pos(i)
        if st!="yok": g=new(); medal(n,st,L); e=bpy.data.objects.new("E",None); g.objects.link(e); [setattr(o,"parent",e) for o in g.objects if o is not e and o.parent is None]; e.location=(x,.03,z); e.scale=(k_*(.93 if n=="uzay" else 1),)*3
        col=base; pw,ph=.7,.1; pz=z-.79; PM=antique("Levha",(178,140,78),(30,20,10),.42) if st!="yok" else antique("Boş",(70,72,72),(16,17,18),.5); P([(x-pw,pz-ph),(x+pw,pz-ph),(x+pw,pz+ph),(x-pw,pz+ph)],PM,-.01,.035,.02)
        for s in(-1,1): cyl(PM,x+s*(pw-.09),-.038,pz,.018,.02,(pi/2,0,0),16)
    # Uzak ışıklar: gözler yan yana başka sırada da dizilebilsin.
    light((-9,-11,14),(0,0,0),3600,3.6,3.6,(1,.9,.76)); light((10,-6,1),(0,0,0),700,1,12,(.72,.84,1)); light((0,-16,3),(0,0,0),700,9,3); light((-3,-10,-14),(0,0,0),900,4,4,(1,.86,.76))
    camera((0,-12,0),(0,0,0),ortho=4*CH); render(f"{A[1]}/vitrin-{st}.png",1118,2048,24)
