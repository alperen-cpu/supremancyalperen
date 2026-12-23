"""Menülerin metal kaplamaları (9 parçalı): python3 ui.py <çıktı klasörü>"""
import sys, os, random
from PIL import Image, ImageDraw, ImageFilter, ImageChops
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); random.seed(3); K = 4   # kenar yumuşatma için 4 kat büyük çizilir
def shape(n, m, cut): c = cut; return [(m+c, m), (n-m-c, m), (n-m, m+c), (n-m, n-m-c), (n-m-c, n-m), (m+c, n-m), (m, n-m-c), (m, m+c)]
def mask(n, m, cut): i = Image.new("L", (n*K, n*K)); ImageDraw.Draw(i).polygon([(x*K, y*K) for x, y in shape(n, m, cut)], fill=255); return i.resize((n, n), Image.LANCZOS)
def grain(n, amount): a = Image.effect_noise((n, n), amount); b = Image.effect_noise((n, n), amount*2).resize((n*6, n)).crop((0, 0, n, n)).filter(ImageFilter.GaussianBlur(.6)); return ImageChops.blend(a, b, .5)
def plate(name, n, top, bottom, edge, cut=8, glow=None, press=False, bolts=False, alpha=255, scratch=10):
    g = Image.new("RGB", (1, n)); t, b = (bottom, top) if press else (top, bottom)
    for y in range(n): g.putpixel((0, y), tuple(int(t[i]+(b[i]-t[i])*y/(n-1)) for i in range(3)))
    body = g.resize((n, n)); gr = grain(n, scratch); body = ImageChops.add(body, Image.merge("RGB", (gr,)*3), 1, -128)
    im = Image.new("RGBA", (n, n)); im.paste((6, 7, 8, 255), (0, 0), mask(n, 0, cut)); im.paste(edge+(255,), (0, 0), mask(n, 1.5, cut-.4)); im.paste((14, 15, 16, 255), (0, 0), mask(n, 3, cut-.9)); inner = mask(n, 4, cut-1.3); im.paste(body.convert("RGBA"), (0, 0), inner)
    up, dn = (-1, 1) if not press else (1, -1); hi = ImageChops.subtract(inner, ImageChops.offset(inner, 0, -up)); lo = ImageChops.subtract(inner, ImageChops.offset(inner, 0, -dn))
    im.paste((255, 255, 255, 255), (0, 0), hi.point(lambda v: v*.22)); im.paste((0, 0, 0, 255), (0, 0), lo.point(lambda v: v*.55))
    if glow: s = mask(n, 4, cut-1.3); k = ImageChops.subtract(s, s.filter(ImageFilter.GaussianBlur(n/9)).point(lambda v: min(255, int(v*1.25)))); im.paste(glow+(255,), (0, 0), k.point(lambda v: min(255, int(v*1.5))))
    if bolts:
        d = Image.new("RGBA", (n*K, n*K)); q = ImageDraw.Draw(d)
        for x in (13, n-13):
            for y in (13, n-13):
                for r, c in ((4.2, (8, 9, 10, 255)), (3.4, (96, 100, 98, 255)), (2.6, (62, 66, 65, 255))): q.ellipse([(x-r)*K, (y-r)*K, (x+r)*K, (y+r)*K], fill=c)
                a = random.uniform(-2, 2); q.line([(x-2.2)*K, (y-a)*K, (x+2.2)*K, (y+a)*K], fill=(14, 15, 16, 255), width=K)
        im.alpha_composite(d.resize((n, n), Image.LANCZOS))
    if alpha < 255: im.putalpha(im.getchannel("A").point(lambda v: v*alpha//255))
    im.save(os.path.join(OUT, name+".png"))
plate("panel", 96, (44, 48, 46), (24, 27, 27), (98, 102, 88), 12, bolts=True, scratch=5)
plate("bar", 64, (40, 44, 42), (20, 22, 23), (70, 74, 66), 1.6, scratch=5)
plate("kuyu", 48, (14, 16, 17), (22, 25, 25), (54, 58, 52), 6, press=True, scratch=6)
for name, top, bottom, edge, glow in (("dugme", (78, 84, 72), (46, 51, 45), (122, 128, 104), None), ("sari", (196, 146, 46), (128, 86, 22), (238, 196, 104), (255, 214, 120)), ("kirmizi", (142, 44, 32), (82, 22, 18), (206, 92, 70), None), ("mavi", (48, 92, 122), (24, 52, 76), (110, 164, 196), None)):
    plate(name, 48, top, bottom, edge, 7, glow); plate(name+"_basili", 48, tuple(int(v*.72) for v in top), tuple(int(v*.8) for v in bottom), edge, 7, glow, press=True)
# Giriş ekranında yazının arkasını karartan geçiş
g = Image.new("RGBA", (256, 1))
for x in range(256): g.putpixel((x, 0), (6, 7, 8, int(235*max(0, 1-x/255)**1.25)))
g.resize((256, 4)).save(os.path.join(OUT, "golge.png"))
g.rotate(90, expand=True).resize((4, 256)).save(os.path.join(OUT, "golge_alt.png"))
# Ufuktaki patlama parıltısı
p = Image.new("RGBA", (256, 256)); q = p.load()
for y in range(256):
    for x in range(256):
        r = min(1, (((x-127.5)/127.5)**2+((y-127.5)/127.5)**2)**.5); a = (1-r)**2.2; q[x, y] = (255, int(120+120*(1-r)**1.5), int(40+150*(1-r)**4), int(255*a))
p.save(os.path.join(OUT, "parlama.png"))
