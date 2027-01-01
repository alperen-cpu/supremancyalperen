# Dünya Savaşı

![Ana menü](Docs/menu.jpg)

Gerçek zamanlı, uzun soluklu bir strateji oyunu. Ülkeni seç, şehirlerini kur, ordularını haritada yürüt, komşularınla savaş ya da barış yap. Avrupa ve Ortadoğu ya da bütün dünya, bugünün silahlarıyla.

Unity ile yapılan bir hobi projesi. Önce iPhone ve iPad, sonra Android. Geliştirme sürüyor.

| Harita | Emir | Gece |
|:---:|:---:|:---:|
| ![Şehir tabelaları ve ordular](Docs/harita.jpg) | ![Emir kartı: yol, sonuç ve süre](Docs/emir.jpg) | ![Işıkları yanan şehirler](Docs/gece.jpg) |

## Oyunda neler var

- **11 oynanabilir ülke, 209 eyalet:** Türkiye, Rusya, Ukrayna, Almanya, Fransa, İngiltere, İtalya, Mısır, İran, Suudi Arabistan ve Cezayir.
- **Gerçek arazi:** dağlar, ormanlar, çöller, derinliğe göre renklenen deniz, gece ve gündüz.
- **Kara, hava, deniz:** piyade, tank, top, hava savunması, uçak ve savaş gemisi.
- **Ekonomi:** para, çelik, petrol ve insan gücü; altı çeşit bina.
- **Araştırma ağacı:** kara, hava, deniz ve ekonomi dalları.
- **Generaller:** orduya sürükleyip atadığın, gücü farklı komutanlar.
- **Tek başına ya da arkadaşlarla:** botlara karşı oyna, oda kurup arkadaşını çağır ya da açık bir lobiye gir.

| | |
|:---:|:---:|
| ![Şehir ekranı](Docs/sehir.jpg)<br>Şehrini kur | ![Şehirlerim listesi](Docs/sehirlerim.jpg)<br>Bütün şehirlerin tek listede |
| ![Araştırma ağacı](Docs/arastirma.jpg)<br>Ordunu geliştir | ![Savaş](Docs/savas.jpg)<br>Savaşı yakından izle |

## Projeyi açmak

1. [Git LFS](https://git-lfs.com) kur; resimler ve sesler onunla iner.
2. Depoyu klonla ve Unity **6000.6.10f1** ile aç.
3. `Assets/Scenes/Harita.unity` sahnesini açıp oynat.

| Klasör | İçinde ne var |
|---|---|
| `Assets/Game/Rules` | Oyunun kuralları. Unity'den bağımsız C#; oyun ve sunucu aynı kodu kullanır |
| `Assets/Game/Scripts` | Harita, ekranlar ve ses |
| `Assets/Game/Tests` | Kural testleri (Unity Test Runner, EditMode) |
| `Server` | Çok oyunculu maçların sunucusu (.NET 8) |
| `Tools` | Haritayı, resimleri ve sesleri üreten betikler |

## Kaynaklar

- Harita verisi ve kabartma: [Natural Earth](https://www.naturalearthdata.com) (kamu malı)
- Menü fotoğrafları: [Wikimedia Commons](https://commons.wikimedia.org)'taki kamu malı ABD ordusu fotoğrafları. Kullanılmaları, ABD Savunma Bakanlığı'nın oyunu desteklediği anlamına gelmez.
- General yüzleri: [MakeHuman](https://static.makehumancommunity.org) topluluğunun modelleriyle çizildi (CC0)
- Bayraklar: [Noto Color Emoji](https://github.com/googlefonts/noto-emoji) (SIL Open Font License)
- Yazı tipi: [Lato](https://www.latofonts.com) (SIL Open Font License)

Oyundaki olaylar kurgudur.
