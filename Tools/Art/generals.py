"""Generallerin yüzlerini tek atlasa dizer.  Kullanım: python3 generals.py <png klasörü> <çıktı.png>
Sütunlar GeneralKind, satırlar Mood sırasıyla (GameArt.Face); en altta yaralı hali, üzgün yüzün grisi."""
import sys
from PIL import Image
KINDS, MOODS, W, H = "celik kaya simsek barut poyraz defne".split(), ("", "-mutlu", "-uzgun", "-kizgin"), 420, 504
sheet = Image.new("RGBA", (W*len(KINDS), H*(len(MOODS)+1)))
for x, kind in enumerate(KINDS):
    for y, mood in enumerate(MOODS):
        face = Image.open(f"{sys.argv[1]}/{kind}{mood}.png").convert("RGBA").resize((W, H), Image.LANCZOS)
        sheet.paste(face, (x*W, y*H))
        if mood == "-uzgun":
            grey = face.convert("RGB").convert("L", (.2126*.6, .7152*.6, .0722*.6, 0))
            sheet.paste(Image.merge("RGBA", (grey, grey, grey, face.getchannel("A"))), (x*W, len(MOODS)*H))
sheet.save(sys.argv[2], optimize=True)
print(len(KINDS)*len(MOODS), "yüz", sheet.size)
