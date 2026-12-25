"""Blender çıktılarını ince koyu gölgeyle tek atlasa dizer.  Kullanım: python3 pack.py <png klasörü> <çıktı.png>
Sıra GameArt.cs içindeki Icon sırasıyla aynıdır."""
import os, sys
from PIL import Image, ImageChops, ImageEnhance, ImageFilter
if os.path.exists(f"{sys.argv[1]}/yon47.png"):   # uçağın 48 karesi: 8 sütun, önce düz, sonra sola ve sağa yatık
    sheet = Image.new("RGBA", (2048, 1536))
    for i in range(48): sheet.paste(Image.open(f"{sys.argv[1]}/yon{i:02}.png").convert("RGBA"), (i % 8*256, i//8*256))
    sheet.save(sys.argv[2]); print("uçak", sheet.size); sys.exit()
ORDER = "industry barracks factory airbase fort infantry tank plane money steel oil manpower war peace alliance capture crown hammer ship raid artillery airdefence warship shipyard truck towed kneel stand wreck tankback artilleryback airdefenceback kneelback standback warshipback shipback".split()
N, COLS, ROWS = 256, 8, 5
RIM = Image.new("L", (N, N)); RIM.putdata([int(255*min(1, max(0, (1-max(abs(x-127.5), abs(y-127.5))/127.5)/.22))) for y in range(N) for x in range(N)])
atlas = Image.open(sys.argv[2]).convert("RGBA") if os.path.exists(sys.argv[2]) else Image.new("RGBA", (N*COLS, N*ROWS))   # resmi olmayan simge eskisi gibi kalır
if atlas.height < N*ROWS: old, atlas = atlas, Image.new("RGBA", (N*COLS, N*ROWS)); atlas.paste(old, (0, 0))
for i, name in enumerate(ORDER):
    if not os.path.exists(f"{sys.argv[1]}/{name}.png"): continue
    im = Image.open(f"{sys.argv[1]}/{name}.png").convert("RGBA").resize((244, 244), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1.2, 70, 2))
    if name in ("infantry", "tank", "artillery", "airdefence", "kneel", "stand") or name.endswith("back") and "ship" not in name: im = Image.merge("RGBA", (*ImageEnhance.Brightness(im.convert("RGB")).enhance(1.28).split(), im.getchannel("A")))   # haritada küçükken seçilsin
    cell = Image.new("RGBA", (N, N)); cell.paste(im, (6, 6))
    a = cell.getchannel("A"); body = a.point(lambda v: 255 if v > 217 else 0)   # yer gölgesi kare kenarına varmadan söner
    soft = ImageChops.multiply(a.point(lambda v: max(0, int((v-20)*255/235))), RIM); cell.putalpha(Image.composite(a, soft, body))
    edge = body.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1.6))
    back = Image.new("RGBA", (N, N), (8, 10, 12, 0)); back.putalpha(edge)
    atlas.paste(Image.alpha_composite(back, cell), (i % COLS*N, i//COLS*N))
atlas.save(sys.argv[2]); print(len(ORDER), "simge", atlas.size)
