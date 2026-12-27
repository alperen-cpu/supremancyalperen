using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Boxes over a page about people: one about somebody met on the server, and one asking for an account.</summary>
    public static class PersonCard
    {
        static readonly (Reason reason, string text)[] Reasons = { (Reason.Name, "KÖTÜ İSİM"), (Reason.Behaviour, "RAHATSIZ EDİYOR"), (Reason.Cheating, "HİLE YAPIYOR") };

        static VisualElement Box(VisualElement page, string title, out VisualElement head)
        {
            var veil = UiParts.Box(page, "popup-veil");
            veil.pickingMode = PickingMode.Position;
            var box = UiParts.Box(veil, "popup");
            box.AddToClassList("popup--person");
            head = UiParts.Box(box, "popup-head");
            var name = UiParts.Text(head, title, "popup-title");
            name.AddToClassList("person-name");
            name.enableRichText = name.parseEscapeSequences = false;
            var close = UiParts.Cross(new Button(veil.RemoveFromHierarchy) { name = "personClose" });
            close.AddToClassList("chat-close");
            head.Add(close);
            return box;
        }

        static Button Add(VisualElement parent, string text, string name, System.Action done)
        {
            var button = new Button(done) { text = text, name = name };
            button.AddToClassList("menu-item");
            button.AddToClassList("person-button");
            parent.Add(button);
            return button;
        }

        /// <summary>To block or report somebody in the same room or match.</summary>
        public static void Show(VisualElement page, SeatData seat, GameArt art)
        {
            var box = Box(page, seat.name, out var head);
            var veil = box.parent;
            if (seat.country >= 0)
            {
                UiParts.Picture(head, art.Flag(seat.country), "person-flag");
                head[head.childCount - 1].SendToBack();
            }
            var row = UiParts.Box(box, "person-row");
            var note = UiParts.Text(box, seat.blocked ? "Engelli: yazdıklarını ve adını görmüyorsun" : "Engellersen yazdıklarını ve adını görmezsin", "popup-note");
            Add(row, seat.blocked ? "ENGELİ KALDIR" : "ENGELLE", "personBlock", () =>
            {
                Online.Block(seat.id, !seat.blocked);
                veil.RemoveFromHierarchy();
            });
            Add(row, "ŞİKAYET ET", "personReport", () =>
            {
                row.Clear();
                note.text = "Neden şikayet ediyorsun?";
                foreach (var (reason, text) in Reasons)
                    Add(row, text, "personReason" + (int)reason, () =>
                    {
                        bool sent = Online.Report(seat.id, reason);
                        row.Clear();
                        note.text = sent ? "Şikayetin ulaştı, teşekkürler" : "Bağlantı yok, sonra yeniden dene";
                    });
            });
        }

        /// <summary>Among strangers everybody has an account.</summary>
        public static void AskAccount(VisualElement page)
        {
            var box = Box(page, "HESAP GEREKİYOR", out _);
            var veil = box.parent;
            UiParts.Text(box, "Herkese açık lobilere hesabıyla girilir. Böylece sahte oyuncular ve sürekli kaçanlar dışarıda kalır.", "account-text");
            if (!AppleSignIn.Available)
            {
                UiParts.Text(box, "Bu cihazda hesap açılamıyor. Arkadaşlarınla kodla oynayabilirsin.", "account-note");
                return;
            }
            var button = new Button { name = "personApple" };
            button.AddToClassList("apple");
            if (AppleSignIn.Logo() is { } logo) UiParts.Box(button, "apple-logo").style.backgroundImage = logo;
            UiParts.Text(button, "Apple ile Giriş Yap", "apple-text");
            button.clicked += async () =>
            {
                button.SetEnabled(false);
                await Account.SignInWithApple();
                if (Account.Now == Account.State.SignedIn) veil.RemoveFromHierarchy();
                else button.SetEnabled(true);
            };
            box.Add(button);
        }
    }
}
