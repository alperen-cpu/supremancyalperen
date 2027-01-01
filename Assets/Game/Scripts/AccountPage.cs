using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The account page of the menu, and the choice between two matches when both went on.</summary>
    public class AccountPage : Account.ISaves
    {
        readonly Label title, info;
        readonly VisualElement body;
        readonly GameSession session;
        readonly MapData data;
        readonly GameArt art;
        /// <summary>The save on the screen is another one now, so the scene has to be loaded anew.</summary>
        readonly System.Action reload;
        bool stale;
        /// <summary>The button that takes a second tap and has had its first.</summary>
        Button armed;
        Texture2D logo;

        public AccountPage(VisualElement root, GameSession session, MapData data, GameArt art, System.Action reload)
        {
            (this.session, this.data, this.art, this.reload) = (session, data, art, reload);
            title = root.Q<Label>("accountTitle");
            info = root.Q<Label>("accountInfo");
            body = root.Q("accountBody");
            Account.CanRead = session.CanRead;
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
            if (!session || session.WithFriends || Account.Now != Account.State.SignedIn) return;
            session.Save();
            await Account.Sync(this);
            // Another call may still be at it; that one loads the scene when it is through.
            if (stale && session && !Account.Busy) reload();
        }

        byte[] Account.ISaves.Read(int slot)
        {
            var save = SaveFile.Read(slot);
            return save != null && session && session.CanRead(save) ? save : null;
        }

        bool Account.ISaves.Take(int slot, byte[] old, byte[] data)
        {
            if (!Unchanged(slot, old)) return false;
            SaveFile.Write(slot, data);
            Replaced(slot);
            return true;
        }

        bool Account.ISaves.Remove(int slot, byte[] old)
        {
            if (!Unchanged(slot, old)) return false;
            SaveFile.Delete(slot);
            SaveFile.ForgetDeleted(slot);
            Replaced(slot);
            return true;
        }

        void Replaced(int slot)
        {
            if (session.WithFriends || session.Playing && slot != session.Slot) return;
            // At once: the match on the screen must not be saved over the new file.
            session.Drop();
            stale = true;
        }

        bool Unchanged(int slot, byte[] old) => session && (old == null ? !SaveFile.Exists(slot) || !session.CanRead(SaveFile.Read(slot)) : old.SequenceEqual(SaveFile.Read(slot) ?? System.Array.Empty<byte>()));

        async void SignIn()
        {
            await Account.SignInWithApple();
            if (session) Sync();
        }

        async void KeepOwn()
        {
            session.Save();
            await Account.KeepOwn(SaveFile.Read(Account.OtherSlot));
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
                Account.State.SignedIn => Account.Problem != null ? "Yedeklenemedi" : "Kayıtların yedekte",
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
            Text("Giriş yaparsan kayıtların ve madalyaların buluta da yedeklenir. Telefonun değişse ya da oyun silinse bile kaldığın yerden sürdürürsün.");
            if (Account.Problem != null) Text(Account.Problem, "account-problem");
            if (!AppleSignIn.Available) Text("Apple ile giriş iPhone ve iPad'de çalışır.", "account-note"); else Apple();
            if (!Online.Known) return;
            Text("Çevrimiçi oynadın: adın, maçların ve yazdıkların sunucumuzda.", "account-note");
            var erase = new Button { text = "ÇEVRİMİÇİ BİLGİLERİMİ SİL", name = "eraseButton" };
            erase.AddToClassList("menu-item");
            erase.AddToClassList("menu-item--half");
            erase.clicked += () => { if (Twice(erase, "ADIM VE MAÇLARIM SİLİNSİN")) _ = Account.EraseOnline(); };
            var row = UiParts.Box(body, "account-row");
            row.pickingMode = PickingMode.Position;
            row.Add(erase);
        }

        void Apple()
        {
            var button = new Button(SignIn);
            button.AddToClassList("apple");
            logo ??= AppleSignIn.Logo();
            if (logo) UiParts.Box(button, "apple-logo").style.backgroundImage = logo;
            UiParts.Text(button, "Apple ile Giriş Yap", "apple-text");
            body.Add(button);
        }

        void SignedIn()
        {
            Text(Account.Safe is { } at ? $"Kayıtların ve madalyaların bulutta. Son yedek {at:HH:mm}." : "Hesabın açık.");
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
            Text($"{Account.OtherSlot + 1}. kayıt bu cihazda ve bulutta farklı. Seçmediğin silinir.");
            Choice("BU CİHAZDAKİ", SaveFile.Read(Account.OtherSlot), KeepOwn);
            Choice("BULUTTAKİ", Account.Other, TakeOther);
        }

        void TakeOther()
        {
            int slot = Account.OtherSlot;
            SaveFile.Write(slot, Account.TakeOther());
            Replaced(slot);
            if (stale) reload(); else Sync();
        }

        void Choice(string where, byte[] save, System.Action pick)
        {
            var world = session.Preview(save, out int country, out _, out var on);
            var row = UiParts.Box(body, "pick");
            row.pickingMode = PickingMode.Position;
            UiParts.Picture(row, art.Flag(country), "pick-flag");
            var names = UiParts.Box(row, "names");
            UiParts.Text(names, where, "pick-where");
            UiParts.Text(names, $"{on.countries[country].name} · {session.ClockText(world.Time)} · {world.CountProvinces(country)} eyalet", "pick-info");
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
