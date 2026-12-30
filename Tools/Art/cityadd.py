"""Var olan şehir atlasına yeni resim ekler ya da eskisinin yerine koyar; ötekilere dokunmaz.
Kullanım: python3 cityadd.py <yalnız yeni png'lerin klasörü> <Art klasörü>"""
import json, os, subprocess, sys, tempfile
from PIL import Image
SRC, ART = sys.argv[1:3]
with tempfile.TemporaryDirectory() as T:
    subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "citypack.py"), SRC, T], check=True)
    def load(d): return json.load(open(f"{d}/city.json")), Image.open(f"{d}/city.png").convert("RGBA"), Image.open(f"{d}/city-lights.png").convert("RGB")
    (old, sheet, lights), (new, more, glow) = load(ART), load(T)
names = {s["name"] for s in new["sprites"]}; W, H = sheet.size
cut = min((H-s["y"]-s["h"] for s in old["sprites"] if s["name"] in names), default=None)   # daha önce eklendiyse o satırdan başlanır
keep = [s for s in old["sprites"] if s["name"] not in names]
if cut is None: cut = H
assert all(H-s["y"] <= cut for s in keep), "eklenenlerin altında başka resim var"
full = cut+more.height; assert full <= 4096, full
a = Image.new("RGBA", (W, full)); a.paste(sheet.crop((0, 0, W, cut))); a.paste(more, (0, cut))
b = Image.new("RGB", (W//2, full//2)); b.paste(lights.crop((0, 0, W//2, cut//2))); b.paste(glow, (0, cut//2))
for s in keep: s["y"] += full-H
a.save(f"{ART}/city.png"); b.save(f"{ART}/city-lights.png"); json.dump({"ppu": old["ppu"], "sprites": keep+new["sprites"]}, open(f"{ART}/city.json", "w"), separators=(",", ":")); print(len(keep), "+", len(names), "resim", W, full)
