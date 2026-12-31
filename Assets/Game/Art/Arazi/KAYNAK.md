# Arazi resimleri

`Tools/MapBake/arazi.py` üretir. `arazi.png` ve `ortu.png`: Natural Earth, "Natural Earth II with Shaded Relief" 1:50m (NE2_50M_SR), kamu malı, https://www.naturalearthdata.com — 2026-12-27'de indirildi, haritanın izdüşümüne çevrildi ve yeniden boyandı.
`doku.png`, `tarla.png`, `iz.png` hesapla çizildi, kaynakları yok.

- `arazi.png`: renk; saydamlık kanalında yamaçların gölgesi. x -33..45, y -48..30
- `ortu.png`: kırmızı orman, yeşil şehre yakınlık (tarla), mavi kum
- `doku.png`: 4 birimde döşenir; kırmızı pütür, yeşil sırt, mavi ağaç, saydamlık iri leke
- `tarla.png`: 4 birimde döşenir
- `iz.png`: savaşın yaktığı toprak
- `deniz.png`: kıyıya uzaklık, `arazi.png` ile aynı kare; `dalga.png`: döşenen dalga. İkisini `Tools/MapBake/deniz.py` haritadan ve hesapla çizer, kaynakları yok.
- `arazi-3.png`, `ortu-3.png`, `deniz-3.png`: aynı resimlerin bütün dünya için olanı (`dunya` seçeneği, Patterson izdüşümü, `Tools/MapBake/dunya.py`). Aynı kaynaktan, 2026-12-31'de indirildi. x -73..73, y -27..46; Grönland'ın buzulu kaynakta yoktur, hesapla çizildi.
