"""Dünya haritasının ülkeleri (MatchMaps.World). Biçim provinces.py gibi; bake.py, sea.py, arazi.py ve deniz.py "dunya" ile çağrılınca bunu okur.
İlk 62 ülke Avrupa haritasındakilerle aynı sıradadır: bir ülkenin numarası, bayrağı ve üniforması bütün haritalarda aynıdır.
Eyaleti olmayanlar burada komşularıyla birleşmiştir. Etiketin yeri ve boyu 0 ise ülkenin şeklinden bulunur."""
import math
# Gelir katı (botlu maçlarla ölçüldü)
INCOME = {"TUR": 1.08, "RUS": 1.295, "DEU": 0.92, "FRA": 0.925, "GBR": 1.05, "EGY": 1.105, "IRN": 1.015, "USA": 1.095, "CHN": 1.39, "IND": 1.18, "BRA": 1.025, "JPN": 1.02, "AUS": 1.23, "ZAF": 1.08}
# Kolay botlar yavaştır, maçı çoğu kez süre bitirir ve en çok eyaleti olan kazanır. Bu yüzden Kolay'da gelirler ayrıdır,
# rakipsiz köşelerdeki (Amerika, Güney Afrika) tarafsız eyaletlerde de fazladan piyade durur; dar yerdekilerin çevresinde az.
EASY = {"TUR": 1.08, "RUS": 1.2, "DEU": 1.15, "FRA": 1.2, "GBR": 1.6, "EGY": 1.25, "IRN": 0.97, "USA": 0.82, "CHN": 1.4, "IND": 1.12, "BRA": 0.97, "JPN": 1.65, "AUS": 1.3, "ZAF": 1.08}
GUARD = {c: n for n, codes in {8: "COL VEN GUY ECU PER BOL PRY CHL ARG URY", 10: "CAN GRL MEX GTM CUB DOM", 3: "AGO ZMB MOZ ZWE BWA NAM MDG COD TZA",
                               -1: "KOR PRK TWN PHL IDN MYS IRL NOR SWE DNK BEL ISL ESP PRT"}.items() for c in codes.split()}
C = [
("TUR","Türkiye","#C2453B",1,0,0,0,[("Ankara",32.9,39.9,33,39.5),("İstanbul",28.8,41.1,28.5,40.9),("İzmir",27.1,38.4,28,38.5),("Antalya",30.7,36.9,31,37.4),("Adana",35.3,37,36.3,37.4),("Samsun",36.3,41.3,36,40.9),("Erzurum",41.3,39.9,41.3,39.2)]),
("RUS","Rusya","#56875F",1,92,64.5,0,[("Moskova",37.6,55.8),("St. Petersburg",30.3,59.9,34,62),("Rostov",39.7,47.2,43,47),("Kazan",49.1,55.8,50,57),("Yekaterinburg",60.6,56.8,64,59),("Novosibirsk",82.9,55,80,55.5),("Krasnoyarsk",92.9,56,95,64),("İrkutsk",104.3,52.3,109,54),("Yakutsk",129.7,62,128,66),("Vladivostok",132,43.3,135,49),("Magadan",150.8,59.6,162,64)]),
("UKR","Ukrayna","#C6A545",0,0,0,0,[("Kiev",30.5,50.5,30,50),("Odesa",30.7,46.5,34,47)]),
("DEU","Almanya","#A9743F",1,0,0,0,[("Berlin",13.4,52.5,13,52),("Hamburg",10,53.5,9.8,53.6),("Köln",7,50.9,7.8,50.9),("Münih",11.6,48.1,10.8,48.8)]),
("FRA","Fransa","#4E86C6",1,0,0,0,[("Paris",2.4,48.9,3,49),("Marsilya",5.4,43.4,5.2,44.8),("Bordo",-0.6,44.8,0.5,44.6),("Nantes",-1.5,47.2,-1.5,47.7)]),
("GBR","İngiltere","#8C5AA0",1,0,0,0,[("Londra",-0.1,51.5,-1,51.5),("Manchester",-2.2,53.5,-2.2,54),("Edinburgh",-3.2,56,-4,57)]),
("ITA","İtalya","#46917F",0,0,0,0,[("Roma",12.5,41.9,14,40.5),("Milano",9.2,45.5,9.5,45.2)]),
("ESP","İspanya","#A89A7C",0,0,0,0,[("Madrid",-3.7,40.4,-4.5,40),("Barselona",2.2,41.4,0,41)]),
("PRT","Portekiz","#9C8F78",0,0,0,0,[("Lizbon",-9.1,38.7)]),
("IRL","İrlanda","#9FA07F",0,0,0,0,[("Dublin",-6.3,53.3)]),
("BEL","Benelüks","#A6977F",0,0,0,0,[("Brüksel",4.4,50.9)]),
("NLD","Hollanda","#9B9A80",0,5.5,52.3,0,[]),
("LUX","Lüksemburg","#A3987E",0,6.1,49.7,0,[]),
("CHE","İsviçre","#A19782",0,8.2,46.8,0,[]),
("AUT","Alp Ülkeleri","#AA9F86",0,0,0,0,[("Viyana",16.4,48.2)]),
("DNK","Danimarka","#9D9A84",0,0,0,0,[("Kopenhag",12.5,55.7)]),
("NOR","Norveç","#98A08A",0,0,0,0,[("Oslo",10.8,59.9,9,60.5),("Tromsø",19,69.6,18,68)]),
("SWE","İsveç","#A4A58C",0,0,0,0,[("Stockholm",18,59.3,15.5,59),("Luleå",22.1,65.6,18,65)]),
("FIN","Finlandiya","#9A9F87",0,0,0,0,[("Helsinki",24.9,60.2)]),
("EST","Estonya","#A39C85",0,25.6,58.8,0,[]),
("LVA","Baltık","#9C957D",0,0,0,0,[("Riga",24.1,57)]),
("LTU","Litvanya","#A8A088",0,23.9,55.4,0,[]),
("POL","Polonya","#AB9880",0,0,0,0,[("Varşova",21,52.2)]),
("CZE","Çekya","#9E9883",0,15.3,49.8,0,[]),
("SVK","Slovakya","#A69D86",0,19.5,48.75,0,[]),
("HUN","Orta Avrupa","#A2927A",0,0,0,0,[("Budapeşte",19,47.5)]),
("ROU","Romanya","#A89D80",0,0,0,0,[("Bükreş",26.1,44.4)]),
("MDA","Moldova","#9A937D",0,28.6,47.2,0,[]),
("BGR","Bulgaristan","#A5A083",0,0,0,0,[("Sofya",23.3,42.7)]),
("SRB","Balkanlar","#9F947C",0,0,0,0,[("Belgrad",20.5,44.8)]),
("KOS","Kosova","#A79F8A",0,20.9,42.6,0,[]),
("MNE","Karadağ","#A09A84",0,19.3,42.8,0,[]),
("BIH","Bosna Hersek","#AA9C82",0,17.8,44.3,0,[]),
("HRV","Hırvatistan","#9B9781",0,16.3,45.5,0,[]),
("SVN","Slovenya","#A59B81",0,14.8,46.1,0,[]),
("ALB","Arnavutluk","#9D937B",0,20.0,41.1,0,[]),
("MKD","K. Makedonya","#A9A189",0,21.7,41.55,0,[]),
("GRC","Yunanistan","#8F9A8C",0,0,0,0,[("Atina",23.7,38)]),
("CYP","Kıbrıs","#A39B84",0,0,0,0,[("Lefkoşa",33.4,35.2)]),
("BLR","Belarus","#A0A084",0,0,0,0,[("Minsk",27.6,53.9)]),
("EGY","Mısır","#C9B45A",1,29,27.2,0,[("Kahire",31.2,30,31,30.5),("Matruh",27.2,31.2,27.5,30),("Hurgada",33.7,27.2,33.5,28),("Asvan",32.9,24.1,31.5,25)]),
("IRN","İran","#3F9C93",1,54,32.6,0,[("Tahran",51.4,35.7,51,35.5),("Tebriz",46.3,38,47,36.7),("Şiraz",52.5,29.6,51.5,30.5),("Kirman",57.1,30.3,57,29.5),("Meşhed",59.6,36.3,58.5,34.5)]),
("SAU","Suudi Arabistan","#2F7D5B",0,46.5,22,0,[("Riyad",46.7,24.7,46,24),("Cidde",39.2,21.5,40,22.5),("Demmam",50,26.4,50,23)]),
("SYR","Suriye","#A2977C",0,0,0,0,[("Şam",36.3,33.5)]),
("IRQ","Irak","#A99C81",0,0,0,0,[("Bağdat",44.4,33.3)]),
("LBN","Lübnan","#9B967F",0,35.9,33.9,0,[]),
("ISR","İsrail","#A7A18A",0,34.8,30.8,0,[]),
("PSX","Filistin","#98937C",0,35.25,31.9,0,[]),
("JOR","Doğu Akdeniz","#A09A80",0,0,0,0,[("Amman",35.9,31.9)]),
("KWT","Kuveyt","#9D957E",0,47.6,29.3,0,[]),
("QAT","Katar","#A69F87",0,51.2,25.3,0,[]),
("BHR","Bahreyn","#9A9580",0,50.55,26.05,0,[]),
("ARE","Körfez","#A39A82",0,0,0,0,[("Abu Dabi",54.4,24.4)]),
("OMN","Umman","#9F9C82",0,0,0,0,[("Maskat",58.4,23.6)]),
("YEM","Yemen","#A5977D",0,0,0,0,[("Sana",44.2,15.4)]),
("GEO","Kafkasya","#9E9A82",0,0,0,0,[("Tiflis",44.8,41.7,43.5,41.8),("Bakü",49.9,40.4,48,40.2)]),
("ARM","Ermenistan","#A79C84",0,44.9,40.3,0,[]),
("AZE","Azerbaycan","#9C987E",0,47.9,40.4,0,[]),
("DZA","Cezayir","#8A9A3C",0,2.5,30.5,0,[("Cezayir",3,36.7,3,35),("Tamanrasset",5.5,22.8,3,27)]),
("MAR","Fas","#A3957A",0,0,0,0,[("Rabat",-6.8,34)]),
("TUN","Tunus","#A69C80",0,0,0,0,[("Tunus",10.2,36.8)]),
("LBY","Libya","#9D9779",0,0,0,0,[("Trablus",13.2,32.9,13,29.5),("Bingazi",20.1,32.1,21.5,28.5)]),
("USA","ABD","#4B6FA8",1,-99,39.5,0,[("Vaşington",-77,38.9,-78,38.5),("New York",-74,40.8,-73.5,43),("Atlanta",-84.4,33.7,-84,32),("Chicago",-87.7,41.8,-87.5,41.5),("Houston",-95.4,29.8,-96,32),("Denver",-105,39.7,-107,40),("Los Angeles",-118,34.1,-115,36.5),("Seattle",-122.3,47.6,-118,45.5),("Minneapolis",-93.3,45,-97,45),("Anchorage",-150,61.2,-152,64)]),
("CHN","Çin","#C79A3E",1,104,36.8,0,[("Pekin",116.4,39.9,114,39),("Şanghay",121,31.2,118.5,31),("Kanton",113.3,23.2,113,24.5),("Vuhan",114.3,30.6,112.5,31.5),("Çengdu",104,30.7,104.5,30),("Şenyang",123.4,41.8,126,44.5),("Şian",108.9,34.3,106.5,36.5),("Kunming",102.7,25,103.5,25.5),("Urumçi",87.6,43.8,85,41.5),("Lhasa",91.1,29.7,90,33)]),
("IND","Hindistan","#D07F3A",1,79,22.3,0,[("Yeni Delhi",77.2,28.6,77,29),("Mumbai",72.9,19.1,74.5,20),("Kalküta",88.4,22.6,86,23.5),("Bangalor",77.6,13,77,12.5),("Haydarabad",78.5,17.4,79.5,18),("Ahmedabad",72.6,23,72.5,25),("Guvahati",91.7,26.2,93,26)]),
("BRA","Brezilya","#4FA05A",1,-53,-9.5,0,[("Brasilia",-47.9,-15.8,-48,-16),("São Paulo",-46.6,-23.5,-48.5,-22.5),("Rio",-43.2,-22.9,-43,-20.5),("Porto Alegre",-51.2,-30,-52,-28.5),("Salvador",-38.5,-13,-40,-12),("Fortaleza",-38.5,-3.8,-39,-6),("Belem",-48.5,-1.5,-50,-4),("Manaus",-60,-3.1,-63,-5),("Cuiaba",-56,-15.6,-56,-14)]),
("JPN","Japonya","#B85C7E",1,138,37.6,0,[("Tokyo",139.7,35.7,139.5,36.5),("Osaka",135.5,34.7,135.5,34.8),("Fukuoka",130.4,33.6,131,33),("Sapporo",141.4,43.1,142,42.5)]),
("AUS","Avustralya","#8A78C4",1,134,-25,0,[("Kanberra",149.1,-35.3,147,-32),("Melbourne",145,-37.8,145,-38.5),("Brisbane",153,-27.5,144,-22),("Adelaide",138.6,-34.9,135,-30),("Perth",115.9,-32,122,-25.5),("Darwin",130.9,-12.5,133,-19)]),
("ZAF","Güney Afrika","#6E9A3C",1,24,-30.5,0,[("Pretoria",28.2,-25.7,27.5,-25.5),("Cape Town",18.4,-33.9,20,-33),("Durban",31,-29.9,29.5,-30.5),("Kimberley",24.8,-28.7,22,-29)]),
("CAN","Kanada","#9A9F87",0,-105,58,0,[("Ottava",-75.7,45.4,-86,50),("Quebec",-71.2,46.8,-72,53),("Halifax",-63.6,44.7,-62,48),("Winnipeg",-97.1,49.9,-98,55),("Edmonton",-113.5,53.5,-111,55),("Vancouver",-123.1,49.3,-125,54),("Yellowknife",-114.4,62.5,-120,65),("İqaluit",-68.5,63.7,-87,69)]),
("GRL","Grönland","#A2927A",0,-42,72.5,0,[("Nuuk",-51.7,64.2)]),
("MEX","Meksika","#A5A083",0,-102.5,24,0,[("Meksiko",-99.1,19.4,-98,18.5),("Monterrey",-100.3,25.7,-100.5,25.5),("Guadalajara",-103.3,20.7,-104,21),("Hermosillo",-111,29.1,-111,28),("Merida",-89.6,21,-90,19)]),
("GTM","Orta Amerika","#A89A7C",0,0,0,0,[("Guatemala",-90.5,14.6,-90,15),("Managua",-86.3,12.1,-85,13),("Panama",-79.5,9,-81,9)]),
("CUB","Küba","#9C8F78",0,0,0,0,[("Havana",-82.4,23.1)]),
("DOM","Hispanyola","#9FA07F",0,0,0,0,[("Santo Domingo",-69.9,18.5)]),
("COL","Kolombiya","#A6977F",0,0,0,0,[("Bogota",-74.1,4.7,-73,3),("Medellin",-75.6,6.3,-75,8.5)]),
("VEN","Venezuela","#9B9A80",0,0,0,0,[("Karakas",-66.9,10.5,-68.5,9.5),("Ciudad Bolivar",-63.5,8.1,-64.5,6)]),
("GUY","Guyanalar","#A3987E",0,0,0,0,[("Georgetown",-58.2,6.8)]),
("ECU","Ekvador","#A19782",0,0,0,0,[("Kito",-78.5,-0.2)]),
("PER","Peru","#AA9F86",0,0,0,0,[("Lima",-77,-12,-76,-11),("İkitos",-73.3,-3.8,-75,-5),("Arekipa",-71.5,-16.4,-71.5,-15.5)]),
("BOL","Bolivya","#98A08A",0,0,0,0,[("La Paz",-68.1,-16.5,-67,-17),("Santa Cruz",-63.2,-17.8,-62.5,-17)]),
("PRY","Paraguay","#9A9F87",0,0,0,0,[("Asuncion",-57.6,-25.3)]),
("CHL","Şili","#A2927A",0,0,0,0,[("Santiago",-70.7,-33.4,-71,-35),("Antofagasta",-70.4,-23.6,-69.5,-23),("Punta Arenas",-70.9,-53.2,-73,-49)]),
("ARG","Arjantin","#A5A083",0,-65.5,-36.8,0,[("Buenos Aires",-58.4,-34.6,-61,-36),("Kordoba",-64.2,-31.4,-65,-32),("Salta",-65.4,-24.8,-63,-26),("Komodoro",-67.5,-45.9,-69,-45)]),
("URY","Uruguay","#A89A7C",0,0,0,0,[("Montevideo",-56.2,-34.9)]),
("ISL","İzlanda","#9C8F78",0,0,0,0,[("Reykjavik",-21.9,64.1)]),
("KAZ","Kazakistan","#9FA07F",0,66.5,48.6,0,[("Astana",71.4,51.2,70,51.5),("Almatı",76.9,43.3,74,45),("Atırau",51.9,47.1,54.5,48)]),
("UZB","Özbekistan","#A6977F",0,0,0,0,[("Taşkent",69.3,41.3)]),
("TKM","Türkmenistan","#9B9A80",0,0,0,0,[("Aşkabat",58.4,38)]),
("KGZ","Kırgızistan ve Tacikistan","#A3987E",0,0,0,0,[("Bişkek",74.6,42.9)]),
("AFG","Afganistan","#A19782",0,0,0,0,[("Kabil",69.2,34.5)]),
("PAK","Pakistan","#AA9F86",0,0,0,0,[("İslamabad",73,33.7,72.5,33),("Karaçi",67,24.9,68.5,26),("Kuetta",67,30.2,65,28.5)]),
("NPL","Nepal ve Bhutan","#98A08A",0,0,0,0,[("Katmandu",85.3,27.7)]),
("BGD","Bangladeş","#9A9F87",0,0,0,0,[("Dakka",90.4,23.8)]),
("LKA","Sri Lanka","#A2927A",0,0,0,0,[("Kolombo",79.9,6.9)]),
("MMR","Myanmar","#A5A083",0,0,0,0,[("Yangon",96.2,16.8,96,18),("Mandalay",96.1,22,96.5,23)]),
("THA","Tayland","#A89A7C",0,0,0,0,[("Bangkok",100.5,13.8)]),
("KHM","Kamboçya ve Laos","#9C8F78",0,0,0,0,[("Phnom Penh",104.9,11.6)]),
("VNM","Vietnam","#9FA07F",0,0,0,0,[("Hanoy",105.8,21,105.5,21),("Ho Chi Minh",106.7,10.8,107,12)]),
("MYS","Malezya","#A6977F",0,0,0,0,[("Kuala Lumpur",101.7,3.1,102,4),("Kuçing",110.3,1.6,114,3.5)]),
("IDN","Endonezya","#9B9A80",0,0,0,0,[("Cakarta",106.8,-6.2,111,-7.5),("Medan",98.7,3.6,101,0),("Balikpapan",116.8,-1.3,114,0),("Makassar",119.4,-5.1,122,-3),("Jayapura",140.7,-2.5,135,-3.5)]),
("PHL","Filipinler","#A3987E",0,0,0,0,[("Manila",121,14.6,121.5,15),("Davao",125.6,7.1,124.5,8.5)]),
("TWN","Tayvan","#A19782",0,0,0,0,[("Taypey",121.5,25)]),
("PRK","Kuzey Kore","#AA9F86",0,0,0,0,[("Pyongyang",125.7,39)]),
("KOR","Güney Kore","#98A08A",0,0,0,0,[("Seul",127,37.5)]),
("MNG","Moğolistan","#9A9F87",0,0,0,0,[("Ulan Batur",106.9,47.9,107,47),("Hovd",91.6,48,95,47.5)]),
("MRT","Moritanya","#A2927A",0,0,0,0,[("Nuakşot",-16,18.1)]),
("MLI","Mali","#A5A083",0,0,0,0,[("Bamako",-8,12.6)]),
("BFA","Burkina Faso","#A89A7C",0,0,0,0,[("Vagadugu",-1.5,12.4)]),
("NER","Nijer","#9C8F78",0,0,0,0,[("Niamey",2.1,13.5)]),
("TCD","Çad","#9FA07F",0,0,0,0,[("Encemine",15,12.1)]),
("SDN","Sudan","#A6977F",0,0,0,0,[("Hartum",32.5,15.6,33,16),("El Faşir",25.3,13.6,25.5,14)]),
("SDS","Güney Sudan","#9B9A80",0,0,0,0,[("Cuba",31.6,4.9)]),
("ETH","Etiyopya","#A3987E",0,0,0,0,[("Addis Ababa",38.7,9,37.5,10),("Dire Dava",41.9,9.6,43,7.5)]),
("ERI","Eritre ve Cibuti","#A19782",0,0,0,0,[("Asmara",38.9,15.3)]),
("SOM","Somali","#AA9F86",0,0,0,0,[("Mogadişu",45.3,2.1)]),
("KEN","Kenya","#98A08A",0,0,0,0,[("Nairobi",36.8,-1.3)]),
("UGA","Uganda ve Ruanda","#9A9F87",0,0,0,0,[("Kampala",32.6,0.3)]),
("TZA","Tanzanya","#A2927A",0,0,0,0,[("Darüsselam",39.2,-6.8)]),
("SEN","Senegal","#A5A083",0,0,0,0,[("Dakar",-17.3,14.7)]),
("GIN","Gine Kıyısı","#A89A7C",0,0,0,0,[("Konakri",-13.6,9.6)]),
("CIV","Fildişi Sahili","#9C8F78",0,0,0,0,[("Abican",-4,5.4)]),
("GHA","Gana ve Benin","#9FA07F",0,0,0,0,[("Akra",-0.2,5.7)]),
("NGA","Nijerya","#A6977F",0,0,0,0,[("Lagos",3.4,6.6,6,6.5),("Kano",8.5,12,9,11)]),
("CMR","Kamerun","#9B9A80",0,0,0,0,[("Yaunde",11.5,3.9)]),
("CAF","Orta Afrika","#A3987E",0,0,0,0,[("Bangui",18.6,4.4)]),
("GAB","Gabon ve Kongo","#A19782",0,0,0,0,[("Librevil",9.6,0.4)]),
("COD","Kongo DC","#AA9F86",0,0,0,0,[("Kinşasa",15.3,-4.3,19,-3.5),("Lubumbaşi",27.5,-11.7,25.5,-8.5),("Kisangani",25.2,0.5,25.5,1.5)]),
("AGO","Angola","#98A08A",0,0,0,0,[("Luanda",13.3,-8.8,16,-8.5),("Huambo",15.7,-12.8,17,-14.5)]),
("ZMB","Zambiya","#9A9F87",0,0,0,0,[("Lusaka",28.3,-15.4)]),
("MOZ","Mozambik","#A2927A",0,0,0,0,[("Maputo",32.6,-25.9,33.5,-21.5),("Nampula",39.3,-15.1,37,-14.5)]),
("ZWE","Zimbabve","#A5A083",0,0,0,0,[("Harare",31,-17.8)]),
("BWA","Botsvana","#A89A7C",0,0,0,0,[("Gaborone",25.9,-24.6)]),
("NAM","Namibya","#9C8F78",0,0,0,0,[("Vindhuk",17.1,-22.6)]),
("MDG","Madagaskar","#9FA07F",0,0,0,0,[("Antananarivo",47.5,-18.9)]),
("PNG","Papua Yeni Gine","#A6977F",0,0,0,0,[("Port Moresby",147.2,-9.4)]),
("NZL","Yeni Zelanda","#9B9A80",0,0,0,0,[("Auckland",174.8,-36.9,176,-38.5),("Christchurch",172.6,-43.5,171,-43.5)]),
]
# Başka bir ülkeyle tek parça sayılan bölgeler
MERGE = {"IMN":"GBR","JEY":"GBR","GGY":"GBR","SMR":"ITA","VAT":"ITA","NLD":"BEL","LUX":"BEL","CHE":"AUT","LIE":"AUT","ALD":"FIN","EST":"LVA","LTU":"LVA","CZE":"HUN","SVK":"HUN","MDA":"ROU","HRV":"SRB","SVN":"SRB","BIH":"SRB","MNE":"SRB","KOS":"SRB","MKD":"SRB","ALB":"SRB","CYN":"CYP","ESB":"CYP","WSB":"CYP","CNM":"CYP","LBN":"JOR","ISR":"JOR","PSX":"JOR","KWT":"ARE","QAT":"ARE","BHR":"ARE","ARM":"GEO","AZE":"GEO","HKG":"CHN","MAC":"CHN","LSO":"ZAF","SWZ":"ZAF","BLZ":"GTM","HND":"GTM","SLV":"GTM","NIC":"GTM","CRI":"GTM","PAN":"GTM","HTI":"DOM","PRI":"DOM","JAM":"DOM","SUR":"GUY","GUF":"GUY","KAB":"KAZ","TJK":"KGZ","KAS":"PAK","BTN":"NPL","LAO":"KHM","SGP":"MYS","BRN":"MYS","DJI":"ERI","SOL":"SOM","RWA":"UGA","BDI":"UGA","GMB":"SEN","GNB":"SEN","SLE":"GIN","LBR":"GIN","TGO":"GHA","BEN":"GHA","COG":"GAB","GNQ":"GAB","MWI":"MOZ"}
# Uzmanlıklar; listede olmayan eyalet asker yetiştirir
OIL = set("""Adana|Kazan|Yekaterinburg|Rostov|Hamburg|Marsilya|Edinburgh|Matruh|Şiraz|Houston|Anchorage|Los Angeles|Urumçi|Şian|Kanton|Mumbai|Guvahati|Rio|Salvador|Manaus|Sapporo|Perth|Darwin|Cape Town
Edmonton|Yellowknife|Halifax|Monterrey|Merida|Medellin|Karakas|Ciudad Bolivar|Georgetown|Kito|İkitos|Santa Cruz|Komodoro|Salta|Oslo|Odesa|Bükreş|Bakü|Riyad|Demmam|Bağdat|Şam|Abu Dabi|Maskat|Sana|Atırau|Aşkabat|Karaçi|Mandalay|Ho Chi Minh|Kuçing|Medan|Balikpapan
Trablus|Bingazi|Tamanrasset|Encemine|Hartum|Cuba|Lagos|Librevil|Luanda|Nampula|Tunus|Akra|Port Moresby""".replace("\n", "|").split("|"))
STEEL = set("""İzmir|Samsun|St. Petersburg|Novosibirsk|Magadan|Köln|Bordo|Manchester|Asvan|Kirman|Tebriz|Chicago|Seattle|Denver|Vuhan|Şenyang|Pekin|Kalküta|Haydarabad|Porto Alegre|Belem|Cuiaba|Fukuoka|Adelaide|Brisbane|Kimberley|Durban
Quebec|Winnipeg|Vancouver|Nuuk|Hermosillo|Havana|Arekipa|La Paz|Antofagasta|Kordoba|Barselona|Milano|Luleå|Tromsø|Brüksel|Varşova|Belgrad|Tiflis|Cidde|Rabat|Almatı|Taşkent|Bişkek|Kuetta|Hanoy|Makassar|Jayapura|Davao|Taypey|Pyongyang|Seul|Ulan Batur|Hovd
Nuakşot|Niamey|Konakri|Kano|Yaunde|Lubumbaşi|Lusaka|Harare|Gaborone|Vindhuk|Darüsselam|Christchurch|Viyana""".replace("\n", "|").split("|"))
# Yalnız göle kıyısı olanlar
INLAND = {"Salta"}
# Düzlem: Patterson silindirik. Bir derece BOY birimdir; komşu şehirlerin arası böylece Avrupa haritasındaki kadar olur (ortanca 2 birim),
# hızlar ve menziller iki haritada da aynı tadı verir.
BOY, ORTA = .4, 10
def proj(lon, lat):
    f = math.radians(lat); return (lon-ORTA)*BOY, math.degrees(1.0148*f+.23185*f**5-.14499*f**7+.02406*f**9)*BOY
def inv(x, y):
    a, b = -90., 90.
    for _ in range(40):
        m = (a+b)/2
        if proj(0, m)[1] < y: a = m
        else: b = m
    return x/BOY+ORTA, a
# Resimlerin kapladığı yer: sol alt köşe, en, boy
KARE = (-73, -27, 146, 73)
