using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The account page of the menu, and the choice between two matches when both went on.</summary>
    public class AccountPage
    {
        readonly Label title, info;
        readonly VisualElement body;
        readonly GameSession session;
        readonly MapData data;
        readonly GameArt art;
        readonly System.Action<byte[]> restore;
        /// <summary>The button that takes a second tap and has had its first.</summary>
        Button armed;
        Texture2D logo;

        public AccountPage(VisualElement root, GameSession session, MapData data, GameArt art, System.Action<byte[]> restore)
        {
            (this.session, this.data, this.art, this.restore) = (session, data, art, restore);
            title = root.Q<Label>("accountTitle");
            info = root.Q<Label>("accountInfo");
            body = root.Q("accountBody");
            Account.CanRead = save => Snapshot.Check(save, out _, out _) && Snapshot.Fits(save, session.World);
            Account.Changed += Fill;
            Fill();
        }

        public void Dispose()
        {
            Account.Changed -= Fill;
            if (logo) Object.Destroy(logo);
        }

        /// <summary>Compares this device with the cloud. The scene may be gone when it answers.</summary>
        public async void Sync()
        {
            // Does nothing for guests; tries again when there was no internet last time.
            await Account.Resume();
            if (!session || Account.Now != Account.State.SignedIn) return;
            session.Save();
            var local = session.Playing ? SaveFile.Read() : null;
            var cloud = await Account.Sync(local);
            if (cloud == null || !session) return;
            // Saved again meanwhile: the next round sees a match that went on, and asks.
            if (session.Playing && !SaveFile.Read().SequenceEqual(local)) return;
            restore(Account.TakeOther());
        }

        async void SignIn()
        {
            await Account.SignInWithApple();
            if (session) Sync();
        }

        async void KeepOwn()
        {
            session.Save();
            await Account.KeepOwn(SaveFile.Read());
            if (session) Sync();
        }

        void Fill()
        {
            armed = null;
            body.Clear();
            bool choose = Account.Other != null;
            title.text = choose ? "HANGİ MAÇ KALSIN?" : "HESAP";
            info.text = choose ? "Seç" : Account.Now switch
            {
                Account.State.Working => "Bağlanıyor",
                Account.State.SignedIn => Account.Problem != null ? "Yedeklenemedi" : "Maçın yedekte",
                _ => "Giriş yap"
            };
            if (choose) Choices();
            else if (Account.Now == Account.State.Working) Text("Bağlanıyor…");
            else if (Account.Now == Account.State.SignedIn) SignedIn();
            else Guest();
        }

        void Text(string text, string style = "account-text") => UiParts.Text(body, text, style);

        void Guest()
        {
            Text("Giriş yaparsan maçın buluta da kaydolur. Telefonun değişse ya da oyun silinse bile kaldığın yerden sürdürürsün.");
            if (Account.Problem != null) Text(Account.Problem, "account-problem");
            if (!AppleSignIn.Available)
            {
                Text("Apple ile giriş iPhone ve iPad'de çalışır.", "account-note");
                return;
            }
            var button = new Button(SignIn);
            button.AddToClassList("apple");
            logo ??= AppleSignIn.Logo();
            if (logo) UiParts.Box(button, "apple-logo").style.backgroundImage = logo;
            UiParts.Text(button, "Apple ile Giriş Yap", "apple-text");
            body.Add(button);
        }

        void SignedIn()
        {
            Text(Account.Safe is { } at ? $"Maçın bulutta. Son yedek {at:HH:mm}." : "Hesabın açık.");
            if (Account.Problem != null) Text(Account.Problem, "account-problem");
            Text("Oyun birkaç dakikada bir ve menüye her dönüşünde kendiliğinden yedekler.", "account-note");
            var row = UiParts.Box(body, "account-row");
            row.pickingMode = PickingMode.Position;
            var leave = new Button(Account.SignOut) { text = "ÇIKIŞ YAP" };
            leave.AddToClassList("menu-item");
            leave.AddToClassList("menu-item--half");
            row.Add(leave);
            var delete = new Button { text = "HESABI SİL" };
            delete.AddToClassList("menu-item");
            delete.AddToClassList("menu-item--half");
            delete.clicked += () => { if (Twice(delete, "HESAP VE YEDEK SİLİNSİN")) _ = Account.Delete(); };
            row.Add(delete);
        }

        /// <summary>True on the second tap.</summary>
        bool Twice(Button button, string question)
        {
            if (armed == button) return true;
            if (armed != null) Fill();
            armed = button;
            button.text = question;
            button.AddToClassList("menu-item--warn");
            return false;
        }

        void Choices()
        {
            Text("Bu cihazda ve bulutta iki ayrı maç var. Seçmediğin silinir.");
            Choice("BU CİHAZDAKİ", SaveFile.Read(), KeepOwn);
            Choice("BULUTTAKİ", Account.Other, () => restore(Account.TakeOther()));
        }

        void Choice(string where, byte[] save, System.Action pick)
        {
            var world = session.Preview(save, out int country);
            var row = UiParts.Box(body, "pick");
            row.pickingMode = PickingMode.Position;
            UiParts.Picture(row, art.Flag(country), "pick-flag");
            var names = UiParts.Box(row, "names");
            UiParts.Text(names, where, "pick-where");
            UiParts.Text(names, $"{data.countries[country].name} · {session.DayText(world.Time)} · {world.CountProvinces(country)} eyalet", "pick-info");
            bool sure = false;
            Button button = null;
            button = new Button(() =>
            {
                if (sure) pick();
                sure = true;
                button.text = "EMİN MİSİN?";
                button.AddToClassList("menu-item--warn");
            }) { text = "BU KALSIN" };
            button.AddToClassList("menu-item");
            button.AddToClassList("pick-button");
            row.Add(button);
        }
    }
}
