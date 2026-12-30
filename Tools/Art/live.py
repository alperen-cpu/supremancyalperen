"""Birliklerin hareketli karelerini icons.py'deki modellerden çeker; livepack.py bunları oyuna dizer.
Kullanım: blender -b --factory-startup --python live.py -- <klasör> <tank|asker|gemi|top|kamyon|fuze|cikarma> [her n. yön] [kıyafet] [maske] [az]
Kıyafet uniform.py'dendir: gri, kask, bere ya da ülke kodu. maske: renk yerine hangi parçanın boyanacağını çizer; az: livepack.py'nin ülke rengini ölçtüğü birkaç kare."""
import sys, os, math
A = sys.argv[sys.argv.index("--")+1:]; DIR, KIND, STEP = A[0], A[1], int(A[2]) if len(A) > 2 else 1; WEAR, MASKED = A[3] if len(A) > 3 else "gri", "maske" in A[4:]; FEW = "az" in A[4:]
sys.argv = ["x", "--", "-", "-", "yok"]
exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "icons.py")).read(), "icons", "exec"))
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import uniform as U
def camo(name, tones, scale, cell=0, **kw):   # dört tonlu kamuflaj; cell: dijital karenin boyu
    m = mat(name, tones[:3], scale=scale, **kw); t = m.node_tree; r = next(n for n in t.nodes if n.type == "VALTORGB" and n.color_ramp.interpolation == "CONSTANT")
    if len(tones) > 3: r.color_ramp.elements.new(.4).color = lin(tones[3])
    if cell:
        n1 = r.inputs[0].links[0].from_node; s = t.nodes.new("ShaderNodeVectorMath"); s.operation = "SNAP"; s.inputs[1].default_value = (cell,)*3
        l = n1.inputs["Vector"].links[0]; pos = l.from_socket; t.links.remove(l); t.links.new(pos, s.inputs[0]); t.links.new(s.outputs[0], n1.inputs["Vector"]); n1.inputs["Detail"].default_value = 3
    return m
def checked():   # kefiyenin kırmızı-beyaz karesi
    m = mat("Kefiye", [(214, 206, 196), (200, 190, 180)], rough=1, bump=.4, grain=90, wear=0); t = m.node_tree; N = t.nodes
    c = N.new("ShaderNodeTexChecker"); c.inputs["Scale"].default_value = 24; c.inputs[1].default_value = lin((206, 196, 186)); c.inputs[2].default_value = lin((134, 34, 32)); g = N.new("ShaderNodeNewGeometry"); t.links.new(g.outputs["Position"], c.inputs[0])
    r = next(n for n in N if n.type == "VALTORGB")
    for l in list(r.outputs[0].links): s = l.to_socket; t.links.remove(l); t.links.new(c.outputs[0], s)
    return m
def soft(c): return tuple(int(.2*(.3*c[0]+.59*c[1]+.11*c[2])+.8*v) for v in c)
def dark(c, k): return tuple(int(v*k) for v in c)
PAINT = WEAR in U.OUTFITS; HEAD, DIG, TONES, VESTC, BOOTC, EXTRA, TANKC = U.OUTFITS[WEAR] if PAINT else (WEAR, 0, [U.GREY]*4, U.GREY, U.GREY, U.GREY, [U.GREY]*3)
if FEW: DIG = 0; HEAD = "bere" if HEAD == "bere" else "kask"   # yalnız renk ölçmek için
CLOTH = camo("Elbise", [soft(c) for c in TONES], 7 if FEW else 24 if WEAR == "DEU" else 9 if DIG else 7, .04 if DIG else 0, rough=.95, bump=.5, grain=60, wear=0)
VEST = mat("Yük", [VESTC, dark(VESTC, .78)], rough=.95, bump=.5, grain=90, wear=.12); BOOT = mat("Ayak", [BOOTC, dark(BOOTC, .8)], rough=.9, wear=.2)
TCAMO = camo("AraçKamuflajı", [soft(c) for c in TANKC], 2.1, rough=.88, wear=.22, bump=.3, mud=.62); TOLIVE = OLIVE = mat("AraçBoyası", [TANKC[0], dark(TANKC[0], .8)], rough=.88, wear=.25, mud=.5)
EXTRA = EXTRA or U.GREY; BERET = mat("Bere", [EXTRA, dark(EXTRA, .85)], rough=1, bump=.35, grain=110, wear=0, dirt=.5); SHEM = checked(); HAIR = mat("Saç", [(44, 36, 30), (34, 28, 24)], rough=.9, wear=0)
BLUE = mat("MaviBant", [(36, 92, 176), (30, 80, 158)], rough=.9, wear=0); GOLDB = mat("SarıBant", [(232, 192, 44), (214, 174, 36)], rough=.9, wear=0)
def visage(hx, hz):
    for s in (-1, 1): ball(DARK, hx+.088, s*.03, hz+.018, .011, (.6, 1.2, .8)); box(HAIR, hx+.09, s*.031, hz+.034, .012, .036, .008, .002); ball(SKIN, hx-.005, s*.078, hz-.005, .024, (.8, .5, 1.3))
    loft(SKIN, [(hz-.022, .016, .015, hx+.093, 0), (hz+.02, .007, .008, hx+.09, 0)], n=12, axis="z")
def dressed(hx, hz):
    if HEAD == "kask":
        loft(CLOTH, [(hz+.03, .125, .108, hx-.012, 0), (hz+.06, .13, .112, hx-.01, 0), (hz+.1, .118, .102, hx-.01, 0), (hz+.14, .085, .075, hx-.012, 0), (hz+.16, .03, .03, hx-.012, 0)], axis="z")
        box(CLOTH, hx-.055, 0, hz-.05, .12, .2, .1, .03); box(DARK, hx+.118, 0, hz+.075, .035, .04, .04, .006)
        for s in (-1, 1): box(DARK, hx, s*.1, hz-.045, .06, .03, .08, .012); rod(VEST, (hx, s*.09, hz-.03), (hx+.05, s*.03, hz-.1), .007)
        if WEAR == "RUS" and not FEW: ball(BERET, hx+.008, 0, hz-.012, .096, (1.03, .85, 1.12)); box(GLASS, hx+.082, 0, hz-.008, .045, .145, .055, .016); box(DARK, hx+.076, 0, hz-.014, .04, .155, .068, .016)
        else: visage(hx, hz); box(DARK, hx+.1, 0, hz+.062, .045, .15, .05, .015); box(GLASS, hx+.112, 0, hz+.068, .035, .13, .036, .012)
    elif HEAD == "bere":
        visage(hx, hz); loft(HAIR, [(hz-.02, .07, .08, hx-.028, 0), (hz+.045, .088, .083, hx-.006, 0)], axis="z"); loft(DARK, [(hz+.04, .095, .086, hx-.002, 0), (hz+.062, .097, .088, hx-.002, 0)], axis="z")
        o = loft(BERET, [(0, .097, .088, 0, 0), (.03, .118, .113, -.006, -.012), (.055, .125, .122, -.012, -.028), (.078, .112, .108, -.014, -.036), (.09, .06, .06, -.014, -.036), (.092, .01, .01, -.014, -.036)], n=36, axis="z")
        o.location = (hx-.002, 0, hz+.055); o.rotation_euler = (.2, -.03, 0); ball(GOLD, hx+.098, .035, hz+.098, .017, (.5, 1, 1.2))
    else:
        visage(hx, hz); loft(SHEM, [(hz-.2, .15, .17, hx-.075, 0), (hz-.12, .12, .14, hx-.055, 0), (hz-.02, .1, .115, hx-.035, 0), (hz+.05, .108, .104, hx-.012, 0), (hz+.1, .095, .09, hx-.012, 0), (hz+.13, .055, .055, hx-.014, 0), (hz+.138, .01, .01, hx-.014, 0)], n=36, axis="z")
        loft(SHEM, [(hz-.17, .11, .13, hx-.01, 0), (hz-.115, .115, .115, hx-.005, 0), (hz-.08, .085, .09, hx-.005, 0)], n=30, axis="z")
        for d in (.066, .086): ring(DARK, hx-.012, 0, hz+d, .108, .011)
if KIND == "asker":
    if WEAR == "gri": HEAD = "kask"
    head = dressed; bare = limb
    def limb(m, pts, rs):
        bare(m, pts, rs)
        if WEAR == "UKR" and not FEW and m == CLOTH and len(pts) == 3 and rs[0] == .07:   # iki kolda mavi-sarı bant
            p, q = Vector(pts[0]), Vector(pts[1])
            for u, v, c in ((.36, .56, BLUE), (.56, .76, GOLDB)): rod(c, tuple(p.lerp(q, u)), tuple(p.lerp(q, v)), .073, .07)
def zones():   # her malzeme, boya resmindeki kendi rengiyle ışır
    man_ = KIND == "asker"; codes = {VEST: U.SOLID if man_ else U.VESTED, TOLIVE: U.SOLID, BERET: U.HEADGEAR if man_ else None, BOOT: U.FOOT if man_ else U.DARKC}
    ramps = {CLOTH: [U.T1, U.T2, U.T3, U.T4] if man_ else [U.LIGHTC, U.DARKC, U.LIGHTC, U.LIGHTC], TCAMO: [U.T1, U.T2, U.T3]}
    for m in bpy.data.materials:
        if not m.use_nodes: continue
        t = m.node_tree; e = t.nodes.new("ShaderNodeEmission"); c = codes.get(m) or (0, 0, 0); e.inputs[0].default_value = (*c, 1); out = next(n for n in t.nodes if n.type == "OUTPUT_MATERIAL")
        if m in ramps:
            r = next(n for n in t.nodes if n.type == "VALTORGB" and n.color_ramp.interpolation == "CONSTANT"); E = r.color_ramp.elements
            for el in E: k = 0 if el.position < .3 else 3 if el.position < .45 else 1 if el.position < .5 else 2; el.color = (*ramps[m][k], 1)
            t.links.new(r.outputs[0], e.inputs[0])
        t.links.new(e.outputs[0], out.inputs["Surface"])
    scene.cycles.samples = 12; scene.cycles.use_denoising = False; scene.cycles.max_bounces = 0; scene.view_settings.view_transform = "Raw"; scene.view_settings.look = "None"; scene.view_settings.exposure = 0
YAW = math.atan2(.75, 1); D = Vector((.75, -1, .82)).normalized(); Q = (-D).to_track_quat("-Z", "Y"); cam.rotation_euler = Q.to_euler(); UPZ = math.sqrt(1-D.z**2)
scene.cycles.samples = 20
if MASKED: zones()
scene.render.use_persistent_data = True; print("cihaz", scene.cycles.device, [(d.name, d.type, d.use) for d in bpy.context.preferences.addons["cycles"].preferences.devices])
try: scene.cycles.denoising_use_gpu = True
except Exception as e: print(e)
ground = None
def start(name, shadow=True):
    global col, ground
    col = bpy.data.collections.new(name); scene.collection.children.link(col)
def root(objs, name):
    e = bpy.data.objects.new(name, None); scene.collection.objects.link(e)
    for o in objs:
        if o.parent is None: o.parent = e
    return e
def floor():
    global ground
    c = bpy.data.collections.new("Z"); scene.collection.children.link(c)
    global col; k = col; col = c; ground = put(obj("Zemin", [(-6, -6, 0), (6, -6, 0), (6, 6, 0), (-6, 6, 0)], [(0, 1, 2, 3)]), EARTH); ground.is_shadow_catcher = True; ground.location.z = -90 if MASKED else 0; col = k
def pin(ref):   # desen birlikle birlikte dönsün
    for m in bpy.data.materials:
        if not m.use_nodes or m.name.startswith("Toprak"): continue
        t = m.node_tree; tc = t.nodes.get("Yapışık")
        if not tc:
            tc = t.nodes.new("ShaderNodeTexCoord"); tc.name = "Yapışık"
            for l in list(t.links):
                if l.from_node.type == "NEW_GEOMETRY" and l.from_socket.name == "Position": s = l.to_socket; t.links.remove(l); t.links.new(tc.outputs["Object"], s)
        tc.object = ref
def shot(name, units, ppu, h):
    if FEW and name.split("_")[0] not in ("govde", "kule0", "ayak0"): return
    cd.ortho_scale = units; scene.render.resolution_x = scene.render.resolution_y = round(units*ppu*2); cam.location = Vector((0, 0, h))+D*12; cd.clip_end = 60
    scene.render.filepath = os.path.join(DIR, f"{name}@{ppu}_{h}.png"); bpy.ops.render.render(write_still=True)
def face(e, k, n): e.rotation_euler.z = YAW+k*2*pi/n
def see(objs, on):
    for o in objs: o.visible_camera = on
def gone(objs, on):
    for o in objs: o.hide_render = on
if KIND == "tank":
    start("t"); tank(); floor(); all_ = [o for o in col.objects]; i = next(i for i, o in enumerate(all_) if o.name.startswith("Kule"))
    top = [o for j, o in enumerate(all_) if j >= i and (j == i or o.location.z >= .6)]; low = [o for o in all_ if o not in top]
    gun = [o for o in top if o.name.startswith("Silindir") and abs(o.location.y) < .01 and o.location.x > .8]; print("namlu", len(gun))
    a, b = root(low, "Alt"), root(top, "Üst"); home = [o.location.copy() for o in gun]
    for k in range(0, 32, STEP):
        face(a, k, 32); face(b, k, 32); pin(a); ground.hide_render = False; see(low, True); gone(top, True)
        shot(f"govde_{k:02}", 3.6, 60, .3)
        gone(top, False)
        ground.hide_render = True; see(low, False); see(top, True); pin(b)
        for r in (0, 1):
            for o, l in zip(gun, home): o.location = l-Vector((.27*r, 0, 0))
            shot(f"kule{r}_{k:02}", 4.7, 60, .6)
elif KIND == "asker":
    floor(); figs = []
    def fig(name, make):
        start(name); make(); figs.append((name, root(list(col.objects), name), list(col.objects)))
    def tilt(a, x, z):
        g = col.objects[-1]
        assert g.type == "EMPTY"; g.rotation_euler = (0, a, 0); g.location = (x, 0, z)
    def run(p):
        legs = []; T = .43
        for s, f in ((1, p), (-1, p+pi)):
            th = .22+.72*math.sin(f); kn = .22+1.35*max(0, math.cos(f))**.8; K = (T*math.sin(th), -T*math.cos(th)); F = (K[0]+T*math.sin(th-kn), K[1]-T*math.cos(th-kn)); legs.append((K, F, s))
        pz = .09-min(F[1] for _, F, _ in legs)+.03*abs(math.sin(2*p))
        man((0, pz), [((K[0], s*.1, pz+K[1]), (F[0], s*.1, pz+F[1]), True) for K, F, s in legs], .2, -.3, .14)
    for i in range(8): fig(f"kos{i}", lambda: run(i*pi/4))
    fig("ayak0", stand); fig("diz0", kneel)
    fig("ayak1", lambda: man((-.03, .91), [((.15, .11, .5), (.2, .13, .09), True), ((-.07, -.11, .5), (-.24, -.14, .09), True)], .07, .07)); fig("diz1", lambda: man((-.03, .49), [((.35, .12, .49), (.32, .13, .09), True), ((.09, -.13, .09), (-.3, -.13, .1), False)], .06, .07))
    def fall(legs, lean, a, x, z, aim, drop, pz=.92):
        man((0, pz), legs, lean, aim, drop); since(0); tilt(a, x, z)
    fig("dus0", lambda: fall([((.2, .1, .52), (.12, .13, .1), True), ((.1, -.11, .5), (-.12, -.14, .09), True)], -.1, -.12, .05, 0, .5, .1))
    fig("dus1", lambda: fall([((.34, .12, .62), (.12, .14, .2), True), ((.28, -.12, .58), (0, -.14, .17), True)], -.12, -.45, .1, -.02, .9, .15, .8))
    fig("dus2", lambda: fall([((.36, .14, .66), (.2, .16, .24), True), ((.26, -.12, .58), (.06, -.16, .16), True)], -.06, -1.0, .35, .12, 1.0, .2, .8))
    fig("dus3", lambda: fall([((.3, .16, .56), (.12, .2, .16), True), ((.06, -.16, .5), (.0, -.24, .08), True)], .0, -1.42, .55, .3, 1.1, .25, .85))
    for n, e, os_ in figs:
        if n.startswith("dus"):
            bpy.context.view_layer.update(); low_ = min((o.matrix_world @ v.co).z for o in os_ if o.type == "MESH" for v in o.data.vertices); e.location.z = -low_
        for o in os_: o.hide_render = True
    for n, e, os_ in figs:
        for o in os_: o.hide_render = False
        pin(e)
        for k in range(0, 8, STEP): face(e, k, 8); shot(f"{n}_{k:02}", 3.4, 64, .8)
        for o in os_: o.hide_render = True
elif KIND == "gemi":
    start("g"); warship(); L = list(col.objects); guns = []
    for x in (1.3, -1.62):
        part = [o for o in L if (o.name.startswith("Silindir") and abs(o.location.x-x) < .75 and .6 < o.location.z < 1 and abs(o.location.y) < .06)]
        part += [o for o in L if o.name.startswith("Blok") and abs(sum(v.co.x for v in o.data.vertices)/8-x) < .05]; print("top", x, len(part))
        e = bpy.data.objects.new("Taret", None); col.objects.link(e); e.location = (x, 0, 0)
        for o in part: o.parent = e; o.matrix_parent_inverse = Matrix.Translation((-x, 0, 0))
        guns.append(e)
    r = root(list(col.objects), "Gemi"); pin(r); bpy.context.view_layer.update()
    for a, t in enumerate((0, 1.35, -1.35)):
        guns[0].rotation_euler.z = t; guns[1].rotation_euler.z = -t
        for k in range(0, 32, STEP): face(r, k, 32); shot(f"gemi{a}_{k:02}", 6.2, 56, .5)
elif KIND == "cikarma":
    start("c"); ship(); r = root(list(col.objects), "Gemi"); pin(r)
    for k in range(0, 32, STEP): face(r, k, 32); shot(f"cikarma_{k:02}", 6.4, 56, .5)
elif KIND == "kamyon":   # asker kamyonu; obüs çeken kamyon
    floor(); rs = []
    for n, tow, mid, units in (("kamyon", False, 0, 4.2), ("ceken", True, 1.15, 6.6)):
        start(n); truck(tow); os_ = list(col.objects)
        for o in os_:
            if o.parent is None: o.location.x += mid
        rs.append((n, root(os_, n), list(col.objects), units))
        for o in col.objects: o.hide_render = True
    for n, r, os_, units in rs:
        for o in os_: o.hide_render = False
        pin(r)
        for k in range(0, 32, STEP): face(r, k, 32); shot(f"{n}_{k:02}", units, 56, .4)
        for o in os_: o.hide_render = True
elif KIND == "fuze":   # hava savunması: araç ve ayrı dönen rampa; radar rampanın önünde
    start("f"); floor(); airdefence(); L = [o for o in col.objects]
    i = max(j for j, o in enumerate(L) if o.name.startswith("Silindir") and abs(o.location.x+.5) < .01 and abs(o.location.y) < .01 and .5 < o.location.z < .7)
    low, top = L[:i]+L[-1:], L[i:-4]; m = len(L)
    for o in L[-4:-1]: bpy.data.objects.remove(o)
    box(TOLIVE, -.12, 0, .74, .1, .56, .4, .02, (0, -.12, 0)); box(DARK, -.06, 0, .78, .03, .48, .32, .005, (0, -.12, 0)); top += list(col.objects)[-2:]; print("rampa", len(top), "araç", len(low))
    for o in top:
        if o.parent is None: o.location.x += .5
    spent = [o for o in top if o.type == "MESH" and o.data.materials and o.data.materials[0] in (WHITE, RED)]; print("füze", len(spent))
    a, b = root(low, "Alt"), root(top, "Üst")
    for k in range(0, 32, STEP):
        face(a, k, 32); face(b, k, 32); pin(a); ground.hide_render = False; see(low, True); gone(top, True); shot(f"arac_{k:02}", 4.0, 60, .4)
        gone(top, False); ground.hide_render = True; see(low, False); gone(low, True); pin(b)
        for r in (0, 1): gone(spent[::2] if r else [], True); shot(f"rampa{r}_{k:02}", 3.6, 60, 1.0)
        gone(low, False)
else:
    floor(); rif = rifle
    def shell(): rod(GOLD, (-.28, 0, .05), (.12, 0, .05), .085); rod(TOLIVE, (.12, 0, .05), (.42, 0, .05), .085, .015)
    def hand(pelvis, legs, lean, aim, drop, has, at, turn):
        global rifle
        rifle = shell if has else (lambda: None); m = mark(); man(pelvis, legs, lean, aim, drop); rifle = rif
        for o in list(col.objects)[m:]:
            if o.type == "MESH" and (o.data.materials[0] == SAND or o.data.materials[0] == VEST and o.name.startswith("Kutu") and o.location.x < pelvis[0]+lean*.4-.12): bpy.data.objects.remove(o)
        since(m, 1, at, turn)
    ST = [((.1, .11, .51), (.12, .13, .09), True), ((-.02, -.11, .5), (-.12, -.14, .09), True)]; W1 = [((.2, .1, .52), (.24, .11, .1), True), ((.0, -.1, .5), (-.24, -.11, .14), True)]; W2 = [((.0, .1, .5), (-.24, .11, .14), True), ((.2, -.1, .52), (.24, -.11, .1), True)]
    KN = [((.36, .12, .5), (.32, .13, .09), True), ((.1, -.13, .09), (-.3, -.13, .1), False)]
    def gunner(low): hand((0, .5), KN, .02 if not low else .3, .3 if not low else -.4, .15, False, (-.2, .95, 0), -.1)
    P = [("top0", 0, lambda: (gunner(0), hand((0, .92), ST, .1, -.4, .2, True, (-1.5, -1.0, 0), .9))),
         ("top1", 0, lambda: (gunner(0), hand((0, .9), W1, .16, -.3, .2, True, (-1.35, -.72, 0), 1.0))),
         ("top2", 0, lambda: (gunner(0), hand((0, .9), W2, .2, .1, .2, True, (-1.22, -.34, 0), .75))),
         ("top3", 0, lambda: (gunner(1), hand((0, .84), ST, .34, .35, .22, False, (-1.12, -.24, 0), .5))),
         ("top4", .42, lambda: (gunner(1), hand((0, .84), ST, .26, .8, .1, False, (-1.45, -.98, 0), .7))),
         ("top5", .18, lambda: (gunner(1), hand((0, .9), ST, .14, .3, .2, False, (-1.5, -1.0, 0), .8)))]
    d_ = Vector((math.cos(.5), 0, math.sin(.5))); a_ = Vector((-.5, 0, .44))
    for n, back_, crew in P:
        start(n); howitzer(); c = 0
        for o in list(col.objects):
            q = o.location-a_
            if o.name.startswith("Silindir") and abs(o.location.y) < .01 and (q-d_*q.dot(d_)).length < .02 and q.length < 2.4: o.location -= d_*back_; c += 1
        print("namlu", c); crew(); e = root(list(col.objects), n); pin(e); os_ = list(col.objects)
        for k in range(0, 16, STEP): face(e, k, 16); shot(f"{n}_{k:02}", 5.0, 56, .6)
        for o in os_: o.hide_render = True
