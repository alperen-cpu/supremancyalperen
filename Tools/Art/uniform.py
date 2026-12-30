"""Ülkelerin üniformaları: başlık, kamuflaj ve boya. live.py çizerken, livepack.py renkleri ölçerken kullanır.
Asker resimleri: kask ve bere griye çizilir, oyunda ülkenin rengine boyanır; geri kalanı kendi renginde çizilir."""
SOLDIERS = ["kask", "bere", "TUR", "RUS", "UKR", "DEU", "SAU"]   # live.json içindeki asker resimlerinin sırası
# kod: (başlık, kare, askerin dört tonu, yelek, bot, bere ya da maske, tankın üç tonu)
OUTFITS = dict(
 TUR=("bere", 1, [(96, 104, 68), (54, 62, 42), (104, 80, 56), (138, 130, 96)], (92, 88, 62), (52, 42, 34), (84, 16, 28), [(88, 96, 62), (52, 56, 40), (98, 76, 54)]),
 RUS=("kask", 1, [(66, 82, 52), (36, 46, 34), (86, 78, 54), (50, 62, 42)], (54, 62, 44), (38, 36, 34), (40, 44, 38), [(60, 74, 48), (56, 69, 45), (52, 64, 42)]),
 UKR=("kask", 1, [(138, 146, 104), (96, 108, 72), (168, 162, 124), (118, 124, 86)], (118, 116, 80), (118, 94, 64), None, [(118, 128, 84), (74, 86, 56), (150, 144, 104)]),
 DEU=("kask", 0, [(88, 104, 62), (44, 54, 40), (92, 62, 46), (30, 34, 30)], (76, 84, 58), (44, 40, 36), None, [(76, 92, 62), (38, 42, 38), (88, 62, 48)]),
 FRA=("bere", 0, [(104, 116, 72), (62, 74, 46), (124, 88, 58), (168, 150, 108)], (84, 92, 60), (56, 44, 34), (28, 38, 72), [(92, 106, 66), (44, 46, 40), (120, 84, 56)]),
 GBR=("bere", 0, [(142, 136, 96), (92, 100, 64), (100, 76, 52), (172, 160, 120)], (128, 116, 82), (96, 70, 48), (178, 152, 106), [(104, 108, 74), (40, 42, 38), (98, 102, 70)]),
 ITA=("bere", 0, [(112, 118, 84), (76, 84, 58), (92, 72, 52), (140, 134, 102)], (98, 100, 72), (62, 48, 38), (34, 74, 48), [(80, 92, 70), (74, 86, 66), (68, 78, 60)]),
 EGY=("kask", 0, [(196, 170, 124), (150, 116, 80), (214, 192, 150), (172, 144, 102)], (170, 144, 102), (142, 108, 72), None, [(192, 164, 116), (156, 124, 84), (182, 154, 108)]),
 DZA=("bere", 0, [(182, 158, 112), (106, 108, 68), (134, 98, 66), (204, 182, 138)], (142, 126, 86), (74, 56, 42), (44, 116, 66), [(172, 150, 106), (104, 106, 68), (164, 142, 100)]),
 SAU=("kefiye", 1, [(212, 194, 156), (178, 156, 118), (190, 172, 138), (226, 212, 180)], (188, 166, 126), (160, 128, 88), None, [(208, 186, 144), (200, 178, 136), (192, 170, 130)]),
 IRN=("kask", 0, [(150, 134, 94), (92, 82, 56), (124, 104, 72), (170, 154, 114)], (112, 100, 68), (52, 44, 36), None, [(156, 138, 96), (92, 86, 58), (118, 94, 64)]),
 Forest=("kask", 0, [(92, 104, 66), (54, 64, 42), (104, 84, 58), (130, 126, 94)], (88, 88, 62), (56, 46, 36), None, [(84, 94, 62), (50, 54, 40), (96, 78, 56)]),
 Steppe=("kask", 0, [(138, 132, 92), (90, 88, 58), (114, 92, 64), (160, 148, 110)], (116, 106, 74), (74, 58, 44), None, [(134, 128, 88), (84, 84, 56), (112, 92, 62)]),
 Desert=("kask", 0, [(200, 180, 138), (160, 134, 96), (218, 200, 164), (180, 156, 116)], (174, 150, 108), (146, 114, 78), None, [(194, 172, 128), (176, 152, 110), (164, 138, 98)]))
GREY = (105, 105, 105)
# Boya resminin köşeleri: renk kanalları 0 ya da 1; boyanmayan yer siyah.
T1, T2, T3, T4, SOLID, FOOT, HEADGEAR = (0, 0, 1), (0, 1, 1), (1, 0, 1), (1, 1, 1), (0, 1, 0), (1, 0, 0), (1, 1, 0)
VESTED, DARKC, LIGHTC = T4, FOOT, HEADGEAR   # araçlardaki askerlerin yeleği ve elbisesi
# Küçük ülkeler bölgesine göre giyinir; burada olmayan orman rengidir.
STEPPE = "ESP PRT GRC CYP SYR LBN ISR PSX GEO ARM AZE MAR".split(); DESERT = "IRQ JOR KWT QAT BHR ARE OMN YEM TUN LBY".split()
def outfit(code): return code if code in OUTFITS else "Steppe" if code in STEPPE else "Desert" if code in DESERT else "Forest"
def soldier(name): return name if name in SOLDIERS else OUTFITS[name][0]
