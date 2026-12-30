"""city.py çıktılarını tek resme dizer; gece ışıkları yarı boyda aynı yerleşimle.
Kullanım: python3 citypack.py <png klasörü> <Art klasörü>  ->  city.png, city-lights.png, city.json"""
import glob, json, os, sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter
SRC, OUT = sys.argv[1:3]; PPU, W = 114, 2048
BLOCK = ("ev", "ap", "ku", "meydan", "park")
def lamps(name):   # sokak ve avlu lambaları: x, y, çap
    if name.startswith(BLOCK): return [(x, y, 24) for x, y in ((-.76, -.76), (.76, -.76), (.76, .76), (0, -.78), (.78, 0))]
    if name.startswith(("proje", "roket")): return []
    level = int(name[-1]) if name[-1].isdigit() else 0; k = (0, .5, .74, 1)[level]
    if name.startswith("hava"):
        half, y = {1: (1.1, -.45), 2: (1.5, -.55), 3: (2.05, -.95)}[level]; n = int(half*8)
        return [(-half+.05+i*(2*half-.1)/n, y+s, 22) for i in range(n+1) for s in (-.32, .32)]
    if level: return [(x*k, y*k, 40) for x, y in ((-1.7, -.95), (-.6, -1.2), (.6, -1.15), (1.6, -.75))]
    return []
G = Image.new("L", (64, 64)); G.putdata([int(255*max(0, 1-(((i % 64-31.5)**2+(i//64-31.5)**2)**.5)/32)**2.2) for i in range(4096)])
def grounded(im, pivot):   # yıkık resimde havada asılı kalan parçaları siler
    w, h = im.size; a = im.getchannel("A").tobytes(); seen = bytearray(w*h); out = im.load()
    for start in range(w*h):
        if seen[start] or a[start] < 40: continue
        seen[start] = 1; stack = [start]; part = []
        while stack:
            i = stack.pop(); part.append(i); x = i % w
            for j in (i-w, i+w, i-1 if x else i, i+1 if x < w-1 else i):
                if 0 <= j < w*h and not seen[j] and a[j] >= 40: seen[j] = 1; stack.append(j)
        if max(part)//w < pivot-.62*PPU:
            for i in part: out[i % w, i//w] = (0, 0, 0, 0)
# proje.py gibi başka boyda çizilenler: {ad: {ppu, cz}}
SIZE = json.load(open(f"{SRC}/olcu.json")) if os.path.exists(f"{SRC}/olcu.json") else {}
items = []
for f in sorted(glob.glob(f"{SRC}/*.png")):
    name = os.path.basename(f)[:-4]
    if name.endswith("_g"): continue
    im = Image.open(f).convert("RGBA"); n = im.width; own = SIZE.get(name); pivot = n/2+.836*(own["cz"]*own["ppu"] if own else (.45 if n < 500 else .5)*PPU)
    if name.endswith("_y"): grounded(im, pivot)
    box = im.getchannel("A").point(lambda v: 255 if v > 6 else 0).getbbox(); box = (max(0, box[0]-3), max(0, box[1]-3), min(n, box[2]+3), min(n, box[3]+3))
    light = Image.new("RGB", im.size)
    if os.path.exists(f[:-4]+"_g.png"):
        g = Image.open(f[:-4]+"_g.png").convert("RGBA"); flat = Image.new("RGBA", g.size, (0, 0, 0, 255)); flat.alpha_composite(g); light = ImageChops.multiply(flat.convert("RGB"), Image.new("RGB", g.size, (150, 113, 70)))
        for x, y, d in lamps(name):
            px, py = n/2+PPU*(.8*x+.6*y), pivot+PPU*.5485*(.6*x-.8*y); spot = G.resize((d, d)); glow = Image.merge("RGB", [spot.point(lambda v, c=c: int(v*c)) for c in (1, .74, .42)])
            full = Image.new("RGB", im.size); full.paste(glow, (int(px-d/2), int(py-d/2))); light = ImageChops.add(light, full)
    items.append((name, im.crop(box), light.crop(box), n/2-box[0], box[3]-pivot))
items.sort(key=lambda t: -t[1].height)
x = y = row = 0; spots = []
for name, im, light, px, py in items:   # iki piksellik ızgara: ışıklar yarı boyda da tam otursun
    w, h = (im.width+5)//2*2, (im.height+5)//2*2
    if x+w > W: x, y, row = 0, y+row, 0
    spots.append((x, y)); x += w; row = max(row, h)
H = (y+row+15)//16*16; assert H <= 4096, H
sheet = Image.new("RGBA", (W, H)); lights = Image.new("RGB", (W, H)); table = []
for (name, im, light, px, py), (x, y) in zip(items, spots):
    sheet.paste(im, (x, y)); lights.paste(light, (x, y)); table.append(dict(**({"ppu": SIZE[name]["ppu"]} if name in SIZE else {}), name=name, x=x, y=H-y-im.height, w=im.width, h=im.height, px=round(px/im.width, 4), py=round(py/im.height, 4)))
sheet.save(f"{OUT}/city.png"); lights.resize((W//2, H//2), Image.BOX).save(f"{OUT}/city-lights.png"); json.dump({"ppu": PPU, "sprites": table}, open(f"{OUT}/city.json", "w"), separators=(",", ":")); print(len(table), "resim", W, y+row, "/", H)
