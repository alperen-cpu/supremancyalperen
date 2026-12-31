"""Ülke bayraklarını sistemdeki Noto Color Emoji fontundan (SIL OFL) alır, dalgasını düzeltip tek bir atlasa dizer.
Kullanım: python3 flags.py <çıktı.png>   Sıra: Tools/MapBake/dunya.py içindeki ülke sırası; ilk 62'si provinces.py ile aynıdır."""
import sys, os
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "MapBake"))
from dunya import C
from PIL import Image, ImageDraw, ImageFont
ISO = dict(TUR="TR", RUS="RU", UKR="UA", DEU="DE", FRA="FR", GBR="GB", ITA="IT", ESP="ES", PRT="PT", IRL="IE", BEL="BE", NLD="NL", LUX="LU", CHE="CH", AUT="AT",
    DNK="DK", NOR="NO", SWE="SE", FIN="FI", EST="EE", LVA="LV", LTU="LT", POL="PL", CZE="CZ", SVK="SK", HUN="HU", ROU="RO", MDA="MD", BGR="BG", SRB="RS", KOS="XK",
    MNE="ME", BIH="BA", HRV="HR", SVN="SI", ALB="AL", MKD="MK", GRC="GR", CYP="CY", BLR="BY", EGY="EG", IRN="IR", SAU="SA", SYR="SY", IRQ="IQ", LBN="LB", ISR="IL",
    PSX="PS", JOR="JO", KWT="KW", QAT="QA", BHR="BH", ARE="AE", OMN="OM", YEM="YE", GEO="GE", ARM="AM", AZE="AZ", DZA="DZ", MAR="MA", TUN="TN", LBY="LY",
    USA="US", CHN="CN", IND="IN", BRA="BR", JPN="JP", AUS="AU", ZAF="ZA", CAN="CA", GRL="GL", MEX="MX", GTM="GT", CUB="CU", DOM="DO", COL="CO", VEN="VE", GUY="GY", ECU="EC", PER="PE", BOL="BO", PRY="PY", CHL="CL", ARG="AR",
    URY="UY", ISL="IS", KAZ="KZ", UZB="UZ", TKM="TM", KGZ="KG", AFG="AF", PAK="PK", NPL="NP", BGD="BD", LKA="LK", MMR="MM", THA="TH", KHM="KH", VNM="VN", MYS="MY", IDN="ID", PHL="PH", TWN="TW", PRK="KP", KOR="KR", MNG="MN",
    MRT="MR", MLI="ML", BFA="BF", NER="NE", TCD="TD", SDN="SD", SDS="SS", ETH="ET", ERI="ER", SOM="SO", KEN="KE", UGA="UG", TZA="TZ", SEN="SN", GIN="GN", CIV="CI", GHA="GH", NGA="NG", CMR="CM", CAF="CF", GAB="GA", COD="CD",
    AGO="AO", ZMB="ZM", MOZ="MZ", ZWE="ZW", BWA="BW", NAM="NA", MDG="MG", PNG="PG", NZL="NZ")
FONT = ImageFont.truetype("/usr/share/fonts/truetype/noto/NotoColorEmoji.ttf", 109, layout_engine=ImageFont.Layout.RAQM)
W, H, COLS, ROWS = 128, 96, 8, 18
TRIM, EDGE = 3, 2   # fontun kendi gölgeli kenarı atılır, yerine ince düz kenar gelir

def glyph(iso):
    im = Image.new("RGBA", (400, 200))
    ImageDraw.Draw(im).text((20, 20), "".join(chr(0x1F1E6+ord(k)-65) for k in iso), font=FONT, embedded_color=True)
    return im.crop(im.getbbox())

def flatten(im):
    """Her sütunun üst ve alt kenarını (yumuşatarak) bulup sütunu düz bir dikdörtgene gerer."""
    alpha = im.getchannel("A").load(); xs = range(TRIM, im.width-TRIM); top, bottom = [], []
    for x in xs:
        ys = [y for y in range(im.height) if alpha[x, y] > 127]; a, b = ys[0], ys[-1]
        top.append(a-(alpha[x, a-1]/255 if a else 0)); bottom.append(b+1+(alpha[x, b+1]/255 if b+1 < im.height else 0))
    def smooth(v, r=5):   # yerel doğru uydurur, uçlarda kaymaz
        out = []
        for i in range(len(v)):
            k = range(max(0, i-r), min(len(v), i+r+1)); mx = sum(k)/len(k); my = sum(v[j] for j in k)/len(k)
            out.append(my+(i-mx)*sum((j-mx)*(v[j]-my) for j in k)/sum((j-mx)**2 for j in k))
        return out
    top, bottom = smooth(top), smooth(bottom); height = round(sum(bottom)/len(bottom)-sum(top)/len(top))-2*TRIM
    rgb = im.convert("RGB"); out = Image.new("RGB", (len(xs), height*4))
    for i, x in enumerate(xs):
        out.paste(rgb.resize((1, height*4), Image.BICUBIC, (x, max(0, top[i]+TRIM), x+1, min(im.height, bottom[i]-TRIM))), (i, 0))
    return out.resize((len(xs), height), Image.BOX)

atlas = Image.new("RGBA", (W*COLS, H*ROWS))
for i, c in enumerate(C):
    g = glyph(ISO[c[0]])
    if g.width > 160: print("bayrak yok:", c[1])
    f = flatten(g) if c[0] != "NPL" else g   # dikdörtgen olmayan tek bayrak
    k = min((W-8)/f.width, (H-8)/f.height); f = f.resize((round(f.width*k), round(f.height*k)), Image.LANCZOS)
    box = Image.new("RGBA", (f.width+2*EDGE, f.height+2*EDGE), (20, 22, 24, 255 if c[0] != "NPL" else 0)); box.paste(f, (EDGE, EDGE))
    atlas.paste(box, ((i % COLS)*W+(W-box.width)//2, (i//COLS)*H+(H-box.height)//2))
atlas.save(sys.argv[1]); print(len(C), "bayrak", atlas.size)
