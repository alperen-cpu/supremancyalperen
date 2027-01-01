using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Where things in the game come from and what it knows about the player. The long texts are on the site, see Server/site.</summary>
    public static class AboutPage
    {
        const string Site = "https://savas.alperensah.com";
        public const string Privacy = Site + "/gizlilik/", Help = Site + "/destek/";

        public static VisualElement Make(Action back)
        {
            var page = new VisualElement { name = "menuAbout" };
            page.AddToClassList("menu-page");
            page.AddToClassList("menu-page--account");
            UiParts.Text(page, "KAYNAKLAR VE GİZLİLİK", "page-title");
            var list = new ScrollView(ScrollViewMode.Vertical) { name = "aboutList", horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("sheet");
            list.AddToClassList("about");
            page.Add(list);
            Part(list, "Bilgilerin",
                "Bilgisayara karşı oynarken kim olduğunu bilmeyiz. Maç bitince kazanan ülke ve ordu sayıları gibi adsız bir özet sunucumuza gider; oyunu onunla dengeleriz.",
                "Apple ile giriş yaparsan kayıtların ve madalyaların buluta yedeklenir. Adını ve e-postanı istemeyiz.",
                "Çevrimiçi oynarken seçtiğin ad, maçların ve yazdıkların sunucumuzda durur. Reklam ve takip yok.",
                "Hepsini istediğin an Hesap sayfasından silebilirsin.");
            Part(list, "Kurallar", "Sohbette ve adlarda hakaret, taciz, nefret ve cinsel söz yasak. Uymayanı oyun içinden engelle ve şikayet et; kurala uymayan oyundan uzaklaştırılır.");
            Part(list, "Kaynaklar",
                "Harita ve arazi: Natural Earth, kamu malı.",
                "Menü fotoğrafları: ABD Savunma Bakanlığı, kamu malı, Wikimedia Commons'tan. Kullanılmaları bakanlığın oyunu desteklediği anlamına gelmez.",
                "General yüzleri: MakeHuman topluluğunun modelleriyle çizildi, CC0.",
                "Bayraklar: Google Noto Color Emoji, SIL Open Font License 1.1.",
                "Yazı tipi: Lato, Łukasz Dziedzic, SIL Open Font License 1.1.");
            UiParts.Text(list, "Oyundaki olaylar kurgudur.", "account-note");
            var row = UiParts.Box(page, "menu-row");
            var leave = new Button(back) { text = "GERİ", name = "aboutBack" };
            leave.AddToClassList("menu-item");
            leave.AddToClassList("menu-item--half");
            row.Add(leave);
            Link(row, "GİZLİLİK METNİ", Privacy).name = "privacyButton";
            Link(row, "DESTEK", Help).name = "supportButton";
            return page;
        }

        static void Part(VisualElement list, string title, params string[] lines)
        {
            UiParts.Text(list, title, "about-title");
            foreach (string line in lines) UiParts.Text(list, line, "about-text");
        }

        static Button Link(VisualElement row, string text, string address)
        {
            var button = new Button(() => Application.OpenURL(address)) { text = text };
            button.AddToClassList("menu-item");
            button.AddToClassList("menu-item--half");
            row.Add(button);
            return button;
        }
    }
}
