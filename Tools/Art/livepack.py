"""Hareketli birliklerin karelerini kırpıp resimlere dizer.  Kullanım: python3 livepack.py <kare klasörü> <çıktı klasörü>
Kareler live.py'den gelir. live.json içindeki sıra LiveUnits.cs'deki Pose sırasıyla aynıdır: poz, adım, yön."""
import glob, json, math, os, sys
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter
SRC, OUT = sys.argv[1:3]
SHEETS = ["tank", "soldier", "gun", "ship", "truck", "flak", "landing"]; SCALE = [1, .7, .8, 1, .85, .95, 1]; SEA = (3, 6); UP = math.sqrt(1-(.82/math.sqrt(.75**2+1+.82**2))**2); GAP, WIDTH = 6, 2048
POSES = [(0, ["govde"], 32), (0, ["kule0", "kule1"], 32), (1, [f"kos{i}" for i in range(8)], 8), (1, ["ayak0", "ayak1"], 8), (1, ["diz0", "diz1"], 8), (1, [f"dus{i}" for i in range(4)], 8), (2, [f"top{i}" for i in range(6)], 16), (3, [f"gemi{i}" for i in range(3)], 32),
         (4, ["kamyon"], 32), (4, ["ceken"], 32), (5, ["arac"], 32), (5, ["rampa0", "rampa1"], 32), (6, ["cikarma"], 32)]
files = {os.path.basename(f).split("@")[0]: f for f in glob.glob(SRC+"/*.png")}; rims = {}; cells = []; ppu = [0]*len(SHEETS)
def rim(n):
    if n not in rims:
        c = (n-1)/2; r = Image.new("L", (n, n)); r.putdata([int(255*min(1, max(0, (1-max(abs(x-c), abs(y-c))/c)/.3))) for y in range(n) for x in range(n)]); rims[n] = r
    return rims[n]
for sheet, steps, turns in POSES:
    for s in steps:
        for t in range(turns):
            f = files[f"{s}_{t:02}"]; unit, high = map(float, os.path.basename(f)[:-4].split("@")[1].split("_")); k = SCALE[sheet]; ppu[sheet] = unit*k
            im = Image.open(f).convert("RGBA"); n = round(im.width/2*k); im = im.resize((n, n), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1, 60, 2)); a = im.getchannel("A"); ax, ay = n/2, n/2+high*unit*k*UP
            if sheet not in SEA:   # haritada küçükken seçilsin; yer gölgesi kare kenarına varmadan söner
                body = a.point(lambda v: 255 if v > 217 else 0); rgb = ImageEnhance.Brightness(im.convert("RGB")).enhance(1.25)
                if s == "govde":   # kulenin gölgesi
                    m = Image.new("L", (n, n)); u = unit*k; ImageDraw.Draw(m).ellipse((ax-.7*u, ay-.81*u, ax+.7*u, ay-.11*u), fill=110); rgb = Image.composite(Image.new("RGB", (n, n), (11, 10, 7)), rgb, m.filter(ImageFilter.GaussianBlur(3)))
                im = Image.merge("RGBA", (*rgb.split(), Image.composite(a, ImageChops.multiply(a.point(lambda v: max(0, int((v-14)*255/241))), rim(n)), body)))
            b = im.getchannel("A").point(lambda v: 255 if v > 5 else 0).getbbox(); cells.append([sheet, im.crop(b), ax-b[0], ay-b[1]])
out = [None]*len(cells); mb = 0
for sheet, name in enumerate(SHEETS):
    mine = sorted((i for i, c in enumerate(cells) if c[0] == sheet), key=lambda i: -cells[i][1].height); x = y = row = 0; at = {}
    for i in mine:
        w, h = cells[i][1].size
        if x+w+GAP > WIDTH: x, y, row = 0, y+row, 0
        at[i] = (x, y); x += w+GAP; row = max(row, h+GAP)
    H = (y+row+3)//4*4; assert H <= 2048, (name, H); im = Image.new("RGBA", (WIDTH, H))
    for i, p in at.items():
        c = cells[i]; w, h = c[1].size; im.paste(c[1], p); out[i] = dict(s=sheet, x=p[0], y=H-p[1]-h, w=w, h=h, px=round(c[2]/w, 4), py=round(1-c[3]/h, 4))
    im.save(f"{OUT}/live-{name}.png"); mb += WIDTH*H*4/9*4/3/1e6; print(name, im.size, len(mine))
json.dump(dict(ppu=ppu, cells=out), open(f"{OUT}/live.json", "w"), separators=(",", ":")); print(len(out), "kare, bellekte", round(mb, 1), "MB")
