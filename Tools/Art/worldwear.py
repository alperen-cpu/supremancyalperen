"""live.json'a dünya haritasının ülkelerini ekler: kimin hangi üniformayı giydiği ve yeni oynanan yedi ülkenin renkleri.
Kullanım: python3 worldwear.py <live.json>   livepack.py'den sonra; ikinci kez çalıştırmak bir şey değiştirmez.
Yeni resim çizilmez: ülkenin rengi, aynı başlıklı bir üniformanın ölçülmüş renginden tonların oranıyla bulunur."""
import sys, os, json
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, "..", "MapBake")]
import uniform as U
from dunya import C
NEW = dict(   # uniform.py, OUTFITS gibi
 USA=("kask", 0, [(142, 134, 98), (92, 94, 62), (110, 90, 64), (172, 160, 124)], (118, 110, 78), (112, 88, 62), None, [(176, 158, 116), (160, 142, 104), (148, 130, 94)]),
 CHN=("kask", 0, [(82, 110, 68), (40, 60, 42), (108, 90, 60), (136, 146, 102)], (66, 82, 56), (44, 40, 36), None, [(80, 102, 58), (42, 54, 36), (132, 120, 78)]),
 IND=("bere", 0, [(116, 112, 70), (68, 74, 46), (118, 88, 58), (158, 144, 104)], (98, 96, 62), (58, 46, 36), (26, 58, 42), [(132, 120, 78), (86, 88, 54), (146, 126, 84)]),
 BRA=("bere", 0, [(94, 114, 60), (46, 66, 38), (112, 84, 52), (138, 142, 88)], (82, 94, 56), (52, 42, 34), (62, 96, 48), [(88, 106, 56), (44, 58, 34), (80, 96, 52)]),
 JPN=("kask", 0, [(94, 110, 64), (40, 52, 38), (118, 82, 54), (136, 134, 92)], (80, 90, 58), (46, 40, 34), None, [(84, 100, 60), (112, 80, 54), (76, 90, 54)]),
 AUS=("bere", 0, [(152, 142, 98), (98, 106, 68), (126, 92, 62), (186, 172, 128)], (130, 120, 84), (98, 74, 50), (152, 120, 76), [(122, 120, 78), (54, 58, 42), (134, 102, 68)]),
 ZAF=("kask", 0, [(144, 126, 82), (82, 94, 54), (112, 80, 52), (168, 150, 106)], (120, 106, 70), (82, 62, 44), None, [(152, 132, 90), (96, 100, 62), (142, 122, 82)]))
STEPPE = "KAZ KGZ MNG NAM BWA CHL ARG MEX ETH KEN ZWE BFA PRK".split(); DESERT = "MRT MLI NER TCD SDN ERI SOM AFG TKM UZB PAK".split()
light = lambda v: ((v/255+.055)/1.055)**2.4 if v/255 > .04045 else v/255/12.92
T1, T2, T3, T4, SOLID, FOOT, HEAD = 4, 6, 5, 7, 2, 1, 3   # tablodaki yerleri, livepack.py: table

d = json.load(open(sys.argv[1])); names = list(U.OUTFITS); d["wear"] = d["wear"][:len(names)]
for code, o in NEW.items():
    base = "FRA" if o[0] == "bere" else "Forest"; b = U.OUTFITS[base]; old = d["wear"][names.index(base)]
    def tint(row, pairs):
        row = list(row)
        for at, new, was in pairs:
            for k in range(3): row[at*3+k] = round(row[at*3+k]*light(new[k])/light(was[k]), 4)
        return row
    men = tint(old["soldier"], [*zip((T1, T2, T3, T4), o[2], b[2]), (SOLID, o[3], b[3]), (FOOT, o[4], b[4])]+([(HEAD, o[5], b[5])] if o[5] else []))
    car = tint(old["car"], zip((T1, T2, T3), o[6], b[6])); at = lambda i: men[i*3:i*3+3]
    for i, v in ((T4, at(SOLID)), (FOOT, at(T2)), (HEAD, [round((x+y)/2, 4) for x, y in zip(at(T1), at(T3))])): car[i*3:i*3+3] = v
    # Araçta düz boya, ilk tonla aynı oranda değişir.
    car[SOLID*3:SOLID*3+3] = [round(old["car"][SOLID*3+k]*car[T1*3+k]/max(1e-4, old["car"][T1*3+k]), 4) for k in range(3)]
    d["wear"].append(dict(name=code, men=U.SOLDIERS.index(o[0]), soldier=men, car=car))
names += NEW
wears = lambda c: c if c in names else "Steppe" if c in STEPPE else "Desert" if c in DESERT else U.outfit(c)
was = d["countries"][:62]; d["countries"] = [names.index(wears(c[0])) for c in C]; assert d["countries"][:62] == was
json.dump(d, open(sys.argv[1], "w"), separators=(",", ":")); print(len(d["wear"]), "üniforma", len(d["countries"]), "ülke")
