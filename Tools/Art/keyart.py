"""Giriş ekranının resmi: alacakaranlıkta tank, askerler ve uçaklar. Modeller icons.py'den gelir.
Üç katman çizer: arka.png (gök, şehir, zemin), on.png (tank ve askerler), jet.png (tek uçak); menü bunları ayrı ayrı oynatır.
Kullanım: blender -b --factory-startup --python keyart.py -- <klasör> [genişlik] [örnek]"""
import sys, os
argv = sys.argv[sys.argv.index("--")+1:]; DIR = os.path.abspath(argv[0]); W = int(argv[1]) if len(argv) > 1 else 2048; SPP = int(argv[2]) if len(argv) > 2 else 64
sys.argv = sys.argv[:sys.argv.index("--")+1]+["-", "-", "tank,infantry,plane,fort"]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "icons.py"), encoding="utf-8").read())
import random, numpy as np
random.seed(4); VL = bpy.context.view_layer
def bounds(c):
    P = [o.matrix_world @ v.co for o in c.objects if o.type == "MESH" for v in o.data.vertices]; return [(min(p[i] for p in P), max(p[i] for p in P)) for i in range(3)]
B = {n: bounds(c) for n, c in made.items()}
for lc in VL.layer_collection.children:
    if lc.name in made: lc.exclude = True
def place(name, at, size, axis, turn, tilt=(0, 0)):   # size: axis boyunca metre
    b = B[name]; k = size/(b[axis][1]-b[axis][0]); e = bpy.data.objects.new(name, None); e.instance_type = "COLLECTION"; e.instance_collection = made[name]; scene.collection.objects.link(e)
    e.scale = (k,)*3; e.rotation_euler = (tilt[0], tilt[1], turn); e.location = (at[0], at[1], at[2]-b[2][0]*k); return e
for o in list(scene.collection.objects):
    if o.type == "LIGHT": bpy.data.objects.remove(o)
# Zemin: tekerlek izli, engebeli toprak
n = 220; xs = np.linspace(-1, 1, n); X = np.sign(xs)*np.abs(xs)**1.8*140; Y = np.linspace(0, 1, n)**2.2*300-14
from mathutils import noise as mn
def h(x, y): d = min(1, abs(x)/14+max(0, y-6)/40); return .22*mn.noise((x*.35, y*.35, 0))+.07*mn.noise((x*1.3, y*1.3, 3))+d*2.6*mn.noise((x*.045, y*.045, 7))
V = [(float(x), float(y), h(x, y)) for y in Y for x in X]; F = [(j*n+i, j*n+i+1, (j+1)*n+i+1, (j+1)*n+i) for j in range(n-1) for i in range(n-1)]
me = bpy.data.meshes.new("Zemin"); me.from_pydata(V, [], F); me.polygons.foreach_set("use_smooth", [True]*len(F)); g = bpy.data.objects.new("Zemin", me); scene.collection.objects.link(g); MUD = mat("Çamur", [(70, 58, 44), (44, 38, 30)], scale=.5, rough=.75, bump=1, grain=5, wear=0, dirt=0); me.materials.append(MUD)
# Kadro
place("tank", (.3, 3.2, h(.3, 3.2)-.05), 8.6, 0, -2.25)
place("infantry", (-3.6, -1.8, h(-3.6, -1.8)), 1.85, 2, .5); place("infantry", (-4.9, .6, h(-4.9, .6)), 1.85, 2, .25); place("infantry", (4.1, -1.0, h(4.1, -1)), 1.85, 2, -.45)
place("infantry", (5.6, 2.4, h(5.6, 2.4)), 1.85, 2, -.2)
# Uzaktaki tanklar arka katmanda kalır
far = bpy.data.collections.new("uzak"); scene.collection.children.link(far)
for o in made["tank"].objects: far.objects.link(o.copy())
made["far"] = far; B["far"] = B["tank"]; VL.layer_collection.children["uzak"].exclude = True
place("far", (-13, 22, h(-13, 22)), 8.6, 0, -2.0); place("far", (15, 27, h(15, 27)), 8.6, 0, -2.6)
JET_ = place("plane", (-9, 42, 24), 16, 0, -2.3, (.35, -.12))
# Yıkık şehir silueti
RU = mat("Yıkık", [(58, 52, 48), (40, 36, 34)], scale=.3, wear=0, dirt=0); bm = bmesh.new()
for i in range(90):
    x = random.uniform(-120, 120); y = random.uniform(95, 190); w_, d_, H = random.uniform(5, 13), random.uniform(5, 10), random.uniform(5, 24)*(1.25 if abs(x) > 25 else .7)
    for k in range(int(w_/2.2)):   # parçalı çatı çizgisi
        hh = H*random.uniform(.55, 1); r = bmesh.ops.create_cube(bm, size=1); bmesh.ops.scale(bm, vec=(2.25, d_, hh), verts=r["verts"]); bmesh.ops.translate(bm, vec=(x+k*2.2, y, hh/2-1), verts=r["verts"])
me = bpy.data.meshes.new("Şehir"); bm.to_mesh(me); o = bpy.data.objects.new("Şehir", me); me.materials.append(RU); scene.collection.objects.link(o)
# Duman sütunları ve ateş
def smoke(x, y, r, H, lean, dens, seed, glow):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); me = bpy.data.meshes.new("Duman"); bm.to_mesh(me); o = bpy.data.objects.new("Duman", me); o.scale = (r*5, r*4, H); o.location = (x, y, H/2); scene.collection.objects.link(o)
    m = bpy.data.materials.new("Duman"); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); N = t.nodes.new; L = t.links.new
    out = N("ShaderNodeOutputMaterial"); v = N("ShaderNodeVolumePrincipled"); v.inputs["Color"].default_value = (.2, .17, .15, 1); L(v.outputs[0], out.inputs["Volume"]); tc = N("ShaderNodeTexCoord"); sp = N("ShaderNodeSeparateXYZ"); L(tc.outputs["Object"], sp.inputs[0])
    def M(op, a, b=0., c=0.):
        k = N("ShaderNodeMath"); k.operation = op
        for s, q in zip(k.inputs, (a, b, c)):
            if isinstance(q, (int, float)): s.default_value = q
            else: L(q, s)
        return k.outputs[0]
    z = M("ADD", sp.outputs[2], .5); nz = N("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 5/r*1.2; nz.inputs["Detail"].default_value = 7; nz.inputs["Distortion"].default_value = .6; mp = N("ShaderNodeMapping"); mp.inputs["Location"].default_value = (seed, seed*2, 0); geo = N("ShaderNodeNewGeometry"); L(geo.outputs["Position"], mp.inputs[0]); L(mp.outputs[0], nz.inputs["Vector"]); nz.inputs["Scale"].default_value = 1.1/r
    cx = M("SUBTRACT", sp.outputs[0], M("MULTIPLY", M("POWER", z, 1.4), lean)); wide = M("MULTIPLY_ADD", z, .2, .05); rr = M("SQRT", M("ADD", M("MULTIPLY", cx, cx), M("MULTIPLY", sp.outputs[1], sp.outputs[1]))); edge = M("SUBTRACT", 1, M("DIVIDE", rr, wide)); q = M("ADD", edge, M("MULTIPLY", M("SUBTRACT", nz.outputs[0], .5), 3.2))
    q = M("MULTIPLY", M("MINIMUM", M("MAXIMUM", q, 0), 1), M("SUBTRACT", 1, M("POWER", z, 3))); L(M("MULTIPLY", q, dens), v.inputs["Density"]); m_ = M("POWER", M("MAXIMUM", M("SUBTRACT", 1, M("MULTIPLY", z, 5)), 0), 2); L(M("MULTIPLY", M("MULTIPLY", q, m_), glow), v.inputs["Emission Strength"]); v.inputs["Emission Color"].default_value = (1, .28, .05, 1); me.materials.append(m)
smoke(-32, 105, 8, 62, .28, .22, 1, 1.6); smoke(30, 120, 10, 78, .26, .2, 5, 1.6); smoke(-76, 150, 12, 86, .24, .14, 9, 1.2); smoke(80, 160, 11, 80, .22, .14, 13, 1.2)
# Gök: ufukta kızıl, tepede soğuk
nt = w.node_tree; N = nt.nodes.new; L = nt.links.new; tc = N("ShaderNodeTexCoord"); sp = N("ShaderNodeSeparateXYZ"); L(tc.outputs["Generated"], sp.inputs[0]); r = N("ShaderNodeValToRGB"); e = r.color_ramp.elements; e[0].position = 0; e[0].color = (.95, .33, .09, 1); e[1].position = 1; e[1].color = (.02, .03, .05, 1)
for p, c in ((.06, (.8, .3, .1, 1)), (.16, (.34, .17, .11, 1)), (.34, (.1, .09, .1, 1))): q = e.new(p); q.color = c
nz = N("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 2.2; nz.inputs["Detail"].default_value = 9; mp = N("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1, 1, 5.5); L(tc.outputs["Generated"], mp.inputs[0]); L(mp.outputs[0], nz.inputs["Vector"]); ma = N("ShaderNodeMath"); ma.operation = "MULTIPLY_ADD"; L(nz.outputs[0], ma.inputs[0]); ma.inputs[1].default_value = .34; ma.inputs[2].default_value = -.15; ad = N("ShaderNodeMath"); L(ma.outputs[0], ad.inputs[0]); L(sp.outputs[2], ad.inputs[1]); L(ad.outputs[0], r.inputs[0]); L(r.outputs[0], nt.nodes["Background"].inputs[0]); nt.nodes["Background"].inputs[1].default_value = 1.0
def light(kind, at, look, e, c, size):
    l = bpy.data.lights.new("Işık", kind); l.energy = e; l.color = c; o = bpy.data.objects.new("Işık", l); o.location = at; o.rotation_euler = (Vector(look)-Vector(at)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o)
    if kind == "AREA": l.size = size
    else: l.angle = size
light("SUN", (40, 100, 16), (0, 0, 0), 4.2, (1, .5, .22), .04); light("AREA", (-12, -10, 9), (0, 3, 1), 2600, (.55, .7, 1), 9); light("AREA", (9, -9, 4), (0, 3, 1.5), 800, (1, .72, .5), 5)
# Pus
bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); me = bpy.data.meshes.new("Pus"); bm.to_mesh(me); o = bpy.data.objects.new("Pus", me); o.scale = (420, 330, 34); o.location = (0, 172, 14); scene.collection.objects.link(o); m = bpy.data.materials.new("Pus"); m.use_nodes = True; m.node_tree.nodes.clear(); v = m.node_tree.nodes.new("ShaderNodeVolumeScatter"); v.inputs["Color"].default_value = (.95, .72, .55, 1); v.inputs["Density"].default_value = .0042; v.inputs["Anisotropy"].default_value = .55; ou = m.node_tree.nodes.new("ShaderNodeOutputMaterial"); m.node_tree.links.new(v.outputs[0], ou.inputs["Volume"]); me.materials.append(m)
cd.type = "PERSP"; cd.lens = 30; cam.location = (0, -10.5, 1.35); cam.rotation_euler = (Vector((0, 4, 3.9))-cam.location).to_track_quat("-Z", "Y").to_euler(); cd.clip_end = 900; cd.dof.use_dof = True; cd.dof.focus_distance = 12.5; cd.dof.aperture_fstop = 2.0
scene.render.resolution_x = scene.render.resolution_y = W; scene.cycles.samples = SPP; scene.cycles.volume_step_rate = 2; scene.cycles.volume_max_steps = 160; scene.view_settings.exposure = .3
def shoot(name, back, near, jet):
    """Katman dışındakiler görünmez ama gölge ve ışık vermeye devam eder."""
    for o in scene.collection.objects:
        if o.type == "MESH": o.visible_camera = back
    for n_, v in (("tank", near), ("infantry", near), ("plane", jet), ("far", back)):
        for o in made[n_].objects: o.visible_camera = v
    JET_.hide_render = not jet; scene.render.film_transparent = not back; scene.render.image_settings.color_mode = "RGB" if back else "RGBA"; scene.render.filepath = os.path.join(DIR, name+".png"); bpy.ops.render.render(write_still=True)
shoot("arka", True, False, False); shoot("on", False, True, False)
cam.rotation_euler = (JET_.location-cam.location).to_track_quat("-Z", "Y").to_euler(); cd.lens = 70; cd.dof.use_dof = False; scene.render.resolution_x = 1024; scene.render.resolution_y = 640; shoot("jet", False, False, True)
