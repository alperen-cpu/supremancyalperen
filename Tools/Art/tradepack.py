"""trade.py'nin karelerini tek resme dizer: 256'lık hücreler, 16 yön (0 sağ, saat yönünün tersine) önce TIR, sonra gemi.
Kullanım: python3 tradepack.py <kare klasörü>... <çıktı.png>"""
import glob, sys
from PIL import Image, ImageEnhance, ImageFilter
CELL, OUT = 256, Image.new("RGBA", (2048, 1024))
for row, kind in enumerate(("konteyner", "gemi")):
    files = sorted(f for d in sys.argv[1:-1] for f in glob.glob(f"{d}/{kind}_*.png")); assert len(files) == 16, (kind, len(files))
    ims = [Image.open(f).convert("RGBA") for f in files]; half = ims[0].width/2
    # Hepsi aynı ölçekte: en uzun kare hücreyi doldurur.
    r = max(max(half-b[0], half-b[1], b[2]-half, b[3]-half) for b in (i.getchannel("A").point(lambda v: 255 if v > 60 else 0).getbbox() for i in ims))+4
    for k, im in enumerate(ims):
        im = im.crop((round(half-r), round(half-r), round(half+r), round(half+r))).resize((CELL-4, CELL-4), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1, 60, 2))
        a = im.getchannel("A"); im = ImageEnhance.Brightness(im.convert("RGB")).enhance(1.12); im.putalpha(a)
        OUT.paste(im, (k % 8*CELL+2, (row*2+k//8)*CELL+2))
OUT.save(sys.argv[-1])
