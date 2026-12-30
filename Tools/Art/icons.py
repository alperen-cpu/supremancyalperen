"""Oyunun 3D simgelerini modeller ve resimlerini alır.
Kullanım: blender -b --factory-startup --python icons.py -- <png klasörü> <kayıt.blend ya da -> [yalnızca,bunlar]"""
import bpy, bmesh, sys, math, os
from mathutils import Vector, Matrix, Euler
args = sys.argv[sys.argv.index("--")+1:]; OUT, BLEND = args[0], args[1]; ONLY = args[2].split(",") if len(args) > 2 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene; col = None; pi = math.pi
MATS = {}
def lin(c): return (*[((v/255+.055)/1.055)**2.4 if v > 10 else v/255/12.92 for v in c], 1)
def mat(name, tones, metal=0, rough=.75, scale=3, sharp=.12, bump=.25, grain=40, wear=.35, dirt=.75, ribs=None, mud=0):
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
    col_ = mix(q.outputs[0], col_, (.018, .015, .011, 1)); 
    if mud:   # yere yakın yerler çamurlu
        z = node("SeparateXYZ"); L(pos, z.inputs[0]); q = node("MapRange"); q.inputs["From Min"].default_value = mud; q.inputs["From Max"].default_value = 0; q.inputs["To Max"].default_value = .85; L(z.outputs[2], q.inputs["Value"]); k_ = node("Math", operation="MULTIPLY"); L(q.outputs[0], k_.inputs[0]); L(n3.outputs[0], k_.inputs[1]); k2 = node("Math", operation="MULTIPLY"); L(k_.outputs[0], k2.inputs[0]); k2.inputs[1].default_value = 1.7; col_ = mix(k2.outputs[0], col_, lin((118, 102, 76)))
    L(col_, P.inputs["Base Color"])
    P.inputs["Metallic"].default_value = metal; q = node("MapRange"); q.inputs["To Min"].default_value = max(.05, rough-.18); q.inputs["To Max"].default_value = min(1, rough+.18); L(n3.outputs[0], q.inputs["Value"]); L(q.outputs[0], P.inputs["Roughness"])
    n2 = node("TexNoise"); n2.inputs["Scale"].default_value = grain; n2.inputs["Detail"].default_value = 4; L(pos, n2.inputs["Vector"]); bp = node("Bump"); bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = .02; L(n2.outputs[0], bp.inputs["Height"])
    if ribs:
        w = node("TexWave", bands_direction=ribs); w.inputs["Scale"].default_value = 5; L(pos, w.inputs["Vector"]); b2 = node("Bump"); b2.inputs["Strength"].default_value = .7; b2.inputs["Distance"].default_value = .03; L(w.outputs[1], b2.inputs["Height"]); L(bp.outputs[0], b2.inputs["Normal"]); bp = b2
    L(bp.outputs[0], P.inputs["Normal"]); MATS[name] = m; return m
CAMO = mat("Kamuflaj", [(82, 88, 58), (52, 56, 40), (112, 100, 72)], scale=2.6, rough=.8); OLIVE = mat("Zeytin", [(84, 90, 60), (66, 72, 48)], rough=.8); TRACK = mat("Palet", [(44, 42, 40), (74, 62, 50)], .5, .65, 8, bump=.6)
TCAMO = mat("TankKamuflaj", [(74, 78, 54), (46, 48, 38), (98, 88, 66)], scale=2.1, rough=.88, wear=.22, bump=.3, mud=.62); TOLIVE = mat("TankZeytin", [(74, 78, 56), (58, 62, 44)], rough=.88, wear=.25, mud=.5)
SKIN = mat("Ten", [(168, 124, 96), (150, 108, 84)], rough=.7, bump=.1, wear=0, dirt=.5); BOOT = mat("Bot", [(84, 68, 50), (66, 54, 42)], rough=.9, wear=.2)
NAVY = mat("DonanmaGrisi", [(122, 130, 136), (110, 118, 125)], .15, .6, 1.2, bump=.05, wear=.25, dirt=.7); NAVY2 = mat("GüverteGrisi", [(72, 78, 82), (62, 67, 71)], .1, .85, 2, bump=.2, wear=.2)
STEALTH = mat("SavaşGrisi", [(92, 103, 114), (80, 91, 102)], .2, .55, 1.2, bump=.05, wear=.25, dirt=.6); KHAKI = mat("ÇıkarmaHakisi", [(158, 144, 98), (140, 126, 84)], .05, .75, 1.4, bump=.08, wear=.25, dirt=.6)
FIRE = mat("ArtYakıcı", [(255, 170, 80)], wear=0, dirt=0)
CLOTH = mat("Üniforma", [(92, 94, 66), (60, 64, 44), (116, 104, 78)], scale=13, rough=.95, bump=.5, grain=60, wear=0); VEST = mat("Yelek", [(88, 82, 62), (68, 64, 48)], rough=.95, bump=.5, grain=90, wear=.15); GUN = mat("Silah", [(58, 60, 63), (76, 78, 82)], .6, .42, wear=.6)
STEEL = mat("Çelik", [(122, 128, 134), (92, 97, 102)], .9, .38, 5, wear=.6); RUST = mat("Paslı", [(108, 104, 100), (112, 66, 40)], .55, .6, 4, .1, .4); DARK = mat("Koyu", [(30, 32, 34)], .2, .6)
CONC = mat("Beton", [(150, 146, 136), (118, 115, 107)], rough=.9, bump=.4); DCONC = mat("EskiBeton", [(112, 109, 101), (86, 84, 78)], rough=.92, bump=.5); BRICK = mat("Tuğla", [(128, 74, 56), (98, 58, 46)], scale=9, rough=.9, bump=.5)
SHEETX = mat("SacX", [(122, 128, 130), (96, 99, 98)], .5, .55, 3, ribs="X"); SHEETY = mat("SacY", [(122, 128, 130), (96, 99, 98)], .5, .55, 3, ribs="Y"); ROOFX = mat("ÇatıX", [(92, 78, 68), (74, 70, 66)], .4, .65, 3, ribs="X"); GROOF = mat("YeşilÇatı", [(78, 84, 64), (62, 66, 52)], .3, .7, 3, ribs="X")
GLASS = mat("Cam", [(26, 38, 46)], .3, .08, bump=0, wear=0, dirt=0); LIT = mat("Işık", [(255, 214, 140)], wear=0, dirt=0); CANOPY = mat("Kokpit", [(52, 44, 26)], .8, .08, bump=0, wear=0, dirt=0)
JET = mat("Uçak", [(132, 139, 146), (98, 106, 114)], .1, .55, 1.3, sharp=.05, bump=.04, wear=.15, dirt=.7); JET2 = mat("UçakKoyu", [(92, 98, 105), (82, 87, 93)], .25, .5, bump=.05); NOZ = mat("Egzoz", [(58, 52, 48), (90, 78, 66)], .9, .35, 10)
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
            x = -.84+i*.275; cyl(TOLIVE, x, s*.655, .15, .125, .05, (pi/2, 0, 0), 28); cyl(TRACK, x, s*.683, .15, .055, .03, (pi/2, 0, 0), 14); ring(TRACK, x, s*.675, .15, .125, .018, (pi/2, 0, 0))
        for i in range(6): box(TCAMO, -.93+i*.36, s*.695, .25, .345, .022, .2, .006)
        box(TCAMO, 0, s*.53, .44, 2.42, .36, .035, .008); box(TOLIVE, -.5, s*.58, .475, .5, .2, .09, .01); box(TOLIVE, .1, s*.58, .475, .4, .18, .07, .01)
    poly(TCAMO, [(-1.2, .22), (.95, .16), (1.28, .36), (.72, .56), (-1.2, .54)], -.4, .4, .012)
    for i in range(7): box(DARK, -1.08+i*.075, 0, .53, .04, .62, .022, .003)
    top = [(.62, .13), (.5, .37), (.1, .47), (-.62, .43), (-.72, .3)]; ring_ = top+[(x, -y) for x, y in top[::-1]]
    n = len(ring_); V = [(x, y, .56) for x, y in ring_]+[(x*1.04, y*1.06, .68) for x, y in ring_]+[(x*.84-.03, y*.8, .85) for x, y in ring_]
    F = [tuple(range(n))[::-1], tuple(range(2*n, 3*n))]+[(k*n+i, k*n+(i+1) % n, (k+1)*n+(i+1) % n, (k+1)*n+i) for k in (0, 1) for i in range(n)]
    o = obj("Kule", V, F); put(o, TCAMO, .012)
    box(TOLIVE, .6, 0, .63, .2, .24, .15, .02); rod(TCAMO, (.6, 0, .705), (1.25, 0, .73), .05, .046); rod(TCAMO, (1.2, 0, .728), (1.42, 0, .737), .066); rod(TCAMO, (1.4, 0, .736), (2.12, 0, .765), .042, .038); rod(DARK, (2.12, 0, .765), (2.125, 0, .765), .026)
    for y, r in ((.17, .12), (-.17, .1)): cyl(TOLIVE, -.12, y, .87, r, .05, n=24); cyl(TCAMO, -.12, y, .905, r*.8, .03, n=24)
    for i in range(6): box(GLASS, -.12+.125*math.cos(i*pi/3), .17+.125*math.sin(i*pi/3), .885, .03, .04, .03, .002, (0, 0, i*pi/3))
    box(TOLIVE, .2, -.2, .84, .15, .13, .11, .01); box(GLASS, .278, -.2, .865, .01, .09, .06, .002)
    box(GUN, -.02, .17, .97, .24, .05, .06, .006); rod(GUN, (.08, .17, 1.0), (.5, .17, 1.03), .014); box(TOLIVE, -.02, .25, .95, .1, .07, .09, .006)
    for s in (-1, 1):
        for i in range(4): rod(TOLIVE, (.22-i*.075, s*.44, .7), (.27-i*.075, s*.54, .77), .025)
        for i in range(3): rod(STEEL, (-.45-i*.14, s*.49, .64), (-.45-i*.14, s*.49, .8), .008)
        rod(STEEL, (-.4, s*.49, .8), (-.78, s*.45, .8), .008); rod(STEEL, (-.4, s*.49, .72), (-.78, s*.45, .72), .008)
    for i in range(4): box(TOLIVE if i % 2 else SAND, -.82, -.3+i*.2, .62, .17, .18, .15, .03)
    rod(DARK, (-.55, .3, .84), (-.62, .32, 1.5), .006); rod(DARK, (-.55, -.3, .84), (-.62, -.32, 1.38), .006)
    for s in (-1, 1):   # ek zırh kutuları, çekme halatı
        for i in range(5): box(TCAMO, .02-i*.15, s*.47, .6, .13, .07, .15, .012, (s*.25, 0, 0))
        limb(DARK, [(-1.0, s*.3, .56), (-.4, s*.36, .575), (.3, s*.33, .575), (.8, s*.26, .55)], [.013]*4)
    for i in range(5): box(TCAMO, .98+i*.0, -.32+i*.16, .33, .2, .14, .05, .01, (0, .52, 0))
    limb(CLOTH, [(-.12, -.17, .84), (-.12, -.17, 1.08)], [.1, .11]); box(VEST, -.12, -.17, .95, .18, .2, .15, .03); ball(SKIN, -.1, -.17, 1.19, .055); ball(OLIVE, -.12, -.17, 1.225, .075, (1.1, 1, .8)); limb(CLOTH, [(-.12, -.28, 1.07), (-.02, -.33, .97), (.08, -.24, .95)], [.035, .03, .025])

def howitzer(tow=False):   # çekili obüs, namlu +x; tow: yolda, kollar kapalı, namlu yatık
    for s in (-1, 1):
        cyl(TRACK, 0, s*.46, .36, .36, .17, (pi/2, 0, 0), 40, bevel=.03); cyl(TOLIVE, 0, s*.555, .36, .22, .03, (pi/2, 0, 0), 28); cyl(TRACK, 0, s*.575, .36, .07, .04, (pi/2, 0, 0), 16)
        for i in range(20): t = i*pi/10; box(TRACK, .355*math.cos(t), s*.46, .36+.355*math.sin(t)-.02, .05, .18, .04, .006, (0, -t, 0))
        for i in range(6): t = i*pi/3; cyl(STEEL, .14*math.cos(t), s*.575, .36+.14*math.sin(t), .016, .02, (pi/2, 0, 0), 8)
        if tow: rod(TCAMO, (-.05, s*.17, .36), (-1.0, s*.09, .4), .1, .075); box(TCAMO, -.8, s*.2, .36, .3, .06, .24, .015)
        else:
            rod(TCAMO, (-.05, s*.17, .36), (-1.0, s*.56, .1), .1, .075); rod(TOLIVE, (-.5, s*.305, .37), (-.8, s*.47, .24), .03)
            box(TCAMO, -1.05, s*.58, -.04, .09, .36, .26, .015, (0, .25, s*.3))
        o = box(TCAMO, .2, s*.3, .4, .03, .36, .62, .01, (0, -.22, 0)); box(TOLIVE, .22, s*.3, .62, .03, .3, .04, .004, (0, -.22, 0))
        rod(STEEL, (.05, s*.11, .55), (.55, s*.11, .8), .03)
    box(TCAMO, 0, 0, .27, .5, .74, .16, .03); box(TOLIVE, -.02, 0, .42, .36, .3, .26, .03)
    e = .1 if tow else .5; d = Vector((math.cos(e), 0, math.sin(e))); a = Vector((-.62, 0, .62) if tow else (-.5, 0, .44)); p = lambda t, up=0: tuple(a+d*t+Vector((-d.z, 0, d.x))*up)
    rod(TCAMO, p(0), p(1.15), .135, .125); rod(TCAMO, p(1.1), p(1.95), .088, .072); rod(TOLIVE, p(.25, .15), p(1.35, .14), .05); rod(TOLIVE, p(.25, -.13), p(1.25, -.12), .05)
    rod(TOLIVE, p(1.92), p(2.2), .118); rod(DARK, p(2.0), p(2.04), .121); rod(DARK, p(2.09), p(2.13), .121); rod(DARK, p(2.19), p(2.205), .06)
    rod(STEEL, p(-.06), p(.02), .13); box(TOLIVE, .02, .22, .62, .14, .1, .16, .01); rod(STEEL, (-.1, .26, .66), (-.1, .4, .66), .012); ring(STEEL, -.1, .34, .66, .07, .01, (pi/2, 0, 0))
    if tow: rod(DARK, (-.95, 0, .4), (-1.28, 0, .4), .035); return
    for i in range(4): cyl(GOLD if i % 2 else TOLIVE, -.55+i*.14, -.72, .13, .055, .26, n=20); cyl(DARK, -.55+i*.14, -.72, .33, .055, .14, n=20, r2=.008)

def airdefence():   # tekerlekli füze rampası, burun +x
    for s in (-1, 1):
        for x in (-.95, -.45, .45, .95):
            cyl(TRACK, x, s*.42, .2, .2, .18, (pi/2, 0, 0), 32, bevel=.025); cyl(TOLIVE, x, s*.52, .2, .11, .02, (pi/2, 0, 0), 20); cyl(STEEL, x, s*.535, .2, .035, .02, (pi/2, 0, 0), 10)
        box(TCAMO, -.7, s*.42, .41, 1.05, .22, .03, .006); box(TCAMO, .7, s*.42, .41, 1.0, .22, .03, .006); box(TOLIVE, 0, s*.4, .2, .5, .2, .22, .02)
    box(TOLIVE, 0, 0, .26, 2.5, .5, .14, .02); box(TCAMO, -.38, 0, .42, 1.6, .86, .12, .02)
    poly(TCAMO, [(.5, .42), (1.3, .42), (1.32, .66), (1.12, .98), (.5, .98)], -.42, .42, .03)
    o = box(GLASS, 1.235, 0, .7, .012, .72, .24, .004, (0, -.56, 0)); box(TCAMO, 1.245, 0, .69, .03, .04, .26, .004, (0, -.56, 0))
    for s in (-1, 1): box(GLASS, .92, s*.425, .7, .3, .012, .2, .004); box(DARK, .66, s*.425, .5, .012, .012, .44, 0); box(LIT, 1.315, s*.32, .5, .02, .1, .07, .006)
    box(STEEL, 1.33, 0, .3, .05, .84, .1, .01)
    cyl(TOLIVE, -.5, 0, .6, .33, .12, n=36); box(TCAMO, -.5, 0, .64, .42, .3, .3, .03)
    d = Vector((math.cos(.72), 0, math.sin(.72))); up = Vector((-d.z, 0, d.x)); a = Vector((-1.05, 0, .72))
    for y in (-.3, -.1, .1, .3):
        for k in (0, .2):
            q = a+up*k+Vector((0, y, 0)); g = lambda t: tuple(q+d*t)
            rod(TCAMO, g(0), g(1.35), .088, n=24); rod(DARK, g(1.35), g(1.356), .074); rod(WHITE, g(1.3), g(1.41), .056); rod(RED, g(1.41), g(1.52), .056, .008)
            for t in (.15, .7, 1.25): rod(TOLIVE, g(t-.02), g(t+.02), .097, n=24)
    rod(STEEL, (-.42, .17, .78), tuple(a+d*.85+Vector((0, .2, 0))), .03); rod(STEEL, (-.42, -.17, .78), tuple(a+d*.85+Vector((0, -.2, 0))), .03)
    rod(TOLIVE, (.3, 0, .5), (.3, 0, 1.3), .04, .03); o = box(TOLIVE, .32, 0, 1.24, .05, .62, .34, .02, (0, -.2, .35)); o = box(DARK, .35, .01, 1.27, .03, .54, .27, .005, (0, -.2, .35))
    rod(DARK, (.55, .36, .98), (.5, .38, 1.55), .007)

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
    for x0, w in ((.7, .15), (.2, .17), (-.35, .19), (-.8, .15)): box(DARK, x0, 0, .628 if x0 > .5 else .61, .008, w*1.3, .012, 0)
    for s in (-1, 1):   # kanat eklemleri, kuyruk ateşi
        for y0, y1, x0, x1 in ((.4, .4, .2, -.6), (.75, .75, -.05, -.62), (.32, 1.1, -.45, -.52)): rod(DARK, (x0, s*y0, .508), (x1, s*y1, .506), .005, n=6)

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
def head(hx, hz):   # kask; live.py ülkelere göre değiştirir
    loft(CLOTH, [(hz+.0, .125, .108, hx-.012, 0), (hz+.04, .13, .112, hx-.01, 0), (hz+.09, .118, .102, hx-.01, 0), (hz+.13, .085, .075, hx-.012, 0), (hz+.15, .03, .03, hx-.012, 0)], axis="z")
    box(GLASS, hx+.082, 0, hz+.0, .035, .12, .038, .012); box(DARK, hx+.122, 0, hz+.055, .035, .04, .04, .006)
    for s in (-1, 1): box(DARK, hx, s*.095, hz-.055, .06, .03, .08, .012)
def man(pelvis, legs, lean=.12, aim=0., drop=0.):
    """Yüzü +x'e dönük asker. legs: (diz, ayak) ×2; aim: silahın eğimi; drop: silahın omuzdan ne kadar aşağıda durduğu."""
    px, pz = pelvis; X = lambda h: px+lean*h/.55
    for s, (k, f, flatfoot) in zip((1, -1), legs):
        limb(CLOTH, [(px, s*.085, pz), k, f], [.1, .073, .05]); ball(VEST, k[0]+.035, k[1], k[2], .062, (.6, 1, 1.2))
        limb(CLOTH, [(k[0], k[1], k[2]), ((k[0]+f[0])/2-.01, (k[1]+f[1])/2, (k[2]+f[2])/2)], [.078, .072])
        x, y, z = f
        if flatfoot: loft(BOOT, [(x-.09, .035, .045, y, z-.03), (x-.03, .046, .065, y, z-.015), (x+.07, .048, .045, y, z-.035), (x+.16, .045, .034, y, z-.045), (x+.19, .025, .02, y, z-.055)], sq=2.6); rod(BOOT, (x, y, z), (x+(k[0]-x)*.3, y, z+(k[2]-z)*.3), .056, .06)
        else: rod(BOOT, (x+.1, y, z), (x-.05, y, z-.02), .055, .05); rod(BOOT, (x-.06, y, z+.05), (x-.05, y, z-.1), .048, .035)
    T = lambda m, rows, sq: loft(m, [(pz+h, a, b, X(h), 0) for h, a, b in rows], axis="z", sq=sq)
    T(CLOTH, [(-.08, .1, .14), (.05, .11, .155), (.18, .1, .14), (.4, .115, .175), (.53, .1, .18), (.6, .07, .1), (.64, .05, .055)], 2.4)
    T(VEST, [(.13, .125, .155), (.2, .145, .165), (.42, .145, .165), (.53, .11, .11)], 3.4); T(VEST, [(.03, .122, .165), (.08, .122, .165)], 2.6)
    for i in range(3): box(VEST, X(.2)+.155, -.1+i*.1, pz+.14, .05, .08, .14, .012)
    box(VEST, X(.42)+.15, .06, pz+.36, .03, .11, .07, .01); box(DARK, X(.45)+.15, -.09, pz+.35, .035, .045, .1, .008); rod(DARK, (X(.45)+.12, -.12, pz+.44), (X(.45)+.05, -.16, pz+.7), .004)
    for s in (-1, 1): box(VEST, px, s*.18, pz-.05, .13, .05, .15, .015)
    box(VEST, X(.3)-.2, 0, pz+.13, .15, .28, .4, .05); box(VEST, X(.3)-.29, 0, pz+.17, .06, .2, .22, .03); rod(SAND, (X(.3)-.2, -.17, pz+.57), (X(.3)-.2, .17, pz+.57), .05)
    hx, hz = X(.62)+.05, pz+.77; rod(SKIN, (X(.6), 0, pz+.58), (hx-.01, 0, hz-.04), .052); ball(SKIN, hx+.008, 0, hz, .09, (1.02, .82, 1.15)); ball(CLOTH, hx-.005, 0, hz-.085, .08, (1.05, .95, .55))
    head(hx, hz)
    sx, sz = X(.5), pz+.52; gz = sz+.05-drop; ca, sa = math.cos(aim), math.sin(aim); at = lambda d, y=0, u=0: (sx+.12+d*ca-u*sa, -.07+y, gz+d*sa+u*ca)
    g, h = at(.14, 0, -.05), at(.42, .01, -.02)
    limb(CLOTH, [(sx, -.19, sz-.02), (sx+.03, -.3, sz-.27-drop*.3), g], [.07, .052, .038]); limb(CLOTH, [(sx, .19, sz-.02), (sx+.2, .17, sz-.24-drop*.3), h], [.07, .052, .038])
    ball(DARK, *g, .042); ball(DARK, *h, .042); k = mark(); rifle(); since(k, .62, at(.2)); col.objects[-1].rotation_euler = (0, -aim, 0)
def soldier():   # üç kişilik tim: diz çökmüş, ayakta nişan alan, yürüyen
    k = mark(); man((0, .5), [((.36, .12, .5), (.32, .13, .09), True), ((.1, -.13, .09), (-.3, -.13, .1), False)], .13); since(k, 1, (.5, -.42, 0), -.05)
    k = mark(); man((0, .92), [((.17, .11, .51), (.2, .13, .09), True), ((-.05, -.11, .5), (-.24, -.14, .09), True)], .14); since(k, 1, (-.12, .3, 0), .12)
    k = mark(); man((0, .92), [((.12, .1, .5), (-.02, .11, .09), True), ((.16, -.1, .54), (.3, -.1, .1), True)], .1, -.5, .2); since(k, 1, (-.62, -.42, 0), -.18)
def truck(tow=False):   # üstü açık asker kamyonu, burun +x; tow: kısa, brandalı, arkasında obüs
    for s in (-1, 1):
        for x in (-.5, .88) if tow else (-1.0, -.55, .88):
            cyl(TRACK, x, s*.44, .23, .23, .2, (pi/2, 0, 0), 32, bevel=.03); cyl(TOLIVE, x, s*.55, .23, .13, .02, (pi/2, 0, 0), 20); cyl(STEEL, x, s*.565, .23, .04, .02, (pi/2, 0, 0), 10)
        if not tow: box(TOLIVE, -.77, s*.44, .47, 1.1, .24, .03, .006)
        box(TOLIVE, .88, s*.44, .47, .62, .24, .03, .006); box(TOLIVE, .1, s*.4, .24, .5, .2, .24, .03)
    box(DARK, *((.2, 0, .28, 2.0) if tow else (-.05, 0, .28, 2.5)), .4, .14, .02); box(TOLIVE, *((-.2, 0, .5, 1.2) if tow else (-.5, 0, .5, 1.75)), 1.06, .07, .01)
    poly(TCAMO, [(.45, .46), (1.2, .46), (1.28, .52), (1.26, .82), (.98, .9), (.86, 1.26), (.45, 1.26)], -.46, .46, .03)
    box(GLASS, .935, 0, .95, .012, .78, .25, .004, (0, -.32, 0)); box(TCAMO, .945, 0, .94, .03, .04, .27, .004, (0, -.32, 0)); box(DARK, 1.275, 0, .56, .02, .5, .2, .004); box(STEEL, 1.31, 0, .36, .06, .96, .11, .01)
    for s in (-1, 1): box(GLASS, .68, s*.465, .95, .28, .012, .22, .004); box(LIT, 1.285, s*.36, .6, .02, .11, .09, .006); rod(DARK, (.9, s*.46, 1.0), (.98, s*.6, 1.08), .01); box(DARK, .98, s*.61, 1.0, .02, .07, .15, .006)
    if tow:
        for s in (-1, 1):
            for z in (.58, .7): box(WOOD, -.2, s*.52, z, 1.18, .025, .09, .004)
        cover = loft(CLOTH, [(-.79, .5, .44, 0, .92), (-.78, .52, .46, 0, .92), (-.5, .505, .445, 0, .92), (-.2, .52, .46, 0, .92), (.1, .505, .445, 0, .92), (.38, .52, .46, 0, .92), (.39, .5, .44, 0, .92)], sq=5)
        m = mark(); howitzer(True); since(m, 1, (-2.02, 0, 0), pi); return
    for s in (-1, 1):
        for i in range(4): k = mark(); man((0, .5), [((.36, .1, .5), (.38, .1, .09), True), ((.36, -.1, .5), (.38, -.1, .09), True)], .04, 1.1, .26); since(k, .5, (-1.16+i*.4, s*.36, .5), -s*pi/2)
    for s in (-1, 1):
        for z in (.6, .74): box(WOOD, -.5, s*.52, z, 1.72, .025, .09, .004)
        for i in range(5): box(TOLIVE, -1.34+i*.42, s*.535, .5, .04, .03, .36, .004)
    for z in (.6, .74): box(WOOD, -1.36, 0, z, .025, 1.0, .09, .004)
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
def heli():   # gemi güvertesinde duran nakliye helikopteri, burun +x
    loft(OLIVE, [(.62, .03, .03, 0, .2), (.52, .1, .1, 0, .22), (.3, .13, .15, 0, .25), (-.2, .13, .15, 0, .25), (-.42, .07, .08, 0, .3), (-1.0, .025, .03, 0, .34)], sq=2.6); loft(GLASS, [(.6, .03, .02, 0, .25), (.48, .1, .06, 0, .3), (.33, .11, .06, 0, .34)])
    loft(OLIVE, [(.2, .05, .04, 0, .42), (0, .08, .06, 0, .43), (-.25, .05, .04, 0, .41)]); rod(DARK, (0, 0, .45), (0, 0, .54), .02); poly(OLIVE, [(-.92, .34), (-1.08, .62), (-1.16, .62), (-1.06, .32)], -.012, .012, 0)
    for i in range(4): t = .5+i*pi/2; rod(DARK, (0, 0, .535), (.85*math.cos(t), .85*math.sin(t), .52), .018, .014, n=6)
    for s in (-1, 1): cyl(DARK, .3, s*.14, .06, .055, .04, (pi/2, 0, 0), 14); rod(DARK, (.3, s*.12, .06), (.25, s*.1, .18), .012); box(DARK, .02, s*.13, .2, .22, .01, .13, .004)
def hull(deck=NAVY2, NAVY=NAVY):   # gemi teknesi, burun +x
    hull = [(-2.3, .43), (-1.9, .45), (.6, .45), (1.2, .4), (1.65, .28), (2.0, .14), (2.3, .012)]; k = [1, 1, 1, .92, .72, .5, 1]
    V = []; n = len(hull)
    for z, w, back in ((-.02, .86, .34), (.3, .95, .14), (.52, 1, 0), (.62, 1, -.02)):
        for sgn in (1, -1):
            for (x, y), q in zip(hull, k): V.append((x-back*max(0, x-.9)/1.4, sgn*y*w*(q if z < .3 else (1+q)/2 if z < .5 else 1), z+(.13*max(0, x-.8)**1.4*.5 if z > .4 else 0)))
    F = [(r*2*n+c*n+i, r*2*n+c*n+i+1, (r+1)*2*n+c*n+i+1, (r+1)*2*n+c*n+i) for r in range(3) for c in (0, 1) for i in range(n-1)]+[(r*2*n, r*2*n+n, (r+1)*2*n+n, (r+1)*2*n) for r in range(3)]+[(3*2*n+i, 3*2*n+i+1, 3*2*n+n+i+1, 3*2*n+n+i) for i in range(n-1)]
    put(obj("Tekne", V, F), NAVY, .008); flat(deck, [(-2.27, -.41), (.55, -.43), (.55, .43), (-2.27, .41)], .615, .632, 0)
    loft(DARK, [(-2.29, .4, .035, 0, .02), (.6, .4, .035, 0, .02), (1.3, .33, .03, 0, .02), (1.75, .12, .02, 0, .02)], sq=5)
def block(x0, x1, w0, w1, z0, z1, m=NAVY, dx=.06):
    v = [(x0, -w0, z0), (x1, -w0, z0), (x1, w0, z0), (x0, w0, z0), (x0+dx, -w1, z1), (x1-dx, -w1, z1), (x1-dx, w1, z1), (x0+dx, w1, z1)]; return put(obj("Blok", v, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]), m, .01)
def foam(blunt=False):   # blunt: küt burunlu, geniş tekne
    sea = bpy.data.materials.new("Köpük"); sea.use_nodes = True; N = sea.node_tree.nodes; L = sea.node_tree.links.new; P = N["Principled BSDF"]; P.inputs["Base Color"].default_value = (.75, .86, .92, 1); P.inputs["Roughness"].default_value = .9
    nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 7; nz.inputs["Detail"].default_value = 8; g = N.new("ShaderNodeNewGeometry"); L(g.outputs["Position"], nz.inputs["Vector"]); at = N.new("ShaderNodeAttribute"); at.attribute_name = "guc"; mm = N.new("ShaderNodeMath"); mm.operation = "MULTIPLY_ADD"; L(nz.outputs[0], mm.inputs[0]); mm.inputs[1].default_value = 1.6; L(at.outputs["Fac"], mm.inputs[2]); r = N.new("ShaderNodeMapRange"); r.inputs["From Min"].default_value = 1.15; r.inputs["From Max"].default_value = 1.65; r.inputs["To Max"].default_value = .9; L(mm.outputs[0], r.inputs["Value"]); L(r.outputs[0], P.inputs["Alpha"])
    nx, ny = 120, 40; V = []; F = []; W = []
    for i in range(nx+1):
        for j in range(ny+1):
            x, y = -3.0+5.3*i/nx, (-.95+1.9*j/ny)*(1.2 if blunt else 1); V.append((x, y, 0)); wd = .56 if blunt else .40 if x < .6 else max(0, .40*(1-(x-.6)/1.35)); d = max(0, abs(y)-wd-max(0, .5-x)*.07); e = max(0, 1-d/.2) if abs(y) >= wd or x < -2.2 else .6; e *= min(1, max(0, (x+3.0)/.8))*(1 if x < 1.95 else max(0, 1-(x-1.95)/.15)); W.append(e*.85)
    F = [(i*(ny+1)+j, (i+1)*(ny+1)+j, (i+1)*(ny+1)+j+1, i*(ny+1)+j+1) for i in range(nx) for j in range(ny)]
    o = put(obj("Köpük", V, F), sea); q = o.data.attributes.new("guc", "FLOAT", "POINT"); q.data.foreach_set("value", W)
def ship():   # tank çıkarma gemisi, burun +x: açık güverte, burunda rampa, köprü kıçta
    box(KHAKI, -.2, 0, 0, 4.1, 1.16, .26, .02); box(NAVY2, .25, 0, .26, 3.2, 1.04, .02, 0)
    for s in (-1, 1):
        poly(KHAKI, [(-2.3, 0), (1.72, 0), (2.02, .3), (2.1, .74), (1.75, .74), (1.35, .56), (-2.3, .56)], s*.58-.045, s*.58+.045, .01)
        poly(DARK, [(-2.31, 0), (1.73, 0), (1.77, .045), (-2.31, .045)], s*.63-.006, s*.63+.006, 0)
        for i in range(11): box(KHAKI, -1.2+i*.27, s*.632, .08, .035, .03, .44, .006)
        rod(DARK, (1.7, s*.52, .7), (2.0, s*.48, .42), .014)
    box(KHAKI, -2.27, 0, 0, .07, 1.2, .56, .01); poly(KHAKI, [(1.86, .1), (1.94, .1), (2.16, .7), (2.08, .7)], -.53, .53, .01)
    for i in range(5): box(NAVY2, 1.9+i*.045, 0, .16+i*.11, .05, .96, .02, .003)
    block(-2.2, -1.42, .52, .46, .26, .86, KHAKI, .05); block(-2.05, -1.5, .36, .31, .86, 1.2, KHAKI, .05); box(GLASS, -1.515, 0, 1.0, .02, .5, .09, .004, (0, -.15, 0))
    for s in (-1, 1): box(GLASS, -1.78, s*.345, 1.0, .36, .012, .08, .004, (s*.15, 0, 0))
    box(NAVY2, -1.78, 0, 1.2, .5, .6, .03, .006); rod(DARK, (-1.9, 0, 1.2), (-1.9, 0, 1.75), .022, .01); box(WHITE, -1.86, 0, 1.55, .05, .34, .05, .006); ball(WHITE, -1.65, .18, 1.27, .06)
    for x in (-.62, .82): m = mark(); tank(); since(m, .5, (x, 0, .28), 0)
    foam(True)
def warship(NAVY=STEALTH):   # güdümlü füze muhribi, burun +x
    hull(NAVY, NAVY)
    block(-1.35, .75, .42, .36, .62, .84, NAVY2, .1); block(-.05, .7, .4, .28, .84, 1.2, NAVY, .14); block(.05, .52, .28, .2, 1.2, 1.42, NAVY, .08); box(GLASS, .575, 0, 1.08, .02, .5, .06, .004, (0, -.38, 0))
    for s in (-1, 1): box(GLASS, .3, s*.325, 1.08, .42, .012, .055, .004, (s*.22, 0, 0)); box(DARK, .3, s*.25, 1.27, .22, .012, .1, .01, (s*.35, 0, 0))
    cyl(NAVY, .2, 0, 1.66, .07, .5, n=8, r2=.03); box(DARK, .2, 0, 1.78, .06, .42, .03, .006); box(NAVY2, .22, 0, 1.6, .05, .3, .12, .01, (0, 0, .35)); rod(DARK, (.2, 0, 1.9), (.2, 0, 2.2), .012, .005, n=8); ball(WHITE, .32, 0, 1.5, .07)
    block(-.95, -.35, .3, .2, .84, 1.2, NAVY, .1); box(DARK, -.65, 0, 1.19, .34, .26, .04, .01); ball(WHITE, -1.12, .16, .92, .08); ball(WHITE, -1.12, -.16, .92, .08)
    for x, d in ((1.3, 1), (-1.62, -1)):   # iki top kulesi
        cyl(NAVY2, x, 0, .66, .22, .08, n=28); block(x-.2, x+.2, .17, .11, .7, .93, NAVY, .07)
        for y in (-.05, .05): rod(NAVY, (x+d*.1, y, .83), (x+d*.72, y, .93), .03, .024); rod(DARK, (x+d*.7, y, .927), (x+d*.725, y, .931), .02)
    for i in range(4):
        for k in range(3): box(DARK, .82+i*.085, -.13+k*.13, .628, .06, .1, .012, .002)
    for s in (-1, 1):
        for i in range(3): rod(TOLIVE, (-.24+i*.02, s*(.1+i*.0), .9+i*.09), (-.12, s*.42, .98+i*.09), .035)
        for x in range(26): rod(NAVY, (-2.2+x*.13, s*.41, .63), (-2.2+x*.13, s*.41, .71), .005, n=6)
        rod(NAVY, (-2.2, s*.41, .71), (1.05, s*.41, .71), .005, n=6)
    foam()

def shipyard():   # kuru havuzda gemi, üstünde köprü vinç
    patch(1.55, 1.15, DCONC, 2)
    for s in (-1, 1): box(CONC, 0, s*.56, 0, 2.6, .16, .3, .015); box(STEEL, 0, s*.56, .3, 2.6, .05, .025, .004)
    box(CONC, -1.24, 0, 0, .14, 1.0, .3, .01); box(ASPH, 0, 0, 0, 2.4, .96, .02, 0)
    for i in range(7): box(WOOD, -.9+i*.3, 0, .02, .08, .5, .07, .006)
    m = mark(); hull(NAVY); block(-1.2, .6, .4, .34, .62, .95, NAVY2, .1); block(-.1, .5, .34, .24, .95, 1.35, NAVY, .1); since(m, .5, (-.05, 0, .09))
    for x in (.15, .75):
        for s in (-1, 1): rod(YELL, (x, s*.56, .32), (x+(.12 if x < .4 else -.12), s*.5, 1.5), .05, .04)
    for s in (-1, 1): box(RED, .45, s*.56, .32, .85, .1, .08, .01); box(YELL, .45, s*.5, 1.0, .5, .05, .05, .006)
    box(YELL, .45, 0, 1.48, .42, 1.5, .14, .015); box(STEEL, .45, -.12, 1.62, .3, .26, .14, .02); rod(DARK, (.45, -.12, 1.5), (.45, -.12, 1.0), .012); box(RED, .45, -.12, .94, .12, .12, .07, .01)
    box(SHEETX, -.55, .9, 0, 1.3, .42, .42, .006); gable(ROOFX, -1.2, .1, .9, .21, .42, .56); windows([-1.05+i*.22 for i in range(5)], .685, .16, .13, .14)
    for i in range(4): box(STEEL if i % 2 else RUST, .75, -.88+i*.0, i*.05, .6, .24, .045, .004)
    cyl(OLIVE, -.8, -.85, .12, .09, .24); cyl(RED, -.58, -.88, .12, .09, .24)

def kneel(): man((0, .5), [((.36, .12, .5), (.32, .13, .09), True), ((.1, -.13, .09), (-.3, -.13, .1), False)], .13)
def stand(): man((0, .92), [((.17, .11, .51), (.2, .13, .09), True), ((-.05, -.11, .5), (-.24, -.14, .09), True)], .14)
CHAR = mat("Kömür", [(38, 35, 33), (22, 20, 19)], .3, .9, 4, bump=.6, wear=.25); BURNT = mat("Yanık", [(74, 50, 36), (34, 30, 28)], .4, .85, 3.5, .1, .5, wear=.3)
def wreck():   # yanmış, boş tank; kulesi yerinden oynamış
    tank()
    for o in list(col.objects):
        if o.type == "MESH" and o.data.materials[0] in (CLOTH, SKIN, VEST, OLIVE): bpy.data.objects.remove(o)
    parts = list(col.objects); top = next(i for i, o in enumerate(parts) if o.name.startswith("Kule"))
    for i, o in enumerate(parts): o.data.materials.clear(); o.data.materials.append(BURNT if i % 3 else CHAR)
    e = bpy.data.objects.new("KuleGrup", None); col.objects.link(e)
    for o in parts[top:]: o.parent = e
    e.location = (-.1, -.12, .1); e.rotation_euler = (.16, .2, .55)
def back(f):   # aynı birlik arkadan, burun sol üste
    def g(): f(); since(0, 1, (0, 0, 0), pi)
    return g

ICONS = [("industry", industry), ("barracks", barracks), ("factory", factory), ("airbase", airbase), ("fort", fort), ("infantry", soldier), ("tank", tank), ("plane", jet),
    ("money", money), ("steel", steel), ("oil", oil), ("manpower", helmet), ("war", war), ("peace", peace), ("alliance", alliance), ("capture", capture), ("crown", crown), ("hammer", hammer), ("ship", ship), ("raid", jet), ("artillery", howitzer), ("airdefence", airdefence), ("warship", warship), ("shipyard", shipyard), ("truck", truck), ("towed", lambda: truck(True)),
    ("kneel", kneel), ("stand", stand), ("wreck", wreck), ("tankback", back(tank)), ("artilleryback", back(howitzer)), ("airdefenceback", back(airdefence)), ("kneelback", back(kneel)), ("standback", back(stand)), ("warshipback", back(warship)), ("shipback", back(ship))]
SEA = {"ship", "warship", "warshipback", "shipback"}
FRONT = {"manpower", "war", "peace", "alliance", "capture", "crown", "hammer"}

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
SHADOW = {"kneel", "stand", "wreck", "tankback", "artilleryback", "airdefenceback", "kneelback", "standback", "infantry", "tank", "artillery", "airdefence"}
for name, f in ICONS:
    col = bpy.data.collections.new(name); scene.collection.children.link(col); f(); made[name] = col
    if name in SHADOW: o = put(obj("Zemin", [(-4, -4, 0), (4, -4, 0), (4, 4, 0), (-4, 4, 0)], [(0, 1, 2, 3)]), EARTH); o.is_shadow_catcher = True
bpy.context.view_layer.update()
for name, _ in ICONS:
    for n2, c in made.items(): c.hide_render = n2 != name
    d = Vector((.35, -1, .38)) if name in FRONT else Vector((0, -.25, 1)) if name == "raid" else Vector((.55, -1, .62)) if name in SEA else Vector((.6, -1, .5)) if name in ("infantry", "kneel", "stand", "kneelback", "standback") else Vector((.75, -1, .82)); q = (-d).to_track_quat("-Z", "Y"); cam.rotation_euler = q.to_euler(); inv = q.to_matrix().transposed()
    dg = bpy.context.evaluated_depsgraph_get(); P = []
    for o in made[name].objects:
        if o.type == "MESH" and not o.hide_render and not o.is_shadow_catcher and not o.name.startswith("Köpük"):
            e = o.evaluated_get(dg); P += [inv @ (o.matrix_world @ v.co) for v in e.data.vertices]
    x0, x1, y0, y1 = min(p.x for p in P), max(p.x for p in P), min(p.y for p in P), max(p.y for p in P)
    cd.ortho_scale = max(x1-x0, y1-y0)*(1.18 if name in SEA else 1.1); cam.location = q.to_matrix() @ Vector(((x0+x1)/2, (y0+y1)/2, max(p.z for p in P)+5)); cd.clip_end = 100
    if OUT == "-": continue
    scene.render.filepath = os.path.join(OUT, name+".png"); bpy.ops.render.render(write_still=True)
if ONLY == ["plane"] and len(args) > 3:   # uçak 16 yönden: düz, sola ve sağa yatık;  icons.py -- <klasör> - plane yon
    scene.render.resolution_x = scene.render.resolution_y = 256; scene.cycles.samples = 24
    e = bpy.data.objects.new("Uçak", None); scene.collection.objects.link(e); mid = Vector((0, 0, .48)); cd.ortho_scale = 4.1; cam.location = mid+d.normalized()*8
    for o in list(made["plane"].objects):
        if o.parent is None: o.parent = e
    for b, bank in enumerate((0, .75, -.75)):
        for k in range(16):
            e.matrix_world = Matrix.Translation(mid) @ Matrix.Rotation(k*pi/8+math.atan2(.6, .8), 4, "Z") @ Matrix.Rotation(bank, 4, "X") @ Matrix.Translation(-mid)
            scene.render.filepath = os.path.join(OUT, f"yon{b*16+k:02}.png"); bpy.ops.render.render(write_still=True)
for i, (n2, c) in enumerate(made.items()): c.hide_render = False
if BLEND != "-": bpy.ops.wm.save_as_mainfile(filepath=BLEND)
