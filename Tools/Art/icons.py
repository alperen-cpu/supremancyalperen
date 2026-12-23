"""Oyunun 3D simgelerini modeller ve resimlerini alır.
Kullanım: blender -b --factory-startup --python icons.py -- <png klasörü> <kayıt.blend ya da -> [yalnızca,bunlar]"""
import bpy, bmesh, sys, math, os
from mathutils import Vector, Matrix, Euler
args = sys.argv[sys.argv.index("--")+1:]; OUT, BLEND = args[0], args[1]; ONLY = args[2].split(",") if len(args) > 2 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene; col = None; pi = math.pi
MATS = {}
def lin(c): return (*[((v/255+.055)/1.055)**2.4 if v > 10 else v/255/12.92 for v in c], 1)
def mat(name, tones, metal=0, rough=.75, scale=3, sharp=.12, bump=.25, grain=40, wear=.35, dirt=.75, ribs=None):
    """Yıpranmış malzeme: lekeli renk, köşelerde aşınma, girintilerde kir, ince pürüz; ribs = oluklu sac ekseni."""
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; N = t.nodes; L = t.links.new; P = N["Principled BSDF"]
    def node(kind, **kw):
        n = N.new("ShaderNode"+kind)
        for k, v in kw.items(): setattr(n, k, v)
        return n
    def mix(fac, a, b, mode="MIX"):
        n = node("Mix", data_type="RGBA", blend_type=mode); n.inputs[0].default_value = 1
        if fac is not None: L(fac, n.inputs[0])
        for s, v in ((n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(v, tuple): s.default_value = v
            else: L(v, s)
        return n.outputs[2]
    geo = node("NewGeometry"); pos = geo.outputs["Position"]
    n1 = node("TexNoise"); n1.inputs["Scale"].default_value = scale; n1.inputs["Detail"].default_value = 7; L(pos, n1.inputs["Vector"])
    r = node("ValToRGB"); e = r.color_ramp.elements; k = len(tones)
    if k == 1: tones = [tones[0], tuple(v*.78 for v in tones[0])]; k = 2
    if k == 2:
        e[0].position, e[1].position = .5-sharp, .5+sharp; e[0].color, e[1].color = lin(tones[0]), lin(tones[1])
    else:   # kamuflaj: keskin geçişli üç ton
        r.color_ramp.interpolation = "CONSTANT"; e[0].position, e[1].position = 0, .47; e[0].color, e[1].color = lin(tones[0]), lin(tones[1]); x = e.new(.57); x.color = lin(tones[2])
    L(n1.outputs[0], r.inputs[0]); col_ = r.outputs[0]
    n3 = node("TexNoise"); n3.inputs["Scale"].default_value = 9; n3.inputs["Detail"].default_value = 9; L(pos, n3.inputs["Vector"])
    g = node("ValToRGB"); g.color_ramp.elements[0].position = .3; g.color_ramp.elements[0].color = (.62, .6, .56, 1); g.color_ramp.elements[1].position = .7; g.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1); L(n3.outputs[0], g.inputs[0])
    col_ = mix(None, col_, g.outputs[0], "MULTIPLY")
    if wear:
        bv = node("Bevel", samples=6); bv.inputs["Radius"].default_value = .018; dot = node("VectorMath", operation="DOT_PRODUCT"); L(bv.outputs[0], dot.inputs[0]); L(geo.outputs["Normal"], dot.inputs[1])
        q = node("MapRange"); q.inputs["From Min"].default_value = .995; q.inputs["From Max"].default_value = .8; q.inputs["To Max"].default_value = wear; L(dot.outputs["Value"], q.inputs["Value"])
        col_ = mix(q.outputs[0], col_, tuple(min(1, v*2.2+.05) for v in lin(tones[0])[:3])+(1,))
    ao = node("AmbientOcclusion", samples=8); ao.inputs["Distance"].default_value = .22; q = node("MapRange"); q.inputs["From Min"].default_value = .25; q.inputs["From Max"].default_value = .95; q.inputs["To Min"].default_value = dirt; q.inputs["To Max"].default_value = 0; L(ao.outputs["AO"], q.inputs["Value"])
    col_ = mix(q.outputs[0], col_, (.018, .015, .011, 1)); L(col_, P.inputs["Base Color"])
    P.inputs["Metallic"].default_value = metal; q = node("MapRange"); q.inputs["To Min"].default_value = max(.05, rough-.18); q.inputs["To Max"].default_value = min(1, rough+.18); L(n3.outputs[0], q.inputs["Value"]); L(q.outputs[0], P.inputs["Roughness"])
    n2 = node("TexNoise"); n2.inputs["Scale"].default_value = grain; n2.inputs["Detail"].default_value = 4; L(pos, n2.inputs["Vector"]); bp = node("Bump"); bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = .02; L(n2.outputs[0], bp.inputs["Height"])
    if ribs:
        w = node("TexWave", bands_direction=ribs); w.inputs["Scale"].default_value = 5; L(pos, w.inputs["Vector"]); b2 = node("Bump"); b2.inputs["Strength"].default_value = .7; b2.inputs["Distance"].default_value = .03; L(w.outputs[1], b2.inputs["Height"]); L(bp.outputs[0], b2.inputs["Normal"]); bp = b2
    L(bp.outputs[0], P.inputs["Normal"]); MATS[name] = m; return m
CAMO = mat("Kamuflaj", [(82, 88, 58), (52, 56, 40), (112, 100, 72)], scale=2.6, rough=.8); OLIVE = mat("Zeytin", [(84, 90, 60), (66, 72, 48)], rough=.8); TRACK = mat("Palet", [(44, 42, 40), (74, 62, 50)], .5, .65, 8, bump=.6)
CLOTH = mat("Üniforma", [(92, 94, 66), (60, 64, 44), (116, 104, 78)], scale=13, rough=.95, bump=.5, grain=60, wear=0); VEST = mat("Yelek", [(88, 82, 62), (68, 64, 48)], rough=.95, bump=.5, grain=90, wear=.15); GUN = mat("Silah", [(58, 60, 63), (76, 78, 82)], .6, .42, wear=.6)
STEEL = mat("Çelik", [(122, 128, 134), (92, 97, 102)], .9, .38, 5, wear=.6); RUST = mat("Paslı", [(108, 104, 100), (112, 66, 40)], .55, .6, 4, .1, .4); DARK = mat("Koyu", [(30, 32, 34)], .2, .6)
CONC = mat("Beton", [(150, 146, 136), (118, 115, 107)], rough=.9, bump=.4); DCONC = mat("EskiBeton", [(112, 109, 101), (86, 84, 78)], rough=.92, bump=.5); BRICK = mat("Tuğla", [(128, 74, 56), (98, 58, 46)], scale=9, rough=.9, bump=.5)
SHEETX = mat("SacX", [(122, 128, 130), (96, 99, 98)], .5, .55, 3, ribs="X"); SHEETY = mat("SacY", [(122, 128, 130), (96, 99, 98)], .5, .55, 3, ribs="Y"); ROOFX = mat("ÇatıX", [(92, 78, 68), (74, 70, 66)], .4, .65, 3, ribs="X"); GROOF = mat("YeşilÇatı", [(78, 84, 64), (62, 66, 52)], .3, .7, 3, ribs="X")
GLASS = mat("Cam", [(26, 38, 46)], .3, .08, bump=0, wear=0, dirt=0); LIT = mat("Işık", [(255, 214, 140)], wear=0, dirt=0); CANOPY = mat("Kokpit", [(52, 44, 26)], .8, .08, bump=0, wear=0, dirt=0)
JET = mat("Uçak", [(128, 134, 140), (112, 118, 124)], .25, .5, 1.5, bump=.05, wear=.25, dirt=.6); JET2 = mat("UçakKoyu", [(92, 98, 105), (82, 87, 93)], .25, .5, bump=.05); NOZ = mat("Egzoz", [(58, 52, 48), (90, 78, 66)], .9, .35, 10)
WHITE = mat("BeyazBoya", [(214, 212, 204), (190, 188, 180)], rough=.7); RED = mat("KırmızıBoya", [(142, 34, 28), (112, 30, 26)], rough=.6); YELL = mat("SarıBoya", [(190, 146, 42), (160, 120, 38)], rough=.6)
GOLD = mat("Altın", [(244, 194, 96), (230, 178, 82)], 1, .26, 4, bump=.04, wear=.3, dirt=.3); SAND = mat("Çuval", [(142, 126, 92), (116, 102, 74)], rough=.98, bump=.7, grain=70, wear=0); WOOD = mat("Ahşap", [(112, 80, 50), (84, 58, 36)], scale=7, rough=.75, bump=.4)
EARTH = mat("Toprak", [(104, 92, 68), (82, 84, 54)], scale=2.2, rough=1, bump=.9, grain=18, wear=0, dirt=.5); ASPH = mat("Asfalt", [(66, 67, 68), (52, 53, 54)], rough=.95, bump=.4, grain=80, wear=0); OIL = mat("HamPetrol", [(10, 9, 8)], .1, .08, bump=0, wear=0, dirt=0)
BILL = mat("Banknot", [(118, 134, 104), (92, 110, 84)], scale=12, rough=.9, bump=.3, wear=.2); BAND = mat("Bant", [(196, 184, 150)], rough=.9); FABRIC = mat("Kumaş", [(206, 204, 196), (184, 182, 174)], rough=1, bump=.3, grain=120, wear=0); REDC = mat("KırmızıKumaş", [(134, 28, 26), (108, 24, 24)], rough=1, bump=.3, grain=120, wear=0)
def put(o, m, bevel=0, smooth=False):
    for c in list(o.users_collection): c.objects.unlink(o)
    col.objects.link(o); o.data.materials.clear(); o.data.materials.append(m)
    if bevel:
        b = o.modifiers.new("Pah", "BEVEL"); b.width = bevel; b.segments = 2; b.limit_method = "ANGLE"
    if smooth:
        for p in o.data.polygons: p.use_smooth = True
    return o
def obj(name, V, F):
    me = bpy.data.meshes.new(name); me.from_pydata(V, [], F); bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return o
def prim(name, make):
    me = bpy.data.meshes.new(name); bm = bmesh.new(); make(bm); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return o
def box(m, x, y, z, sx, sy, sz, bevel=.03, rot=(0, 0, 0)):   # z: alt yüz
    def make(bm): bmesh.ops.create_cube(bm, size=1); bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
    o = prim("Kutu", make); o.location = (x, y, z+sz/2); o.rotation_euler = rot; return put(o, m, bevel)
def cyl(m, x, y, z, r, h, rot=(0, 0, 0), n=32, r2=None, bevel=.008):   # x,y,z: merkez
    o = prim("Silindir", lambda bm: bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)); o.location = (x, y, z); o.rotation_euler = rot; return put(o, m, bevel)
def ball(m, x, y, z, r, s=(1, 1, 1)):
    o = prim("Küre", lambda bm: bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=14, radius=r)); o.location = (x, y, z); o.scale = s; return put(o, m, 0, True)
def ring(m, x, y, z, R, r, rot=(0, 0, 0)):
    a, b = 40, 10; V = [((R+r*math.cos(v*2*pi/b))*math.cos(u*2*pi/a), (R+r*math.cos(v*2*pi/b))*math.sin(u*2*pi/a), r*math.sin(v*2*pi/b)) for u in range(a) for v in range(b)]
    o = obj("Halka", V, [(u*b+v, (u+1) % a*b+v, (u+1) % a*b+(v+1) % b, u*b+(v+1) % b) for u in range(a) for v in range(b)]); o.location = (x, y, z); o.rotation_euler = rot; return put(o, m, 0, True)
def poly(m, pts, y0, y1, bevel=.02):   # xz düzleminde çokgeni y boyunca uzatır
    n = len(pts); v = [(x, y0, z) for x, z in pts]+[(x, y1, z) for x, z in pts]
    return put(obj("Parça", v, [tuple(range(n)), tuple(reversed(range(n, 2*n)))]+[(i, i+n, (i+1) % n+n, (i+1) % n) for i in range(n)]), m, bevel)
def flat(m, pts, z0, z1, bevel=.015):   # xy düzleminde çokgen
    o = poly(m, [(x, y) for x, y in pts], 0, z1-z0, bevel); o.rotation_euler = (pi/2, 0, 0); o.location.z = z0
    return o
def since(mark, scale=1, move=(0, 0, 0), turn=0):   # son eklenen parçaları topluca taşı
    e = bpy.data.objects.new("Grup", None); col.objects.link(e)
    for o in list(col.objects)[mark:]:
        if o is not e and o.parent is None: o.parent = e
    e.scale = (scale,)*3; e.location = move; e.rotation_euler.z = turn
mark = lambda: len(col.objects)

def loft(m, secs, n=28, axis="x", sq=2.0):
    """Kesitlerden gövde: (konum, yarı en, yarı boy, merkez u, merkez v). sq>2 köşeli kesit."""
    V, F = [], []
    for p, a, b, u, v in secs:
        for i in range(n):
            t = 2*pi*i/n; c, s = math.cos(t), math.sin(t); y = u+a*math.copysign(abs(c)**(2/sq), c); z = v+b*math.copysign(abs(s)**(2/sq), s)
            V.append((p, y, z) if axis == "x" else (y, z, p))
    for k in range(len(secs)-1):
        for i in range(n): F.append((k*n+i, k*n+(i+1) % n, (k+1)*n+(i+1) % n, (k+1)*n+i))
    F += [tuple(range(n))[::-1], tuple(range((len(secs)-1)*n, len(secs)*n))]
    o = obj("Gövde", V, F)
    put(o, m, 0, True); e = o.modifiers.new("Keskin", "EDGE_SPLIT"); e.split_angle = .7; return o
def rod(m, a, b, r, r2=None, n=20):
    a, b = Vector(a), Vector(b); d = b-a; o = cyl(m, 0, 0, 0, r, d.length, n=n, r2=r2, bevel=0); o.location = (a+b)/2; o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    for p in o.data.polygons: p.use_smooth = len(p.vertices) == 4
    return o
def limb(m, pts, rs):
    for i in range(len(pts)-1): rod(m, pts[i], pts[i+1], rs[i], rs[i+1])
    for p, r in zip(pts, rs): ball(m, *p, r)
def patch(rx, ry, m=None, seed=0, z=.0):   # düzensiz kenarlı zemin parçası
    pts = [((rx*(1+.05*math.sin(3*t+seed)+.035*math.sin(7*t+seed*2)))*math.copysign(abs(math.cos(t))**.75, math.cos(t)), (ry*(1+.05*math.sin(4*t+seed)))*math.copysign(abs(math.sin(t))**.75, math.sin(t))) for t in [2*pi*i/72 for i in range(72)]]
    flat(m or EARTH, pts, z-.05, z, .012)
def sandbags(pts, rows=3, size=.085):
    import random; rnd = random.Random(4)
    for r in range(rows):
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            L = math.hypot(x1-x0, y1-y0); n = max(1, round(L/(size*2.1))); a = math.atan2(y1-y0, x1-x0)
            for i in range(n):
                f = (i+.5+(r % 2)*.5)/n
                if f > 1: continue
                o = ball(SAND, x0+(x1-x0)*f, y0+(y1-y0)*f, size*.55+r*size*.95, size, (1.15, .75, .58)); o.rotation_euler = (rnd.uniform(-.1, .1), rnd.uniform(-.1, .1), a+rnd.uniform(-.15, .15))
def cloth(m, x, z, w, h, amp=.05):
    nx, nz = 40, 24; V = []; F = []
    for j in range(nz+1):
        for i in range(nx+1):
            u, v = i/nx, j/nz; V.append((x+w*u, amp*(u**.7)*math.sin(9*u+2.2*v)+.4*amp*u*math.sin(17*u-3*v), z-h*v-.10*w*u*u+.02*math.sin(8*u)))
    for j in range(nz):
        for i in range(nx): a = j*(nx+1)+i; F.append((a, a+1, a+nx+2, a+nx+1))
    o = obj("Bez", V, F); put(o, m, 0, True); q = o.modifiers.new("Kalınlık", "SOLIDIFY"); q.thickness = .012
def gable(m, x0, x1, y, hw, z0, z1, over=.06):   # x boyunca beşik çatı
    for s in (-1, 1):
        L = math.hypot(hw+over, z1-z0); o = box(m, (x0+x1)/2, 0, 0, x1-x0+2*over, L, .035, .005); a = math.atan2(z1-z0, hw+over)
        o.location = ((x0+x1)/2, y+s*(hw+over)/2, (z0+z1)/2); o.rotation_euler = (-s*a, 0, 0)
def windows(xs, y, z, w, h, m=None):
    for x in xs: box(CONC, x, y, z-.015, w+.04, .02, h+.03, .003); box(m or GLASS, x, y-.008, z, w, .02, h, .002); box(CONC, x, y-.014, z, .012, .02, h, 0)

def tank():
    for s in (-1, 1):
        poly(TRACK, [(-1.22, .3), (-1.08, .06), (-.9, 0), (.86, 0), (1.12, .12), (1.25, .33), (1.12, .44), (-1.12, .44)], s*.52-.15, s*.52+.15, .02)
        for i in range(26): box(TRACK, -.93+i*.072, s*.52, -.012, .035, .32, .03, .004)
        for i in range(7):
            x = -.84+i*.275; cyl(OLIVE, x, s*.655, .15, .125, .05, (pi/2, 0, 0), 28); cyl(TRACK, x, s*.683, .15, .055, .03, (pi/2, 0, 0), 14); ring(TRACK, x, s*.675, .15, .125, .018, (pi/2, 0, 0))
        for i in range(6): box(CAMO, -.93+i*.36, s*.695, .25, .345, .022, .2, .006)
        box(CAMO, 0, s*.53, .44, 2.42, .36, .035, .008); box(OLIVE, -.5, s*.58, .475, .5, .2, .09, .01); box(OLIVE, .1, s*.58, .475, .4, .18, .07, .01)
    poly(CAMO, [(-1.2, .22), (.95, .16), (1.28, .36), (.72, .56), (-1.2, .54)], -.4, .4, .012)
    for i in range(7): box(DARK, -1.08+i*.075, 0, .53, .04, .62, .022, .003)
    top = [(.62, .13), (.5, .37), (.1, .47), (-.62, .43), (-.72, .3)]; ring_ = top+[(x, -y) for x, y in top[::-1]]
    n = len(ring_); V = [(x, y, .56) for x, y in ring_]+[(x*1.04, y*1.06, .68) for x, y in ring_]+[(x*.84-.03, y*.8, .85) for x, y in ring_]
    F = [tuple(range(n))[::-1], tuple(range(2*n, 3*n))]+[(k*n+i, k*n+(i+1) % n, (k+1)*n+(i+1) % n, (k+1)*n+i) for k in (0, 1) for i in range(n)]
    o = obj("Kule", V, F); put(o, CAMO, .012)
    box(OLIVE, .6, 0, .63, .2, .24, .15, .02); rod(CAMO, (.6, 0, .705), (1.25, 0, .73), .05, .046); rod(CAMO, (1.2, 0, .728), (1.42, 0, .737), .066); rod(CAMO, (1.4, 0, .736), (2.12, 0, .765), .042, .038); rod(DARK, (2.12, 0, .765), (2.125, 0, .765), .026)
    for y, r in ((.17, .12), (-.17, .1)): cyl(OLIVE, -.12, y, .87, r, .05, n=24); cyl(CAMO, -.12, y, .905, r*.8, .03, n=24)
    for i in range(6): box(GLASS, -.12+.125*math.cos(i*pi/3), .17+.125*math.sin(i*pi/3), .885, .03, .04, .03, .002, (0, 0, i*pi/3))
    box(OLIVE, .2, -.2, .84, .15, .13, .11, .01); box(GLASS, .278, -.2, .865, .01, .09, .06, .002)
    box(GUN, -.02, .17, .97, .24, .05, .06, .006); rod(GUN, (.08, .17, 1.0), (.5, .17, 1.03), .014); box(OLIVE, -.02, .25, .95, .1, .07, .09, .006)
    for s in (-1, 1):
        for i in range(4): rod(OLIVE, (.22-i*.075, s*.44, .7), (.27-i*.075, s*.54, .77), .025)
        for i in range(3): rod(STEEL, (-.45-i*.14, s*.49, .64), (-.45-i*.14, s*.49, .8), .008)
        rod(STEEL, (-.4, s*.49, .8), (-.78, s*.45, .8), .008); rod(STEEL, (-.4, s*.49, .72), (-.78, s*.45, .72), .008)
    for i in range(4): box(OLIVE if i % 2 else SAND, -.82, -.3+i*.2, .62, .17, .18, .15, .03)
    rod(DARK, (-.55, .3, .84), (-.62, .32, 1.5), .006); rod(DARK, (-.55, -.3, .84), (-.62, -.32, 1.38), .006)
def wing(m, pts, z, th, dz=0, sign=1):   # pts: kök ön, uç ön, uç arka, kök arka
    (a, b, c, d) = [(x, y*sign) for x, y in pts]; tip = z+dz; t = th
    V = [(a[0], a[1], z), (b[0], b[1], tip), (c[0], c[1], tip), (d[0], d[1], z)]; mid = lambda p, q, f: tuple(p[i]+(q[i]-p[i])*f for i in range(3))
    rm, tm = mid(V[0], V[3], .4), mid(V[1], V[2], .4); W = V+[(rm[0], rm[1], rm[2]+t), (tm[0], tm[1], tm[2]+t*.35), (rm[0], rm[1], rm[2]-t), (tm[0], tm[1], tm[2]-t*.35)]
    F = [(0, 1, 5, 4), (4, 5, 2, 3), (0, 6, 7, 1), (6, 3, 2, 7), (0, 4, 3, 6), (1, 7, 2, 5)]
    o = obj("Kanat", W, F)
    return put(o, m)
def jet():   # çift motorlu avcı
    loft(JET, [(1.72, .006, .006, 0, .47), (1.55, .05, .045, 0, .475), (1.3, .1, .09, 0, .485), (1.0, .14, .125, 0, .5), (.7, .16, .15, 0, .51), (.35, .17, .16, 0, .51), (-.1, .19, .14, 0, .5), (-.6, .2, .12, 0, .49), (-1.05, .14, .08, 0, .48)])
    rod(STEEL, (1.7, 0, .47), (1.9, 0, .465), .008, .003)
    loft(CANOPY, [(1.16, .01, .01, 0, .57), (1.02, .07, .07, 0, .6), (.82, .095, .11, 0, .625), (.6, .09, .1, 0, .635), (.36, .05, .05, 0, .64), (.22, .01, .01, 0, .645)])
    rod(JET2, (.8, -.092, .635), (.8, .092, .635), .006)
    for s in (-1, 1):
        loft(JET, [(.55, .1, .115, s*.25, .44), (.3, .115, .125, s*.245, .44), (-.3, .12, .125, s*.21, .45), (-.95, .115, .115, s*.17, .46), (-1.2, .1, .1, s*.17, .46)], sq=3.2); box(DARK, .549, s*.25, .345, .012, .17, .19, .02)
        loft(NOZ, [(-1.18, .1, .1, s*.17, .46), (-1.3, .095, .095, s*.17, .46), (-1.44, .075, .075, s*.17, .46)]); rod(DARK, (-1.43, s*.17, .46), (-1.445, s*.17, .46), .062)
        for i in range(12): t = i*pi/6; rod(DARK, (-1.2, s*.17+.1*math.cos(t), .46+.1*math.sin(t)), (-1.43, s*.17+.077*math.cos(t), .46+.077*math.sin(t)), .004, n=6)
        wing(JET, [(.98, .1), (.42, .36), (.1, .36), (.1, .1)], .52, .02, 0, s)
        wing(JET, [(.35, .28), (-.36, 1.14), (-.62, 1.14), (-.72, .22)], .49, .03, -.02, s); wing(JET2, [(-.52, .3), (-.585, .72), (-.7, .72), (-.73, .3)], .492, .02, -.01, s)
        wing(JET, [(-.95, .24), (-1.42, .74), (-1.6, .74), (-1.38, .22)], .46, .018, -.02, s)
        o = wing(JET, [(-.5, 0), (-1.0, .56), (-1.24, .56), (-1.12, 0)], 0, .022, 0, 1); o.rotation_euler = (pi/2-s*.3, 0, 0); o.location = (0, s*.25, .54)
        rod(WHITE, (-.12, s*1.16, .475), (-.78, s*1.16, .475), .022); rod(DARK, (-.12, s*1.16, .475), (.0, s*1.16, .475), .022, .003)
        for y in (.56, .84):
            box(JET2, -.3, s*y, .4, .35, .025, .08, .004); rod(WHITE, (.02, s*y, .38), (-.72, s*y, .38), .033); rod(DARK, (.02, s*y, .38), (.16, s*y, .38), .033, .004)
            for a in (0, pi/2): b = box(WHITE, -.66, s*y, .38, .09, .15, .008, 0); b.rotation_euler = (a+pi/4, 0, 0); b.location.z = .38
def chimney(x, y, h, r=.09):
    cyl(DCONC, x, y, h/2, r*1.25, h, r2=r*.8, n=24); cyl(RED, x, y, h-.1, r*.88, .11, n=24); cyl(RED, x, y, h-.36, r*.95, .11, n=24); ring(STEEL, x, y, h-.23, r*.98, .012); ring(STEEL, x, y, h*.55, r*1.1, .012); rod(DARK, (x, y, h-.001), (x, y, h+.003), r*.62)
    for z in range(int(h/.07)): box(STEEL, x, y-r*1.12, .1+z*.07, .05, .012, .008, 0)
def industry():
    patch(1.5, 1.12, DCONC, 1); box(BRICK, -.35, .1, 0, 1.7, 1.2, .55, .008)
    for i in range(4):
        x = -1.2+i*.425; poly(ROOFX, [(x, .55), (x+.425, .55), (x, .84)], -.5, .7, .006); box(GLASS, x-.004, .1, .59, .012, 1.12, .2, .002)
        for j in range(8): box(STEEL, x-.01, -.45+j*.155, .58, .012, .014, .22, 0)
    windows([-1.08+i*.2 for i in range(8)], -.505, .24, .12, .2); box(CONC, -.35, .1, .53, 1.74, 1.24, .03, .005); box(DARK, .38, -.505, 0, .24, .02, .34, .004)
    chimney(.72, .62, 1.95); chimney(.98, .62, 1.7); chimney(1.22, .55, 1.35, .075)
    for x, y in ((.78, -.1), (1.18, -.1)):
        cyl(SHEETX, x, y, .33, .18, .66, n=32); cyl(STEEL, x, y, .7, .185, .1, n=32, r2=.03)
        for z in (.12, .34, .56): ring(STEEL, x, y, z, .182, .009)
    for z in (.3, .42): rod(RUST, (.5, .3, z), (1.28, .3, z), .03); rod(RUST, (1.0, .3, z), (1.0, .62, z), .03)
    rod(STEEL, (.78, -.1, .76), (1.18, -.1, .76), .02); rod(STEEL, (.98, -.1, .76), (.98, .3, .45), .02)
    for i in range(3): box(RUST, -.9+i*.24, -.82, 0, .2, .32, .1+.05*(i % 2), .008)
    for i in range(4): cyl(RUST, .72+i*.1, -.78, .08, .045, .16, n=16)
def barracks():
    patch(1.5, 1.1, None, 2)
    for y, x in ((.55, .1), (-.2, -.1)):
        box(CONC, x, y, 0, 2.1, .5, .36, .008); gable(GROOF, x-1.05, x+1.05, y, .25, .35, .56); poly(CONC, [(y-.25, .36), (y+.25, .36), (y, .55)], -.01, .01, 0).matrix_world = Matrix(((0, 1, 0, x-1.03), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
        poly(CONC, [(y-.25, .36), (y+.25, .36), (y, .55)], -.01, .01, 0).matrix_world = Matrix(((0, 1, 0, x+1.03), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
        windows([x-.85+i*.21 for i in range(9) if i != 4], y-.252, .14, .1, .13); box(OLIVE, x-.01, y-.255, 0, .13, .02, .26, .004); box(GROOF, x-.01, y-.32, .28, .24, .14, .015, .003)
        for i in range(3): box(STEEL, x-.6+i*.6, y+.08, .5, .06, .06, .1, .004)
    rod(STEEL, (1.2, .2, 0), (1.2, .2, 1.5), .014, .006)
    for i in range(3): t = i*2*pi/3; rod(DARK, (1.2, .2, 1.1), (1.2+.3*math.cos(t), .2+.3*math.sin(t), 0), .003, n=6)
    k = mark()   # askeri kamyon
    box(OLIVE, .3, 0, .13, .2, .22, .2, .015); box(GLASS, .402, 0, .23, .01, .18, .07, .003); box(OLIVE, .45, 0, .13, .14, .2, .1, .012); box(CAMO, -.06, 0, .14, .5, .24, .06, .006); loft(CAMO, [(-.3, .115, .13, 0, .27), (.18, .115, .13, 0, .27)], sq=4)
    for x in (.42, .0, -.2):
        for s in (-1, 1): cyl(TRACK, x, s*.115, .07, .07, .05, (pi/2, 0, 0), 20)
    since(k, 1, (.35, -.78, 0), pi); sandbags([(-1.2, -.62), (-1.2, -.92), (-.6, -.92)])
def factory():
    patch(1.5, 1.2, DCONC, 3); box(SHEETX, -.1, .35, 0, 2.2, 1.1, .82, .008); gable(ROOFX, -1.2, 1.0, .35, .55, .8, 1.08); 
    for x in (-1.19, .99): poly(SHEETX, [(-.2, .8), (.9, .8), (.35, 1.06)], -.01, .01, 0).matrix_world = Matrix(((0, 1, 0, x), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
    box(CONC, -.1, .35, 0, 2.24, 1.14, .12, .006)
    for x in (-.7, .3): box(DARK, x, -.205, 0, .66, .02, .62, .003); box(YELL, x-.35, -.22, 0, .035, .03, .65, .004); box(YELL, x+.35, -.22, 0, .035, .03, .65, .004); box(SHEETY, x, -.225, .5, .68, .03, .15, .004)
    windows([-1.05+i*.17 for i in range(12)], -.205, .7, .11, .07); 
    for i in range(4): cyl(STEEL, -.85+i*.5, .35, 1.1, .07, .12, n=20); cyl(STEEL, -.85+i*.5, .35, 1.18, .1, .03, n=20, r2=.03)
    chimney(1.2, .7, 1.45, .075)
    for x in (.95, 1.35):   # vinç
        for y in (-.85, -.3): rod(YELL, (x, y, 0), (x, -.575+(y+.575)*.25, .75), .018)
    box(YELL, 1.15, -.575, .74, .56, .06, .06, .004); rod(DARK, (1.1, -.575, .74), (1.1, -.575, .4), .005); box(RUST, 1.1, -.575, .3, .22, .1, .1, .006)
    for x, y, a in ((-.72, -.62, -1.62), (.22, -.62, -1.52)): k = mark(); tank(); since(k, .4, (x, y, .01), a)
def airbase():
    patch(1.65, 1.2, None, 4); o = box(ASPH, 0, -.55, -.01, 3.0, .62, .03, .004)
    for i in range(9): box(WHITE, -1.2+i*.3, -.55, .02, .16, .025, .003, 0)
    for i in range(4): box(WHITE, -1.4, -.76+i*.14, .02, .13, .06, .003, 0)
    box(ASPH, .45, -.02, -.01, 1.5, .6, .025, .004)
    for cx in (.15, 1.0):
        pts = [(cx+.4*math.cos(a), .42*math.sin(a)) for a in [pi*i/24 for i in range(25)]]; poly(SHEETY, pts, .25, 1.0, .004); poly(DARK, [(cx+(x-cx)*.86, z*.88) for x, z in pts], .242, .26, 0)
        for y in (.25, .5, .75, 1.0): poly(STEEL, [(cx+(x-cx)*1.03, z*1.03) for x, z in pts], y-.012, y+.012, 0)
    box(CONC, -.85, .5, 0, .75, .42, .28, .008); windows([-1.12+i*.14 for i in range(5)], .287, .1, .09, .1); box(CONC, -.75, .52, .28, .2, .2, .62, .008); windows([-.75], .417, .5, .06, .3)
    cyl(CONC, -.75, .52, .92, .13, .06, n=8, r2=.2); cyl(GLASS, -.75, .52, 1.01, .18, .13, n=8, r2=.215); cyl(CONC, -.75, .52, 1.09, .24, .035, n=8)
    for i in range(8): t = i*pi/4+pi/8*0; rod(CONC, (-.75+.183*math.cos(t), .52+.183*math.sin(t), .95), (-.75+.218*math.cos(t), .52+.218*math.sin(t), 1.08), .008, n=6)
    rod(DARK, (-.75, .52, 1.1), (-.75, .52, 1.42), .008); rod(DARK, (-.83, .52, 1.1), (-.83, .52, 1.3), .005)
    d = loft(STEEL, [(0, .02, .02, 0, 0), (.03, .1, .1, 0, 0), (.08, .16, .16, 0, 0)], axis="z"); d.location = (-1.15, .5, .42); d.rotation_euler = (.9, 0, .4); rod(STEEL, (-1.15, .5, .27), (-1.15, .5, .42), .02)
    for x, y, a in ((.15, -.02, -1.45), (.95, -.05, -1.7)): k = mark(); jet(); since(k, .3, (x, y, -.03), a)
    k = mark(); jet(); since(k, .34, (-.4, -.55, -.03), .06)
def hedgehog(x, y, s=.2, a=0):
    for d in ((1, 1, 1), (-1, 1, 1), (0, -1.4, 1)): v = Vector(d).normalized()*s; v.rotate(Euler((0, 0, a))); rod(RUST, (x-v.x, y-v.y, s*.6-v.z), (x+v.x, y+v.y, s*.6+v.z), .022, n=4)
def fort():
    patch(1.5, 1.2, None, 5)
    pts = [(-.95, -.35), (-.55, -.62), (.55, -.62), (.95, -.35), (.95, .5), (-.95, .5)]; n = 6
    V = [(x*1.12, y*1.14, 0) for x, y in pts]+[(x, y, .44) for x, y in pts]; F = [tuple(range(n))[::-1], tuple(range(n, 2*n))]+[(i, (i+1) % n, n+(i+1) % n, n+i) for i in range(n)]
    def block(V, F, m):
        o = obj("Beton", V, F); return put(o, m, .02)
    block(V, F, DCONC); V2 = [(x*1.1, y*1.12, .44) for x, y in pts]+[(x*1.1, y*1.12, .53) for x, y in pts]+[(x*.86, y*.84, .62) for x, y in pts]
    block(V2, [tuple(range(n))[::-1], tuple(range(2*n, 3*n))]+[(k*n+i, k*n+(i+1) % n, (k+1)*n+(i+1) % n, (k+1)*n+i) for k in (0, 1) for i in range(n)], CONC)
    box(DARK, 0, -.655, .25, .9, .05, .13, .004); 
    for s in (-1, 1): o = box(DARK, s*.8, -.525, .25, .32, .06, .12, .004); o.rotation_euler = (0, 0, s*.59)
    for x in (-.2, .25): rod(GUN, (x, -.5, .31), (x, -.95, .32), .016)
    cyl(CAMO, 0, .0, .68, .33, .14, n=10, r2=.3); cyl(CAMO, 0, 0, .8, .3, .12, n=10, r2=.18); box(CAMO, 0, -.22, .7, .2, .2, .13, .012); rod(CAMO, (0, -.3, .77), (0, -.7, .81), .042); rod(CAMO, (0, -.7, .81), (0, -1.2, .86), .03); rod(DARK, (0, -1.18, .858), (0, -1.28, .868), .042)
    cyl(OLIVE, -.1, .08, .88, .07, .05, n=16); rod(DARK, (.6, .3, .6), (.6, .3, 1.3), .006)
    sandbags([(-1.3, -.55), (-1.0, -.95), (-.35, -1.05)], 4); sandbags([(.35, -1.05), (1.0, -.95), (1.3, -.55)], 4); sandbags([(-.75, .25), (-.4, .4)], 2)
    hedgehog(-1.35, .15, .2, .3); hedgehog(1.4, .1, .2, 1.2); hedgehog(0, -1.12, .13, .7)
def soldier():
    for s in (-1, 1):
        k = (s*.12, -.05 if s < 0 else -.1, .5); limb(CLOTH, [(s*.095, 0, .95), k, (s*.14, .03 if s < 0 else -.04, .12)], [.095, .066, .05]); y = .03 if s < 0 else -.04
        loft(VEST, [(0, .05, .13, s*.145, y-.05), (.05, .05, .125, s*.145, y-.05), (.09, .046, .08, s*.143, y-.015), (.2, .054, .06, s*.14, y+.005)], axis="z", sq=2.6); o = ball(VEST, k[0], k[1]-.045, .5, .062, (1, .55, 1.25))
    loft(CLOTH, [(.86, .15, .105, 0, 0), (.98, .165, .11, 0, 0), (1.1, .15, .1, 0, 0), (1.3, .185, .12, 0, 0), (1.43, .19, .105, 0, 0), (1.5, .1, .075, 0, 0), (1.55, .06, .06, 0, 0)], axis="z", sq=2.3)
    loft(VEST, [(1.03, .165, .122, 0, -.005), (1.1, .175, .14, 0, -.01), (1.32, .175, .145, 0, -.01), (1.44, .12, .125, 0, 0)], axis="z", sq=3.2); loft(VEST, [(.955, .172, .118, 0, 0), (1.0, .172, .118, 0, 0)], axis="z", sq=2.4)
    for i in range(4): box(VEST, -.12+i*.08, -.165, 1.07, .066, .05, .13, .01); box(DARK, -.12+i*.08, -.17, 1.165, .05, .035, .035, .004)
    for s in (-1, 1): box(VEST, s*.19, -.02, .88, .05, .1, .14, .012); box(VEST, s*.1, -.07, 1.42, .05, .16, .05, .012)
    box(VEST, 0, .2, 1.08, .29, .15, .38, .035); box(VEST, 0, .29, 1.12, .2, .06, .2, .02); rod(SAND, (-.17, .2, 1.51), (.17, .2, 1.51), .055); box(OLIVE, .1, -.15, 1.33, .055, .04, .1, .006); rod(DARK, (.12, -.14, 1.42), (.16, -.1, 1.66), .004)
    limb(CLOTH, [(-.2, 0, 1.42), (-.31, -.05, 1.18), (-.12, -.25, 1.12)], [.07, .052, .04]); limb(CLOTH, [(.2, 0, 1.42), (.32, -.14, 1.22), (.17, -.36, 1.23)], [.07, .052, .04])
    ball(DARK, -.09, -.275, 1.12, .042, (1, 1.1, 1)); ball(DARK, .15, -.385, 1.235, .042, (1.2, 1, .9))
    rod(DARK, (0, 0, 1.5), (0, -.01, 1.62), .055); ball(VEST, 0, -.015, 1.655, .098, (.88, 1.05, 1.2)); o = loft(CLOTH, [(1.655, .13, .15, 0, .0), (1.7, .135, .156, 0, 0), (1.76, .125, .145, 0, 0), (1.81, .09, .105, 0, 0), (1.835, .03, .035, 0, 0)], axis="z")
    o2 = box(DARK, 0, -.115, 1.635, .15, .05, .055, .018); box(GLASS, 0, -.138, 1.642, .13, .02, .04, .008); box(DARK, 0, -.155, 1.73, .05, .04, .045, .006)
    for s in (-1, 1): box(DARK, s*.128, .01, 1.63, .035, .07, .09, .015); rod(DARK, (s*.11, -.03, 1.65), (s*.05, -.08, 1.56), .008)
    k = mark(); rifle(); since(k, .62, (.03, -.33, 1.15)); col.objects[-1].rotation_euler = (0, -.42, -.42)
def rifle(DARK=DARK):   # namlu +x, boy ~1.3
    box(GUN, 0, 0, 0, .42, .055, .1, .008); box(GUN, .02, 0, .1, .38, .04, .025, .004)
    for i in range(12): box(GUN, -.14+i*.03, 0, .122, .015, .042, .01, 0)
    box(DARK, .38, 0, .015, .36, .066, .078, .012)
    for i in range(6): box(GUN, .25+i*.05, 0, .035, .02, .072, .03, 0)
    rod(GUN, (.55, 0, .055), (.86, 0, .055), .013); rod(GUN, (.84, 0, .055), (.93, 0, .055), .021); box(GUN, .53, 0, .09, .025, .02, .08, .003)
    m = box(DARK, .09, 0, -.25, .085, .036, .27, .008); m.rotation_euler = (0, -.16, 0); g = box(DARK, -.15, 0, -.17, .065, .045, .19, .015); g.rotation_euler = (0, .32, 0); rod(GUN, (-.12, 0, -.04), (.02, 0, -.045), .007)
    rod(GUN, (-.2, 0, .05), (-.44, 0, .045), .024); poly(DARK, [(-.38, .1), (-.66, .1), (-.68, -.11), (-.62, -.12), (-.44, .0), (-.38, .01)], -.026, .026, .01)
    rod(GUN, (-.1, 0, .19), (.14, 0, .19), .034); rod(GUN, (.1, 0, .19), (.17, 0, .19), .044); rod(GLASS, (.169, 0, .19), (.173, 0, .19), .036); rod(GUN, (-.1, 0, .19), (-.14, 0, .19), .038); box(GUN, .02, 0, .125, .1, .035, .04, .004); d = box(GUN, .3, 0, -.12, .035, .035, .14, .008)
def money():   # külçe altın ve banknot desteleri
    def bar(x, y, z, a):
        V = [(-.3, -.12, 0), (.3, -.12, 0), (.3, .12, 0), (-.3, .12, 0), (-.26, -.085, .12), (.26, -.085, .12), (.26, .085, .12), (-.26, .085, .12)]
        o = obj("Külçe", V, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]); put(o, GOLD, .014); o.location = (x, y, z); o.rotation_euler = (0, 0, a)
        t = box(GOLD, x, y, z+.117, .3, .09, .008, .003); t.rotation_euler = (0, 0, a)
    for z, n in ((0, 4), (.122, 3), (.244, 2), (.366, 1)):
        for i in range(n): bar(.42, -.1+(i-(n-1)/2)*.255, z, .0)
    def stack(x, y, z, a, n=1):
        for j in range(n):
            zz = z+j*.105; b = box(BILL, x, y, zz, .52, .235, .1, .004); b.rotation_euler = (0, 0, a+.05*math.sin(j*3)); c = box(BAND, x, y, zz-.001, .1, .24, .103, .003); c.rotation_euler = b.rotation_euler
            for k in range(5): e = box(BAND, x, y, zz+.012+k*.018, .522, .237, .002, 0); e.rotation_euler = b.rotation_euler
    stack(-.42, .3, 0, 0, 5); stack(-.42, .02, 0, .03, 4); stack(-.45, -.26, 0, -.04, 2); stack(-.05, -.75, 0, .35, 1)
def steel():
    I = [(-.2, 0), (.2, 0), (.2, .035), (.03, .06), (.03, .36), (.2, .385), (.2, .42), (-.2, .42), (-.2, .385), (-.03, .36), (-.03, .06), (-.2, .035)]
    for i, (x, z, m) in enumerate(((-.66, 0, RUST), (-.22, 0, STEEL), (.22, 0, STEEL), (.66, 0, RUST), (-.44, .46, STEEL), (0, .46, RUST), (.44, .46, STEEL), (-.22, .92, STEEL), (.22, .92, STEEL))): poly(m, [(x+a, z+b+.08) for a, b in I], -1.25+.06*math.sin(i*2.4), 1.25+.06*math.sin(i*3.1), .006)
    for y in (-.7, .7):
        for z in (0, .5): box(WOOD, 0, y, z if z else 0, 1.85 if not z else 1.35, .09, .075 if not z else .04, .006)
    for y in (-.45, .45): 
        for a, b in (((-.88, 0), (-.88, .5)), ((-.88, .5), (-.44, 1.42)), ((-.44, 1.42), (.44, 1.42)), ((.44, 1.42), (.88, .5)), ((.88, .5), (.88, 0))): rod(DARK, (a[0], y, a[1]), (b[0], y, b[1]), .012, n=8)
def barrel(m, x, y, z=0, lie=False):
    k = mark(); prof = [(0, .29), (.02, .3), (.03, .285), (.28, .285), (.295, .3), (.31, .285), (.58, .285), (.595, .3), (.61, .285), (.86, .285), (.87, .3), (.89, .29)]
    loft(m, [(h, r, r, 0, 0) for h, r in prof], 40, "z"); cyl(m, 0, 0, .875, .27, .012, n=40, bevel=0); cyl(STEEL, .15, -.08, .895, .04, .03, n=12); cyl(STEEL, -.17, .06, .89, .022, .025, n=10); since(k, 1, (x, y, z)); 
    if lie: e = col.objects[-1]; e.rotation_euler = (pi/2, 0, .5); e.location = (x, y, .3)
def oil():
    patch(1.05, .85, OIL, 6, .012); barrel(RED, -.32, .35); barrel(OLIVE, .32, .4); barrel(DARK, 0, -.12); barrel(OLIVE, .0, .38, .9); barrel(DARK, .62, -.05); barrel(RED, -.62, -.12)
    k = mark(); barrel(DARK, .25, -.35, 0, True)
def helmet():
    prof = [(0, .8, .98, 0, .02), (.06, .81, .99, 0, .02), (.2, .79, .96, 0, .02), (.4, .72, .88, 0, .02), (.58, .58, .71, 0, .02), (.7, .4, .49, 0, .02), (.77, .18, .22, 0, .02), (.785, .02, .03, 0, .02)]; loft(CLOTH, prof, 48, "z")
    loft(VEST, [(-.03, .8, .98, 0, .02), (.0, .82, 1.0, 0, .02), (.02, .8, .98, 0, .02)], 48, "z"); loft(DARK, [(.1, .82, 1.0, 0, .02), (.105, .825, 1.005, 0, .02), (.17, .815, .99, 0, .02), (.175, .8, .98, 0, .02)], 48, "z")
    box(DARK, 0, -.98, .22, .22, .06, .22, .02); box(STEEL, 0, -1.01, .27, .1, .04, .1, .01)
    for s in (-1, 1): box(DARK, s*.8, .05, .06, .05, .6, .1, .015); box(DARK, s*.82, .05, .09, .03, .55, .02, .004)
    for s in (-1, 1): box(DARK, s*.27, -1.0, .16, .4, .13, .21, .06).rotation_euler = (0, 0, s*.22); box(GLASS, s*.27, -1.06, .19, .34, .06, .15, .04).rotation_euler = (0, 0, s*.22)
    for s in (-1, 1): rod(VEST, (s*.72, -.35, .0), (s*.45, -.5, -.42), .025); rod(VEST, (s*.72, .35, 0), (s*.45, -.5, -.42), .025)
    rod(VEST, (-.45, -.5, -.42), (.45, -.5, -.42), .035); box(DARK, .12, -.5, -.46, .12, .06, .08, .01)
def pose(y, rot): col.objects[-1].rotation_euler = rot; col.objects[-1].location.y = y
def war():
    k = mark(); rifle(VEST); since(k, 1.5, (.12, 0, 0)); pose(0, (0, -.85, 0)); k = mark(); rifle(VEST); since(k, 1.5, (-.12, .14, 0)); pose(.16, (0, -.85, pi))
def pole(h, x=0, m=None): rod(m or STEEL, (x, 0, 0), (x, 0, h), .028, .022); ball(GOLD, x, 0, h+.03, .045, (1, 1, 1.3))
def peace(): pole(2.0, -.6); cloth(FABRIC, -.57, 1.95, 1.3, .85, .07); rod(DARK, (-.6, 0, 1.94), (-.56, 0, 1.94), .015)
def alliance():   # birbirine geçmiş iki çelik zincir halkası
    def link(m, x, z, a, tilt):
        k = mark(); R, h, r = .3, .34, .105
        for s in (-1, 1): rod(m, (-h, 0, s*R), (h, 0, s*R), r, n=28)
        for s in (-1, 1):
            V = [(s*(h+R*math.sin(t)), 0, R*math.cos(t)) for t in [pi*i/20 for i in range(21)]]
            for p, q in zip(V, V[1:]): rod(m, p, q, r, n=28); ball(m, *q, r*.985)
        since(k, 1, (x, 0, z)); col.objects[-1].rotation_euler = (tilt, a, 0)
    link(STEEL, -.42, .0, -.6, .75); link(GOLD, .42, .5, -.6, -.75)
def capture():
    loft(EARTH, [(0, 1.0, .8, 0, 0), (.12, .85, .68, 0, 0), (.26, .55, .45, 0, 0), (.33, .2, .18, 0, 0), (.34, .02, .02, 0, 0)], 48, "z"); sandbags([(-.85, -.45), (-.3, -.72), (.35, -.7), (.85, -.4)], 3, .12); k = mark(); pole(1.75, 0); cloth(REDC, .03, 1.7, 1.0, .64, .06); since(k, 1, (-.15, 0, .28)); col.objects[-1].rotation_euler = (0, .06, 0)
    k = mark(); rifle(); since(k, .8, (.45, -.55, .42)); col.objects[-1].rotation_euler = (0, -1.0, .3)
def crown():   # komuta nişanı: çelenk içinde yıldız
    n = 5; V = [(0, -.13, 0)]; 
    for i in range(10): r = .62 if i % 2 == 0 else .26; V.append((r*math.sin(i*pi/5), 0, r*math.cos(i*pi/5)))
    V.append((0, .05, 0)); F = [(0, i+1, (i+1) % 10+1) for i in range(10)]+[(11, (i+1) % 10+1, i+1) for i in range(10)]
    o = obj("Yıldız", V, F); put(o, GOLD)
    for s in (-1, 1):
        for i in range(11):
            t = .28+i*.235; x, z = s*.86*math.sin(t), -.86*math.cos(t)
            for q in (-1, 1): e = ball(GOLD, x+q*.075*math.sin(t)*s, -.01*q, z-q*.075*math.cos(t), .125, (.36, .2, 1)); e.rotation_euler = (0, s*(pi/2-t)*1+q*.5*s+pi/2*0, 0); e.rotation_euler.y = -s*(t+pi/2)+q*.45
        for i in range(24): t = .1+i*.108; rod(GOLD, (s*.86*math.sin(t), 0, -.86*math.cos(t)), (s*.86*math.sin(t+.11), 0, -.86*math.cos(t+.11)), .022, n=8)
def hammer():   # çapraz çekiç ve anahtar
    k = mark(); loft(WOOD, [(-.95, .06, .05, 0, 0), (-.6, .068, .055, 0, 0), (.2, .05, .042, 0, 0), (.8, .046, .04, 0, 0)], axis="z"); box(STEEL, 0, 0, .68, .34, .17, .2, .02); rod(STEEL, (.15, 0, .78), (.4, 0, .78), .075, .085); rod(STEEL, (.4, 0, .78), (.44, 0, .78), .1); poly(STEEL, [(-.16, .69), (-.16, .87), (-.48, .8), (-.48, .76)], -.08, .08, .012); since(k, 1, (0, -.08, 0)); col.objects[-1].rotation_euler = (0, .72, 0)
    k = mark(); box(STEEL, 0, 0, -.72, .13, .05, 1.35, .015); ring(STEEL, 0, 0, -.8, .125, .05, (pi/2, 0, 0)).scale.z = .8
    a0 = [(.22*math.cos(t), .78+.22*math.sin(t)) for t in [2.1+i*(2*pi-1.06)/28 for i in range(29)]]; poly(STEEL, a0+[(.1, .82), (.07, .7), (-.07, .7), (-.1, .82)][::1], -.045, .045, .01); since(k, 1, (0, .1, 0)); col.objects[-1].rotation_euler = (0, -.72, 0)
def ship():   # askeri nakliye gemisi, burun +x
    HULL = mat("Tekne", [(108, 116, 122), (88, 96, 102)], .35, .55, 2.5, wear=.5, dirt=.8); KEEL = mat("Karina", [(112, 42, 34), (84, 34, 28)], .3, .7, 3, wear=.5); DECK = mat("Güverte", [(74, 80, 80), (60, 64, 64)], .2, .8, 4, wear=.4)
    out = [(-1.9, -.4), (1.0, -.42), (1.45, -.3), (1.8, -.12), (2.02, 0), (1.8, .12), (1.45, .3), (1.0, .42), (-1.9, .4)]
    shrink = lambda k, dx=0: [(x*(1-(1-k)*.35)+dx, y*k) for x, y in out]
    flat(KEEL, shrink(.84), 0, .13, .02); flat(HULL, shrink(.94), .13, .3, .02); flat(HULL, out, .3, .52, .02); flat(DECK, shrink(.93), .52, .54, 0)
    poly(HULL, [(1.25, .5), (2.0, .5), (2.06, .68), (1.35, .62)], -.02, .02, .005)
    for s in (-1, 1):
        rod(WHITE, (-1.85, s*.385, .66), (.95, s*.4, .66), .009, n=6); rod(WHITE, (.95, s*.4, .66), (1.42, s*.29, .68), .009, n=6)
        for i in range(12): x = -1.85+i*.255; rod(WHITE, (x, s*.39, .52), (x, s*.39, .66), .007, n=6)
        for x in (-1.2, -.95): loft(OLIVE, [(x-.1, .01, .01, s*.4, .74), (x-.06, .04, .035, s*.4, .74), (x+.06, .04, .035, s*.4, .74), (x+.1, .01, .01, s*.4, .74)], n=12)
    box(HULL, -1.35, 0, .54, .75, .66, .26, .03); box(WHITE, -1.38, 0, .8, .56, .6, .22, .03); box(WHITE, -1.28, 0, 1.02, .36, .74, .2, .03); box(GLASS, -1.095, 0, 1.08, .012, .66, .09, .004)
    for y in (-.2, 0, .2): box(GLASS, -1.095, y, .88, .012, .1, .07, .004)
    cyl(HULL, -1.62, 0, 1.12, .11, .42, n=28, r2=.095); cyl(RED, -1.62, 0, 1.24, .107, .07, n=28); cyl(DARK, -1.62, 0, 1.335, .085, .02, n=28)
    rod(STEEL, (-1.3, 0, 1.2), (-1.3, 0, 1.75), .02, .01); rod(STEEL, (-1.3, -.2, 1.5), (-1.3, .2, 1.5), .009); box(DARK, -1.24, 0, 1.56, .03, .3, .05, .005)
    m = mark(); tank(); since(m, .3, (.72, 0, .545), 0); m = mark(); tank(); since(m, .3, (-.08, 0, .545), 0)
    rod(YELL, (-.62, .2, .54), (-.62, .2, 1.25), .035, .028); rod(YELL, (-.62, .2, 1.22), (.12, .05, 1.42), .024, .014); rod(DARK, (.12, .05, 1.42), (.12, .05, .98), .005, n=6)
    box(OLIVE, 1.22, .08, .54, .2, .18, .14, .01); box(SAND, 1.2, -.14, .54, .22, .16, .11, .01)
ICONS = [("industry", industry), ("barracks", barracks), ("factory", factory), ("airbase", airbase), ("fort", fort), ("infantry", soldier), ("tank", tank), ("plane", jet),
    ("money", money), ("steel", steel), ("oil", oil), ("manpower", helmet), ("war", war), ("peace", peace), ("alliance", alliance), ("capture", capture), ("crown", crown), ("hammer", hammer), ("ship", ship), ("raid", jet)]
FRONT = {"infantry", "manpower", "war", "peace", "alliance", "capture", "crown", "hammer"}

cd = bpy.data.cameras.new("Kamera"); cd.type = "ORTHO"; cam = bpy.data.objects.new("Kamera", cd); scene.collection.objects.link(cam); scene.camera = cam
def lamp(name, rot, e, c, ang):
    l = bpy.data.lights.new(name, "SUN"); l.energy = e; l.color = c; l.angle = ang; o = bpy.data.objects.new(name, l); o.rotation_euler = rot; scene.collection.objects.link(o)
lamp("Ana", (.8, .0, .55), 5.2, (1, .93, .82), .03); lamp("Dolgu", (1.1, 0, -1.2), 1.1, (.7, .82, 1), .5); lamp("Arka", (-1.0, 0, .5), 2.0, (.85, .92, 1), .1)
w = bpy.data.worlds.new("Dünya"); scene.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .62, .72, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .8
scene.render.engine = "CYCLES"; scene.cycles.samples = 48; scene.cycles.use_denoising = True; scene.render.film_transparent = True; scene.render.resolution_x = scene.render.resolution_y = 512
scene.view_settings.view_transform = "AgX"; scene.view_settings.look = "AgX - Medium High Contrast"; scene.view_settings.exposure = .35; scene.render.image_settings.file_format = "PNG"; scene.render.image_settings.color_mode = "RGBA"
try:
    p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "CUDA"; p.get_devices()
    for d in p.devices: d.use = d.type == "CUDA"
    if any(d.type == "CUDA" for d in p.devices): scene.cycles.device = "GPU"
except Exception as e: print("GPU yok", e)
made = {}
ICONS = [i for i in ICONS if not ONLY or i[0] in ONLY]
for name, f in ICONS:
    col = bpy.data.collections.new(name); scene.collection.children.link(col); f(); made[name] = col
bpy.context.view_layer.update()
for name, _ in ICONS:
    for n2, c in made.items(): c.hide_render = n2 != name
    d = Vector((.35, -1, .38)) if name in FRONT else Vector((0, -.25, 1)) if name == "raid" else Vector((.55, -1, .62)) if name == "ship" else Vector((.75, -1, .82)); q = (-d).to_track_quat("-Z", "Y"); cam.rotation_euler = q.to_euler(); inv = q.to_matrix().transposed()
    dg = bpy.context.evaluated_depsgraph_get(); P = []
    for o in made[name].objects:
        if o.type == "MESH" and not o.hide_render:
            e = o.evaluated_get(dg); P += [inv @ (o.matrix_world @ v.co) for v in e.data.vertices]
    x0, x1, y0, y1 = min(p.x for p in P), max(p.x for p in P), min(p.y for p in P), max(p.y for p in P)
    cd.ortho_scale = max(x1-x0, y1-y0)*1.1; cam.location = q.to_matrix() @ Vector(((x0+x1)/2, (y0+y1)/2, max(p.z for p in P)+5)); cd.clip_end = 100
    if OUT == "-": continue
    scene.render.filepath = os.path.join(OUT, name+".png"); bpy.ops.render.render(write_still=True)
for i, (n2, c) in enumerate(made.items()): c.hide_render = False
if BLEND != "-": bpy.ops.wm.save_as_mainfile(filepath=BLEND)
