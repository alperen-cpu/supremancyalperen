using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Menu pages for matches anybody may join: the four open lobbies, and the one the player waits in.</summary>
    public class LobbyPages
    {
        const float RefreshEvery = 3, RefreshInMenu = 15;

        class Tile
        {
            public Label ribbon, count;
            public readonly List<VisualElement> dots = new List<VisualElement>();
        }

        readonly GameSession session;
        readonly MapData data;
        readonly GameArt art;
        readonly GameAudio sound;
        readonly FriendPages friends;

        /// <summary>All of them, and the one the player waits in, which fills the whole screen.</summary>
        public readonly VisualElement List, Lobby;
        public Action<VisualElement> Turn;

        readonly Label note, title, clock, waits, waitsMore, count, roomNote;
        readonly Tile[] tiles = new Tile[ScenarioText.Last + 1];
        readonly OwnerMap map;
        readonly VisualElement rules;
        readonly Button ready;
        readonly Label readyText;
        readonly ChatBox chat;
        readonly Dictionary<int, Button> pins = new Dictionary<int, Button>();
        int shown = -1;

        VisualElement open;
        bool filled;
        float nextRefresh, noteUntil;

        public LobbyPages(GameSession session, MapData data, GameArt art, GameAudio sound, FriendPages friends, Action goBack)
        {
            (this.session, this.data, this.art, this.sound, this.friends) = (session, data, art, sound, friends);

            // ---- All lobbies ----
            List = FriendPages.Page("menuLobbies");
            List.AddToClassList("menu-page--full");
            var head = FriendPages.Head(List, "LOBİLER", goBack);
            UiParts.Box(head, "space");
            note = UiParts.Text(head, "", "lobby-note");
            var grid = UiParts.Box(List, "lobbies");
            for (int i = ScenarioText.First; i <= ScenarioText.Last; i++) grid.Add(Card((Scenario)i));
            var strip = UiParts.Box(List, "lobby-strip");
            UiParts.Picture(strip, art.Of(Icon.Alliance), "lobby-strip-icon");
            var words = UiParts.Box(strip, "lobby-strip-texts");
            UiParts.Text(words, "Arkadaşlarınla ayrı oyna", "lobby-strip-title");
            UiParts.Text(words, "Aynı senaryoyu kendi odanda, kodla", "lobby-strip-info");
            var join = new Button(() => Turn(friends.Matches)) { text = "KODLA KATIL", name = "lobbyJoin" };
            join.AddToClassList("menu-item");
            join.AddToClassList("lobby-code");
            strip.Add(join);
            var make = FriendPages.Main("ODA KUR", () => Turn(friends.Making));
            make.name = "lobbyMake";
            strip.Add(make);

            // ---- The one the player waits in ----
            Lobby = new VisualElement { name = "menuLobby" };
            foreach (string style in new[] { "menu-page", "room", "lobby" }) Lobby.AddToClassList(style);
            map = new OwnerMap(data) { pickingMode = PickingMode.Position, Tapped = p => { if (Plan != null) Take(Plan.Provinces[p].owner); } };
            map.AddToClassList("room-map");
            Lobby.Add(map);
            var back = FriendPages.Back(() =>
            {
                Online.Close();
                Turn(List);
            });
            back.name = "lobbyBack";
            back.AddToClassList("room-back");
            back.AddToClassList("safe");
            Lobby.Add(back);
            var side = UiParts.Box(Lobby, "room-side");
            side.AddToClassList("lobby-side");
            side.pickingMode = PickingMode.Position;
            var inner = UiParts.Box(side, "room-inner");
            inner.AddToClassList("safe-side");
            title = UiParts.Text(inner, "", "lobby-title");
            rules = UiParts.Box(inner, "lobby-rules");
            var box = UiParts.Box(inner, "lobby-count");
            clock = UiParts.Text(box, "", "lobby-clock");
            words = UiParts.Box(box, "lobby-count-texts");
            waits = UiParts.Text(words, "", "lobby-waits");
            waitsMore = UiParts.Text(words, "", "lobby-waits-more");
            count = UiParts.Text(box, "", "lobby-people");
            roomNote = UiParts.Text(inner, "", "lobby-error");
            chat = new ChatBox(data, art, null, false) { Failed = () => Say("Bağlantı yok") };
            inner.Add(chat);
            var row = UiParts.Box(inner, "room-buttons");
            var call = new Button(() => friends.ShowInvite(Lobby)) { text = "DAVET ET", name = "lobbyInvite" };
            call.AddToClassList("menu-item");
            call.AddToClassList("lobby-invite");
            row.Add(call);
            ready = FriendPages.Main("", () =>
            {
                sound.PlayOrder();
                Online.Ready(!(Mine?.ready ?? false));
            });
            ready.name = "lobbyReady";
            ready.AddToClassList("lobby-ready");
            readyText = UiParts.Text(ready, "HAZIRIM", "lobby-ready-text");
            ready.Add(new Glyph(Glyph.Kind.Tick));
            row.Add(ready);

            Online.Changed += Refresh;
            Online.Failed += OnFailed;
            Online.Said += OnSaid;
        }

        public void Dispose()
        {
            Online.Changed -= Refresh;
            Online.Failed -= OnFailed;
            Online.Said -= OnSaid;
        }

        static SeatData Mine => Array.Find(Online.Seats, s => s.id == Online.Id);
        Plan Plan => Online.Lobby == null ? null : session.PlanOf((Scenario)Online.Lobby.scenario);
        static string Clock(double seconds)
        {
            int left = Mathf.CeilToInt((float)seconds);
            return $"{left / 60}:{left % 60:00}";
        }

        VisualElement Card(Scenario scenario)
        {
            var text = ScenarioText.Of(scenario);
            var plan = session.PlanOf(scenario);
            var card = new Button(() => { if (!Online.Asking) Online.Wait(scenario); }) { name = "lobby" + (int)scenario };
            card.AddToClassList("lobby-card");
            var picture = new OwnerMap(data).Look(text.Small, text.Small.z);
            picture.AddToClassList("card-map");
            ScenarioText.Paint(picture, data, art, plan, true);
            card.Add(picture);
            var tile = tiles[(int)scenario] = new Tile { ribbon = UiParts.Text(card, "", "lobby-ribbon") };
            var foot = UiParts.Box(card, "lobby-foot");
            UiParts.Text(foot, text.Title, "lobby-name");
            var line = UiParts.Box(foot, "lobby-goal");
            UiParts.Picture(line, art.Of(text.Icon), "lobby-goal-icon");
            UiParts.Text(line, text.Goal, "lobby-goal-text");
            line = UiParts.Box(foot, "lobby-dots");
            int most = Array.FindAll(plan.Seats, s => s).Length;
            for (int i = 0; i < most; i++) tile.dots.Add(UiParts.Box(line, "lobby-dot"));
            line = UiParts.Box(foot, "lobby-last");
            tile.count = UiParts.Text(line, "", "lobby-seats");
            UiParts.Text(line, text.Time, "lobby-time");
            return card;
        }

        /// <summary>The menu shows one of these pages, or null for another one.</summary>
        public void Opened(VisualElement page)
        {
            open = page == List || page == Lobby ? page : null;
            if (open == null) return;
            Online.Connect();
            nextRefresh = 0;
            Refresh();
        }

        /// <param name="main">The first page of the menu is open; it tells how many people play.</param>
        public void Tick(bool main)
        {
            if (noteUntil > 0 && Time.unscaledTime >= noteUntil)
            {
                noteUntil = 0;
                Refresh();
            }
            if (open != null) ShowClocks();
            if (open != List && !main || Time.unscaledTime < nextRefresh || Online.Now != Online.State.On) return;
            nextRefresh = Time.unscaledTime + (main ? RefreshInMenu : RefreshEvery);
            Online.AskLobbies();
        }

        void Say(string text)
        {
            note.text = roomNote.text = text;
            noteUntil = Time.unscaledTime + 4;
        }

        void OnFailed(Trouble trouble)
        {
            if (open == null) return;
            sound.PlayError();
            Say(trouble == Trouble.TooMany ? "Şu an çok kalabalık, birazdan dene" : FriendPages.TextOf(trouble));
            if (trouble == Trouble.Account) PersonCard.AskAccount(open);
        }

        void OnSaid(LineData line)
        {
            if (open != Lobby) return;
            chat.Refresh();
            if (line.name != Online.Name) sound.PlayPanel();
        }

        void Refresh()
        {
            if (open == null) return;
            if (Online.Lobby != null && !Online.Lobby.open)
            {
                Turn(friends.Room);
                return;
            }
            if (Online.Lobby != null != (open == Lobby))
            {
                Turn(open == Lobby ? List : Lobby);
                return;
            }
            if (noteUntil <= 0) note.text = roomNote.text = Online.Now == Online.State.On ? "" : "Sunucuya bağlanılıyor…";
            if (open == List) ShowList(); else ShowLobby();
            ShowClocks();
        }

        void ShowList()
        {
            filled = Online.Now == Online.State.On && Online.Lobbies != null;
            for (int i = ScenarioText.First; i <= ScenarioText.Last; i++)
            {
                int scenario = i, seats = filled ? Array.Find(Online.Lobbies.lobbies, l => l.scenario == scenario)?.seats ?? 0 : 0;
                var tile = tiles[i];
                for (int d = 0; d < tile.dots.Count; d++) tile.dots[d].EnableInClassList("lobby-dot--on", d < seats);
                tile.count.text = $"{seats}/{tile.dots.Count} oyuncu";
            }
        }

        void ShowClocks()
        {
            if (open == Lobby && Online.Lobby != null)
            {
                double left = Online.StartsIn(Online.Lobby.starts);
                bool runs = left >= 0;
                UiParts.Show(clock, runs);
                if (runs) clock.text = Clock(left);
                waits.text = runs ? "sonra başlıyor" : "Bir oyuncu daha gelince";
                waitsMore.text = runs ? "Boş yerleri botlar doldurur" : "2 dakikalık sayım başlar";
                waitsMore.EnableInClassList("lobby-waits-more--gold", !runs);
            }
            if (open != List) return;
            for (int i = ScenarioText.First; i <= ScenarioText.Last; i++)
            {
                int scenario = i;
                var lobby = filled ? Array.Find(Online.Lobbies.lobbies, l => l.scenario == scenario) : null;
                double left = lobby == null ? -1 : Online.StartsIn(lobby.starts);
                tiles[i].ribbon.text = left >= 0 ? "Başlıyor " + Clock(left) : "Oyuncu bekliyor";
                tiles[i].ribbon.EnableInClassList("lobby-ribbon--on", left >= 0);
            }
        }

        // ---- The one the player waits in ----

        void Take(int country)
        {
            if (Plan == null || !Plan.Seats[country] || Mine?.country == country) return;
            if (Array.Find(Online.Seats, s => s.country == country) is { } there)
            {
                PersonCard.Show(Lobby, there, art);
                return;
            }
            sound.PlayOrder();
            Online.Pick(country);
        }

        void Build(Scenario scenario)
        {
            shown = (int)scenario;
            var text = ScenarioText.Of(scenario);
            title.text = text.Title;
            rules.Clear();
            foreach (var (icon, line) in text.Rules)
            {
                var row = UiParts.Box(rules, "lobby-rule");
                UiParts.Picture(row, art.Of(icon), "lobby-rule-icon");
                UiParts.Text(row, line, "lobby-rule-text");
            }
            map.ClearPins();
            pins.Clear();
            ScenarioText.Paint(map, data, art, Plan, false);
            for (int c = 0; c < data.countries.Length; c++)
            {
                if (!Plan.Seats[c]) continue;
                int country = c;
                var pin = new Button(() => Take(country)) { name = "lobbySeat" + c };
                pin.AddToClassList("seat-pin");
                pins[c] = pin;
                map.Pin(pin, new Vector2(data.countries[c].x, data.countries[c].y));
            }
        }

        void ShowLobby()
        {
            var lobby = Online.Lobby;
            var scenario = (Scenario)lobby.scenario;
            if (shown != lobby.scenario) Build(scenario);
            // In units of the screen: the short side is 1000.
            float unit = 1000f / Mathf.Min(Screen.width, Screen.height), width = Screen.width * unit, height = Screen.height * unit;
            if (width > height) width -= 620; else height *= .49f;
            ScenarioText.Look(map, ScenarioText.Of(scenario).Large, width, height);
            foreach (var (country, pin) in pins) friends.ShowSeat(pin, country, Array.Find(lobby.seats, s => s.country == country), true);
            count.text = $"{lobby.seats.Length}/{pins.Count}";
            bool set = Mine?.ready ?? false;
            readyText.text = set ? "HAZIRSIN" : "HAZIRIM";
            ready.EnableInClassList("lobby-ready--set", set);
            chat.Refresh();
        }
    }
}
