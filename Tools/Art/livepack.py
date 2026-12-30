"""Hareketli birliklerin karelerini kırpıp resimlere dizer.  Kullanım: python3 livepack.py <kare klasörü> <çıktı klasörü>
Kareler live.py'den gelir; klasörler: arac, gri, bere, uniform.py'deki ülkeler, boya resimleri için arac_m, gri_m, bere_m,
renk ölçmek için olc_<kıyafet>. Karesi olmayan resim (gemiler) eskisi gibi kalır.
live.json içindeki sıra LiveUnits.cs'deki Pose sırasıyla aynıdır: poz, adım, yön; sonra öbür kıyafetlerin askerleri."""
import glob, json, math, os, sys
import numpy as np
sys.dont_write_bytecode = True; HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, "..", "MapBake")]
import uniform as U
from provinces import C
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter
SRC, OUT = sys.argv[1:3]
SHEETS = ["tank", "soldier", "gun", "ship", "truck", "flak", "landing"]; SCALE = [1, .7, .8, 1, .85, .95, 1]; SEA = (3, 6); UP = math.sqrt(1-(.82/math.sqrt(.75**2+1+.82**2))**2); GAP, WIDTH = 6, 2048
POSES = [(0, ["govde"], 32), (0, ["kule0", "kule1"], 32), (1, [f"kos{i}" for i in range(8)], 8), (1, ["ayak0", "ayak1"], 8), (1, ["diz0", "diz1"], 8), (1, [f"dus{i}" for i in range(4)], 8), (2, [f"top{i}" for i in range(6)], 16), (3, [f"gemi{i}" for i in range(3)], 32),
         (4, ["kamyon"], 32), (4, ["ceken"], 32), (5, ["arac"], 32), (5, ["rampa0", "rampa1"], 32), (6, ["cikarma"], 32)]
folder = ["arac", "gri", "arac", None, "arac", "arac", None]; masked = [0, 1, 2, 4, 5, 7]   # boyanan resimler
for w in U.SOLDIERS[1:]: SHEETS.append("soldier-"+w.lower()); SCALE.append(.7); folder.append(w); POSES += [(len(SHEETS)-1, st, n) for q, st, n in POSES[2:6]]
files = {d: {os.path.basename(f).split("@")[0]: f for f in glob.glob(f"{SRC}/{d}/*.png")} for d in os.listdir(SRC)}; rims = {}; cells = []; ppu = [0]*len(SHEETS)
old = json.load(open(OUT+"/live.json")); BASE = 608
def paint(f, n, b, body):   # boya resmi: kenarlardaki renk dışarı taşar ki küçülünce gri çizgi kalmasın
    a = np.asarray(Image.open(f).convert("RGBA").resize((n, n), Image.LANCZOS).crop(b)).astype(float); full = a[..., 3] > 100; rgb = np.where(full[..., None], a[..., :3], 0)
    for _ in range(5):
        for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
            q, g = np.roll(rgb, (dy, dx), (0, 1)), np.roll(full, (dy, dx), (0, 1)); new = g & ~full; rgb[new] = q[new]; full = full | new
    return Image.fromarray(rgb.round().astype("uint8"))
def rim(n):
    if n not in rims:
        c = (n-1)/2; r = Image.new("L", (n, n)); r.putdata([int(255*min(1, max(0, (1-max(abs(x-c), abs(y-c))/c)/.3))) for y in range(n) for x in range(n)]); rims[n] = r
    return rims[n]
for sheet, steps, turns in POSES:
    if not folder[sheet]: cells += [[sheet, c] for c in old["cells"] if c["s"] == sheet]; ppu[sheet] = old["ppu"][sheet]; continue
    for s in steps:
        for t in range(turns):
            f = files[folder[sheet]][f"{s}_{t:02}"]; unit, high = map(float, os.path.basename(f)[:-4].split("@")[1].split("_")); k = SCALE[sheet]; ppu[sheet] = unit*k
            im = Image.open(f).convert("RGBA"); n = round(im.width/2*k); im = im.resize((n, n), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1, 60, 2)); a = im.getchannel("A"); ax, ay = n/2, n/2+high*unit*k*UP
            if sheet not in SEA:   # haritada küçükken seçilsin; yer gölgesi kare kenarına varmadan söner
                body = a.point(lambda v: 255 if v > 217 else 0); rgb = ImageEnhance.Brightness(im.convert("RGB")).enhance({"SAU": 1.05, "UKR": 1.12}.get(folder[sheet], 1.25))
                if s == "govde":   # kulenin gölgesi
                    m = Image.new("L", (n, n)); u = unit*k; ImageDraw.Draw(m).ellipse((ax-.7*u, ay-.81*u, ax+.7*u, ay-.11*u), fill=110); rgb = Image.composite(Image.new("RGB", (n, n), (11, 10, 7)), rgb, m.filter(ImageFilter.GaussianBlur(3)))
                im = Image.merge("RGBA", (*rgb.split(), Image.composite(a, ImageChops.multiply(a.point(lambda v: max(0, int((v-14)*255/241))), rim(n)), body)))
            b = im.getchannel("A").point(lambda v: 255 if v > 5 else 0).getbbox(); cells.append([sheet, im.crop(b), ax-b[0], ay-b[1], paint(files[folder[sheet]+"_m"][f"{s}_{t:02}"], n, b, None) if sheet in masked else None])
out = [None]*len(cells); mb = 0
for sheet, name in enumerate(SHEETS):
    if not folder[sheet]:
        for i, c in enumerate(cells):
            if c[0] == sheet: out[i] = c[1]
        continue
    mine = sorted((i for i, c in enumerate(cells) if c[0] == sheet), key=lambda i: -cells[i][1].height); x = y = row = 0; at = {}
    for i in mine:
        w, h = cells[i][1].size
        if x+w+GAP > WIDTH: x, y, row = 0, y+row, 0
        at[i] = (x, y); x += w+GAP; row = max(row, h+GAP)
    H = (y+row+3)//4*4; assert H <= 2048, (name, H); im = Image.new("RGBA", (WIDTH, H)); pm = Image.new("RGB", (WIDTH, H))
    for i, p in at.items():
        c = cells[i]; w, h = c[1].size; im.paste(c[1], p); c[4] and pm.paste(c[4], p); out[i] = dict(s=sheet, x=p[0], y=H-p[1]-h, w=w, h=h, px=round(c[2]/w, 4), py=round(1-c[3]/h, 4))
    im.save(f"{OUT}/live-{name}.png"); mb += WIDTH*H*4/9*4/3/1e6; print(name, im.size, len(mine))
    if sheet in masked: k = 1 if name.startswith("soldier") else 2; pm.resize((WIDTH//k, H//k), Image.BOX).save(f"{OUT}/live-{name}-paint.png"); mb += WIDTH*H/k/k*4/9*4/3/1e6
assert len(out) == BASE+128*(len(U.SOLDIERS)-1), len(out)

# Bir yerin rengi, gri resimden ülkenin resmine geçmek için neyle çarpılacağıdır; oyun gibi doğrusal ışıkta ölçülür.
def load(f): return np.asarray(Image.open(f).convert("RGBA")).astype(float)/255
def light(v): return np.where(v > .04045, ((v+.055)/1.055)**2.4, v/12.92)
def measure(names, colour, grey, mask, codes):
    A, B, M = (np.concatenate([load(files[d][k]).reshape(-1, 4) for k in names]) for d in (colour, grey, mask)); solid = (A[:, 3] > .99) & (B[:, 3] > .99) & (M[:, 3] > .99); res = {}
    for z in codes:
        on = solid & (np.abs(M[:, :3]-z).max(1) < .1); a, b = light(A[on, :3]), light(B[on, :3]); assert on.sum() > 60, (colour, z, on.sum()); t = (a*b).sum(0)/(b*b).sum(0); l = t@(.21, .72, .07); res[z] = l*(t/l)**1.35*min(1, l)**.35/(1+.4*max(0, l-1))   # haritada ayrılsınlar: renk canlı, koyu daha koyu, açık olan beyaza kaçmaz
    return res
def table(z): return [round(float(v), 4) for r_ in range(8) for v in z.get((r_ & 1, r_ >> 1 & 1, r_ >> 2 & 1), (1, 1, 1))]
wear = []
for w in U.OUTFITS:
    head = "bere" if U.OUTFITS[w][0] == "bere" else "gri"; men = measure(["ayak0_00", "ayak0_04"], "olc_"+w, head, head+"_m", [U.T1, U.T2, U.T3, U.T4, U.SOLID, U.FOOT]+[U.HEADGEAR]*(head == "bere"))
    car = measure(["govde_00", "govde_16", "kule0_00", "kule0_16"], "olc_"+w, "arac", "arac_m", [U.T1, U.T2, U.T3, U.SOLID]); car.update({U.VESTED: men[U.SOLID], U.DARKC: men[U.T2], U.LIGHTC: (men[U.T1]+men[U.T3])/2})
    wear.append(dict(name=w, men=U.SOLDIERS.index(U.soldier(w)), soldier=table(men), car=table(car)))
names = list(U.OUTFITS)
json.dump(dict(ppu=ppu, painted=masked, wear=wear, countries=[names.index(U.outfit(c[0])) for c in C], cells=out), open(f"{OUT}/live.json", "w"), separators=(",", ":")); print(len(out), "kare, bellekte", round(mb, 1), "MB")
