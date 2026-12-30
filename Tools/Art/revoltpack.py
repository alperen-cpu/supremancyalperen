"""revolt.py çıktılarını citypack'in beklediği yere oturtur ve isyan simgesini kurar: çerçeve ve maskeli isyancı.
Kullanım: python3 revoltpack.py <revolt.py klasörü> <boş klasör> <rebel.py resmi>, sonra cityadd.py <o klasör> <Art klasörü>"""
import math, sys
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter
SRC, OUT, REBEL = sys.argv[1:4]; N, P = 600, .836*.5*114   # tuval ve citypack'teki ayak noktası
def put(name, im, foot):
    c = Image.new("RGBA", (N, N)); c.alpha_composite(im, (round(N/2-im.width/2), round(N/2+P-foot))); c.save(f"{OUT}/{name}.png")
# ---- simge: 512'lik tuvalde çizilir, 300'e iner ----
M, C, R = 512, 256, 180
one = lambda v: max(0, min(1, v))
def disc(r, soft=0):
    m = Image.new("L", (M*2, M*2)); ImageDraw.Draw(m).ellipse([2*(C-r)]*2+[2*(C+r)]*2, fill=255); m = m.resize((M, M), 1); return m.filter(ImageFilter.GaussianBlur(soft)) if soft else m
def flames(k=3):
    im = Image.new("RGBA", (M*k, M*k)); d = ImageDraw.Draw(im); T = [(-150, 95, 230, -26), (-95, 120, 330, 10), (-30, 130, 400, -18), (45, 130, 365, 20), (105, 115, 300, -8), (152, 90, 215, 26)]
    for wide, high, c in ((1.16, 1.07, (110, 14, 6)), (1, 1, (232, 52, 14)), (.74, .76, (255, 138, 20)), (.48, .52, (255, 214, 70))):
        for x, w, h, lean in T:
            left, right = [], []
            for i in range(41):
                t = i/40; q = w*wide*.5*math.sin(math.pi*(.28+t*.72))**.9*(1-t)**.35*1.25 if t < 1 else 0; mx = C+x+lean*high*t*t+w*wide*.16*math.sin(t*5.2+(C+x)*.05)*t; my = C+215-h*high*t
                left.append(((mx-q)*k, my*k)); right.append(((mx+q)*k, my*k))
            d.polygon(left+right[::-1], fill=c)
    return im.resize((M, M), 1)
def frame():   # arada koyu bir oluk kalır, dolan dilimleri oyun çizer
    im = Image.new("RGBA", (M, M)); shade = Image.new("RGBA", (M, M), (0, 0, 0, 255)); shade.putalpha(ImageChops.offset(disc(R+44, 7), 0, 5).point(lambda v: int(v*.75))); im.alpha_composite(shade)
    b = Image.new("RGBA", (M, M)); b.putdata([(*[int(18+v*one(1-math.hypot(i % M-C, i//M-C-40)/260)*1.3) for v in (96, 28, 17)], 255) for i in range(M*M)])
    b.alpha_composite(flames()); b.putalpha(disc(R)); im.alpha_composite(b); o = Image.new("RGBA", (M, M)); px = o.load()
    for y in range(M):
        for x in range(M):
            dx, dy = x-C+.5, y-C+.5; d = math.hypot(dx, dy)
            if not R-10 < d < R+46: continue
            light = .62+.38*math.cos(math.atan2(dy, dx)+2.1); c = (18, 12, 10)
            for r0, r1, f in ((R+30, R+42, lambda t: .45+.75*(light if t > .5 else 1-light*.75)), (R-4, R+4, lambda t: .5+.6*(1-light))):
                k = one(d-r0+.5)*one(r1-d+.5); v = f((d-r0)/(r1-r0)); c = tuple(p*(1-k)+min(255, q*v)*k for p, q in zip(c, (255, 192, 88)))
            px[x, y] = (*map(int, c), int(255*one(d-R+8)*one(R+45.5-d)))
    im.alpha_composite(o); return im
def rebel():
    m = Image.open(REBEL).convert("RGBA"); m = m.crop(m.getchannel("A").point(lambda v: 255 if v > 90 else 0).getbbox()); a = m.getchannel("A")
    m = ImageEnhance.Contrast(ImageEnhance.Color(m.convert("RGB")).enhance(1.22)).enhance(1.12).convert("RGBA"); m.putalpha(a); k = min(390/m.width, 440/m.height); m = m.resize((round(m.width*k), round(m.height*k)), 1)
    l = Image.new("RGBA", (M, M)); l.alpha_composite(m, (C-m.width//2, max(8, C+R+6-m.height))); a = l.getchannel("A").point(lambda v: 255 if v > 110 else 0)
    for _ in range(4): a = a.filter(ImageFilter.MaxFilter(5))
    o = Image.new("RGBA", (M, M), (24, 10, 8, 255)); o.putalpha(a.filter(ImageFilter.GaussianBlur(1.1))); o.alpha_composite(l)
    keep = Image.new("L", (M, M)); keep.paste(255, (0, 0, M, C-20)); o.putalpha(ImageChops.multiply(o.getchannel("A"), ImageChops.lighter(disc(R-4), keep))); return o   # altta çerçevenin içinde kalır
for f, name, ppu, h in (("halk@64_0.9", "halk", 64, .9), ("isyanci@64_0.9", "isyanci", 64, .9), ("dirilis@60_1.6", "dirilis", 60, 1.6)):
    im = Image.open(f"{SRC}/{f}.png").convert("RGBA"); im = im.resize((im.width//2, im.height//2), Image.BOX)
    im.putalpha(im.getchannel("A").point(lambda v: max(0, round((v-20)*255/235))))   # gölgenin kenardaki sisi
    put(name, im, im.height/2+.836*h*ppu)
for name, im in (("isyan-cerceve", frame()), ("isyan-yuz", rebel())): put(name, im.resize((300, 300), 1), 150)
