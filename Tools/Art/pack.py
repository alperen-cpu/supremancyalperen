"""Blender çıktılarını ince koyu gölgeyle tek atlasa dizer.  Kullanım: python3 pack.py <png klasörü> <çıktı.png>
Sıra GameArt.cs içindeki Icon sırasıyla aynıdır."""
import sys
from PIL import Image, ImageFilter
ORDER = "industry barracks factory airbase fort infantry tank plane money steel oil manpower war peace alliance capture crown hammer ship raid".split()
N, COLS, ROWS = 256, 8, 4
atlas = Image.new("RGBA", (N*COLS, N*ROWS))
for i, name in enumerate(ORDER):
    im = Image.open(f"{sys.argv[1]}/{name}.png").convert("RGBA").resize((244, 244), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1.2, 70, 2))
    cell = Image.new("RGBA", (N, N)); cell.paste(im, (6, 6))
    edge = cell.getchannel("A").filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1.6))
    back = Image.new("RGBA", (N, N), (8, 10, 12, 0)); back.putalpha(edge)
    atlas.paste(Image.alpha_composite(back, cell), (i % COLS*N, i//COLS*N))
atlas.save(sys.argv[2]); print(len(ORDER), "simge", atlas.size)
