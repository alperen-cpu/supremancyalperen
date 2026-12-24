"""Uygulama simgesi (1024x1024): karanlık harita, kızıl parlayan kıyı ve öndeki tank.
1) blender -b --factory-startup --python appicon.py -- <klasör>   tankı çizer (tank.png)
2) python3 appicon.py <klasör> <çıktı.png>                        haritayı çizip birleştirir"""
import os, sys, json, math
HERE = os.path.dirname(os.path.abspath(__file__))
try: import bpy
except ImportError: bpy = None
if bpy:
    DIR = os.path.abspath(sys.argv[sys.argv.index("--")+1])
    sys.argv = sys.argv[:sys.argv.index("--")+1]+["-", "-", "tank"]
    exec(open(os.path.join(HERE, "icons.py"), encoding="utf-8").read())
    for o in list(scene.collection.objects):
        if o.type == "LIGHT": bpy.data.objects.remove(o)
    for o in made["tank"].objects:
        if o.is_shadow_catcher: o.hide_render = True
    # Alçaktan, namlu izleyiciye yakın; arkadan cephenin kızıl ışığı vurur.
    d = Vector((1, -.95, .5)); q = (-d).to_track_quat("-Z", "Y"); inv = q.to_matrix().transposed()
    P = [inv @ (o.matrix_world @ v.co) for o in made["tank"].objects if o.type == "MESH" and not o.is_shadow_catcher for v in o.data.vertices]
    x0, x1, y0, y1 = min(p.x for p in P), max(p.x for p in P), min(p.y for p in P), max(p.y for p in P); size = max(x1-x0, y1-y0)
    cd.type = "PERSP"; cd.lens = 50; dist = size*1.75
    cam.rotation_euler = q.to_euler(); cam.location = q.to_matrix() @ Vector(((x0+x1)/2, (y0+y1)/2, sum(p.z for p in P)/len(P)+dist)); cd.clip_end = 100
    lamp("Ana", (.75, .1, .95), 4.2, (1, .93, .84), .05); lamp("Kızıl", (-1.15, 0, .25), 7.5, (1, .36, .14), .08); lamp("Soğuk", (1.2, 0, -.6), 1.3, (.5, .75, 1), .4)
    w.node_tree.nodes["Background"].inputs[1].default_value = .45
    scene.render.resolution_x = scene.render.resolution_y = 1400; scene.cycles.samples = 96
    scene.render.filepath = os.path.join(DIR, "tank.png"); bpy.ops.render.render(write_still=True)
    sys.exit()

from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageEnhance
DIR, OUT = sys.argv[1:3]; N = 2048
M = json.load(open(os.path.join(HERE, "../../Assets/Game/Map/europe.json")))
T, D, CX, CY, F = .80, 19, 11.6, -3.2, N*1.0
def at(x, y, z=0):
    X, Y = x-CX, max(y-CY, -14);   # kameranın arkasına geçmesin
    d = D+Y*math.sin(T)-z*math.cos(T); return N*.5+F*X/d, N*.40-F*(Y*math.cos(T)+z*math.sin(T))/d
def ring(r, z=0): return [at(r[i], r[i+1], z) for i in range(0, len(r), 2)]
def tone(p):   # ülke rengi yok: simge gerçek bir savaşı göstermesin
    k = 1+.16*math.sin(p["country"]*2.4); return tuple(int(v*k) for v in (62, 76, 84))
img = Image.new("RGB", (N, N), (9, 18, 25)); land = Image.new("L", (N, N), 0); dl = ImageDraw.Draw(land)
for p in M["provinces"]:
    for r in p["rings"]: dl.polygon(ring(r["p"]), fill=255)
glow = land.filter(ImageFilter.GaussianBlur(34)).point(lambda v: int(v*.55)); img.paste((63, 150, 190), mask=glow)
d = ImageDraw.Draw(img)
for p in M["provinces"]:
    for r in p["rings"]: d.polygon(ring(r["p"], -.3), fill=(5, 8, 11))
for p in M["provinces"]:
    for r in p["rings"]: d.polygon(ring(r["p"]), fill=tone(p))
own = lambda i: M["provinces"][i]["country"] if i >= 0 else i
front = Image.new("L", (N, N), 0); df = ImageDraw.Draw(front)
for b in M["borders"]:
    a, e = own(b["a"]), own(b["b"])
    if a == e: continue
    q = b["p"]; x, y = sum(q[::2])/len(q[::2]), sum(q[1::2])/len(q[1::2])
    if b["b"] == -1 and 0 < x < 16 and -9.5 < y < 1.5: df.line(ring(q), fill=255, width=26, joint="curve")   # Karadeniz kıyısı
    else: d.line(ring(q), fill=(126, 176, 194) if b["b"] == -1 else (112, 124, 128), width=9, joint="curve")
def add(im, mask, color, k): return ImageChops.add(im, Image.merge("RGB", [mask.point(lambda v, c=c: min(255, int(v*c/255*k))) for c in color]))
img = add(img, front.filter(ImageFilter.GaussianBlur(90)), (255, 60, 20), 2.6); img = add(img, front.filter(ImageFilter.GaussianBlur(26)), (255, 80, 30), 1.6); img.paste((255, 196, 140), mask=front.filter(ImageFilter.GaussianBlur(3)))
# Kenarlar ve tankın arkası kararır
shade = Image.new("L", (N//8, N//8)); n = N//8
shade.putdata([int(255*min(.86, max(0, math.hypot(x/n-.5, (y/n-.42)*1.0)-.30)*1.9+max(0, y/n-.62)*1.3)) for y in range(n) for x in range(n)])
img.paste((4, 7, 10), mask=shade.resize((N, N), Image.BICUBIC))
tank = Image.open(os.path.join(DIR, "tank.png")).convert("RGBA"); a_ = tank.getchannel("A"); tank = ImageEnhance.Contrast(ImageEnhance.Brightness(tank.convert("RGB")).enhance(1.45)).enhance(1.12); tank.putalpha(a_); tank = tank.crop(tank.getchannel("A").getbbox()); w = int(N*.90); tank = tank.resize((w, int(tank.height*w/tank.width)), Image.LANCZOS)
x, y = (N-w)//2, int(N*.90)-tank.height
full = Image.new("RGBA", (N, N)); full.alpha_composite(tank, (x, y)); A = full.getchannel("A")
ground = Image.new("L", (N, N), 0); ImageDraw.Draw(ground).ellipse((x+w*.04, y+tank.height*.66, x+w*.96, y+tank.height*1.08), fill=235); img.paste((2, 4, 6), mask=ground.filter(ImageFilter.GaussianBlur(60)))
rim = ImageChops.subtract(A.filter(ImageFilter.GaussianBlur(30)), A); img = add(img, rim, (255, 96, 40), .75)
img.paste(full, mask=A)
img.resize((1024, 1024), Image.LANCZOS).save(OUT)   # App Store saydamlık istemez
