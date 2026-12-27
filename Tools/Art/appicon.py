"""Uygulama simgesi (1024x1024): çelik kalkan üstünde altın yıldız ve defne.
1) blender -b --factory-startup --python appicon.py -- <klasör>   armayı çizer (arma.png)
2) python3 appicon.py <klasör> <çıktı.png>                        zemine oturtur
3) python3 appicon.py kirp <resim.png>                            logonun boş kenarlarını keser"""
import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
try: import bpy
except ImportError: bpy = None
if bpy:
    DIR = os.path.abspath(sys.argv[sys.argv.index("--")+1])
    sys.argv = sys.argv[:sys.argv.index("--")+1]+["-", "-", "crown"]
    exec(open(os.path.join(HERE, "icons.py"), encoding="utf-8").read())
    for o in list(scene.collection.objects):
        if o.type == "LIGHT": bpy.data.objects.remove(o)
    col = bpy.data.collections.new("Kalkan"); scene.collection.children.link(col)
    P = [(-1.12, 1.12), (0, 1.32), (1.12, 1.12), (1.08, -.1), (.72, -.88), (0, -1.42), (-.72, -.88), (-1.08, -.1)]
    GROOVE = mat("Oluk", [(66, 72, 74), (38, 43, 46)], .85, .42, 2.4, .16, .35, 30, .6, .7); EDGE = mat("Kenar", [(176, 172, 160), (120, 116, 106)], .9, .32, 2.4, .16, .3, 30, .7, .6); FIELD = mat("Zemin", [(30, 50, 68), (16, 28, 40)], .6, .45, 3, .16, .3, 30, .5, .8)
    size = lambda k: [(x*k, z*k-.02) for x, z in P]
    poly(EDGE, size(1), .16, .40, .05); poly(GROOVE, size(.90), .10, .3, .03); poly(EDGE, size(.845), .09, .3, .012); poly(FIELD, size(.82), .07, .3, .02)
    for o in made["crown"].objects: o.scale = o.scale*.8; o.location = o.location*.8+Vector((0, -.02, .04))
    cd.type = "PERSP"; cd.lens = 78; cam.location = (0, -7, -.35); cam.rotation_euler = (Vector((0, 0, -.05))-cam.location).to_track_quat("-Z", "Y").to_euler()
    w.node_tree.nodes["Background"].inputs[1].default_value = .5
    lamp("a", (.75, 0, -.6), 5, (1, .93, .82), .06); lamp("b", (1.9, 0, .8), 3.2, (1, .42, .16), .1); lamp("c", (.5, 0, .9), 1.2, (.7, .85, 1), .3)
    scene.render.resolution_x = scene.render.resolution_y = 1400; scene.cycles.samples = 64
    scene.render.filepath = os.path.join(DIR, "arma.png"); bpy.ops.render.render(write_still=True)
    sys.exit()

from PIL import Image, ImageFilter
if sys.argv[1] == "kirp":
    im = Image.open(sys.argv[2]).convert("RGBA"); im.crop(im.getchannel("A").point(lambda v: 255 if v > 6 else 0).getbbox()).save(sys.argv[2]); sys.exit()
DIR, OUT = sys.argv[1:3]; N, n = 2048, 512
STOPS = [(0, (206, 96, 30)), (.3, (120, 46, 18)), (.75, (16, 16, 19))]
def tone(r):
    for (a, c), (b, e) in zip(STOPS, STOPS[1:]):
        if r <= b: return tuple(int(p+(q-p)*(r-a)/(b-a)) for p, q in zip(c, e))
    return STOPS[-1][1]
img = Image.new("RGB", (n, n)); img.putdata([tone(math.hypot(x/n-.5, y/n-.45)) for y in range(n) for x in range(n)]); img = img.resize((N, N), Image.BICUBIC)
arms = Image.open(os.path.join(DIR, "arma.png")).convert("RGBA"); arms = arms.crop(arms.getbbox()); h = int(N*.86); arms = arms.resize((int(arms.width*h/arms.height), h), Image.LANCZOS)
full = Image.new("RGBA", (N, N)); full.alpha_composite(arms, ((N-arms.width)//2, int(N*.07))); A = full.getchannel("A")
shadow = Image.new("L", (N, N)); shadow.paste(A, (0, 40)); img.paste((4, 4, 6), mask=shadow.filter(ImageFilter.GaussianBlur(50)).point(lambda v: int(v*.8)))
img.paste(full, mask=A); img.resize((1024, 1024), Image.LANCZOS).save(OUT)   # App Store saydamlık istemez
