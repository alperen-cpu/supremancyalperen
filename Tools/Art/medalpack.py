"""medal.py'nin resimlerini oyuna hazırlar.
Kullanım: python3 medalpack.py <resim klasörü>   (Assets/Game/Art altına yazar)"""
import os, sys
from PIL import Image, ImageDraw
IN = sys.argv[1]; ART = os.path.dirname(os.path.abspath(__file__))+"/../../Assets/Game/Art"
NAMES = dict(zip(("sanayi", "baris", "ticaret", "uzay", "kale", "fatih", "deniz", "hava"), ("Industry", "Peace", "Trade", "Space", "Fort", "Conquest", "Sea", "Air")))
METALS = dict(bronz="Bronze", gumus="Silver", altin="Gold"); DARK = (22, 4, 7)   # VelvetPage.Dark

for i, s in enumerate(("yok", "bronz", "gumus", "altin")):
    Image.open(f"{IN}/vitrin-{s}.png").convert("RGB").save(f"{ART}/medals-{i}.jpg", quality=92, subsampling=0)

# Kadife kenarlarda sayfanın rengine karışır.
W, H = 900, 1200; smooth = lambda t: (lambda k: k*k*(3-2*k))(max(0, min(1, t)))
def fade(side):   # kanatlar kenara kadar uzanır
    m = Image.new("L", (W, H)); m.putdata([round(255*smooth(min(x, W-1-x)/side)*smooth(min(y, H-1-y)/200)) for y in range(H) for x in range(W)]); return m
narrow, wide = fade(60), fade(260)
os.makedirs(f"{ART}/Resources/Madalya", exist_ok=True)
for n, name in NAMES.items():
    for m, metal in METALS.items():
        im = Image.open(f"{IN}/{n}-{m}.png").convert("RGB")
        Image.composite(im, Image.new("RGB", im.size, DARK), narrow if n == "hava" else wide).save(f"{ART}/Resources/Madalya/{name}-{metal}.jpg", quality=90, subsampling=0)

out = Image.new("RGBA", (768, 256))
for i in range(3):
    im = Image.open(f"{IN}/r{i+1}.png").convert("RGBA"); im = im.crop(im.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox())
    k = 248/max(im.size); im = im.resize((round(im.width*k), round(im.height*k)), Image.LANCZOS)
    out.paste(im, (i*256+(256-im.width)//2, (256-im.height)//2))
out.save(f"{ART}/ranks.png")
