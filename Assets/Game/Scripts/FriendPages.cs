using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Menu pages for matches with friends: my matches, making a room, and the room where everybody takes a country.</summary>
    public class FriendPages
    {
        const float RefreshEvery = 5;
        static readonly string[] Levels = { "Kolay botlar", "Orta botlar", "Zor botlar" };

        readonly GameSession session;
        /// <summary>Europe; rooms may be on another map.</summary>
        readonly MapData data;
        readonly GameArt art;
        readonly GameAudio sound;
        readonly Action goBack, backToMatch;

        /// <summary>Pages for the menu, and the room, which fills the whole screen.</summary>
        public readonly VisualElement Matches, Making, Room;
        /// <summary>Asks the menu to show one of them.</summary>
        public Action<VisualElement> Turn;
        /// <summary>The page of an open lobby, in case a code leads there.</summary>
        public VisualElement OpenLobby;

        // My matches
        readonly ScrollView cards;
        readonly Label note;
        readonly TextField name, code;
        readonly Label[] letters = new Label[Wire.CodeLength];
        readonly Button join;
        string shownCards;
        // Making a room
        readonly Button[] kinds = new Button[2];
        readonly Button level, make;
        readonly Button[] stories = new Button[ScenarioText.Last + 1];
        readonly VisualElement grounds, both;
        OwnerMap quickMap;
        /// <summary>The map chosen for the new room, and the one its pictures show.</summary>
        int ground = MatchMaps.Newest, pictured;
        Scenario scenario;
        bool quick;
        int bots = 1;
        // The room
        readonly VisualElement land, benches;
        OwnerMap map;
        readonly Label roomCode, roomCount, roomKind, roomNote;
        readonly Button start, leave;
        readonly ChatBox chat;
        VisualElement invite;
        /// <summary>The room the map has been drawn for.</summary>
        int built = -1;
        readonly Dictionary<int, Button> pins = new Dictionary<int, Button>();
        bool sure;

        VisualElement open;
        float nextRefresh, noteUntil;

        public FriendPages(GameSession session, MapData data, GameArt art, GameAudio sound, Action goBack, Action backToMatch)
        {
            (this.session, this.data, this.art, this.sound, this.goBack, this.backToMatch) = (session, data, art, sound, goBack, backToMatch);

            // ---- My matches ----
            Matches = Page("menuFriends");
            var head = Head(Matches, "SAVAŞLARIM", goBack);
            UiParts.Box(head, "space");
            UiParts.Text(head, "Adın", "name-label");
            name = new TextField { maxLength = Wire.NameLength, name = "friendName" };
            name.AddToClassList("field");
            name.AddToClassList("name-field");
            name.SetValueWithoutNotify(Online.Name);
            name.textEdition.placeholder = "Adını yaz";
            name.RegisterCallback<FocusOutEvent>(_ => { if (name.value.Trim() != Online.Name) Online.Rename(name.value); });
            head.Add(name);
            cards = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            cards.AddToClassList("cards");
            Matches.Add(cards);
            note = UiParts.Text(Matches, "", "friends-note");
            var row = UiParts.Box(Matches, "code-row");
            UiParts.Text(row, "KODUN VAR MI?", "code-title");
            var boxes = UiParts.Box(row, "code-boxes");
            for (int i = 0; i < letters.Length; i++) letters[i] = UiParts.Text(boxes, "", "code-letter");
            // Lies invisibly over the boxes and takes the typing.
            code = new TextField { maxLength = Wire.CodeLength, name = "friendCode" };
            code.AddToClassList("code-input");
            code.textEdition.autoCorrection = false;
            code.RegisterValueChangedCallback(e => ShowCode(e.newValue));
            code.RegisterCallback<FocusInEvent>(_ => ShowCode(code.value));
            code.RegisterCallback<FocusOutEvent>(_ => ShowCode(code.value));
            boxes.Add(code);
            UiParts.Box(row, "space");
            join = Main("KATIL", () => Online.Join(code.value));
            join.name = "joinButton";
            row.Add(join);
            ShowCode("");

            // ---- Making a room ----
            Making = Page("menuMaking");
            Head(Making, "ODA KUR", () => Turn(Matches));
            grounds = UiParts.Box(Making, "maps");
            GameMenu.FillMaps(grounds, session.DataOf, number =>
            {
                ground = number;
                if (!MatchMaps.Offers(ground, scenario)) scenario = Scenario.Free;
                ShowMaking();
            });
            var line = UiParts.Box(Making, "stories");
            for (int i = 0; i < stories.Length; i++) Story(line, (Scenario)i);
            both = UiParts.Box(Making, "kinds");
            row = UiParts.Box(Making, "make-row");
            level = new Button(() =>
            {
                bots = (bots + 1) % Levels.Length;
                ShowMaking();
            }) { name = "botLevel" };
            level.AddToClassList("make-level");
            UiParts.Text(level, "Boş ülkeler", "make-label");
            UiParts.Text(level, "", "make-value");
            row.Add(level);
            make = Main("ODAYI KUR", () => Online.Create(quick || scenario != Scenario.Free, (Difficulty)bots, scenario, ground));
            make.name = "makeButton";
            row.Add(make);
            ShowMaking();

            // ---- The room ----
            Room = new VisualElement { name = "menuRoom" };
            Room.AddToClassList("menu-page");
            Room.AddToClassList("room");
            // The part of the map that is shown depends on how the phone is held.
            Room.RegisterCallback<GeometryChangedEvent>(_ => { if (open == Room && Online.Lobby != null && !Online.Lobby.open) ShowRoom(); });
            land = UiParts.Box(Room, "room-map");
            benches = UiParts.Box(land, "room-seats");
            var back = Back(() =>
            {
                Online.Close();
                Turn(Matches);
            });
            back.AddToClassList("room-back");
            back.AddToClassList("safe");
            Room.Add(back);
            var side = UiParts.Box(Room, "room-side");
            side.pickingMode = PickingMode.Position;
            var inner = UiParts.Box(side, "room-inner");
            inner.AddToClassList("safe-side");
            row = UiParts.Box(inner, "room-head");
            var texts = UiParts.Box(row, "room-code-box");
            UiParts.Text(texts, "Oda kodu", "room-small");
            roomCode = UiParts.Text(texts, "", "room-code");
            var call = Main("DAVET ET", () => ShowInvite(Room));
            call.name = "inviteButton";
            row.Add(call);
            row = UiParts.Box(inner, "room-line");
            roomCount = UiParts.Text(row, "", "room-small");
            roomKind = UiParts.Text(row, "", "room-kind");
            roomNote = UiParts.Text(inner, "", "room-note");
            chat = new ChatBox(data, art, null) { Failed = () => Say("Bağlantı yok") };
            inner.Add(chat);
            row = UiParts.Box(inner, "room-buttons");
            leave = new Button(Leave) { text = "ODADAN AYRIL", name = "leaveButton" };
            leave.AddToClassList("menu-item");
            leave.AddToClassList("room-leave");
            row.Add(leave);
            start = Main("SAVAŞI BAŞLAT", () => Online.Start());
            start.name = "beginButton";
            start.AddToClassList("room-start");
            row.Add(start);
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

        const string QuickText = "Herkes aynı anda başında.\nBir akşamda başlar, biter.";

        Plan Plan => Online.Lobby == null ? null : session.PlanOf((Scenario)Online.Lobby.scenario);
        /// <summary>The map of the room one sits in.</summary>
        MapData There => session.DataOf(Online.Lobby?.map ?? MatchMaps.Newest);

        // ---- Parts ----

        internal static VisualElement Page(string name)
        {
            var page = new VisualElement { name = name };
            page.AddToClassList("menu-page");
            page.AddToClassList("menu-page--wide");
            page.AddToClassList("friends-page");
            return page;
        }

        internal static Button Back(Action action)
        {
            var back = new Button(action);
            back.AddToClassList("back");
            back.Add(new Glyph(Glyph.Kind.Back));
            return back;
        }

        internal static VisualElement Head(VisualElement page, string title, Action back)
        {
            var head = UiParts.Box(page, "friends-head");
            head.Add(Back(back));
            UiParts.Text(head, title, "friends-title");
            return head;
        }

        internal static Button Main(string text, Action action)
        {
            var button = new Button(action) { text = text };
            button.AddToClassList("menu-item");
            button.AddToClassList("menu-item--main");
            button.AddToClassList("friends-main");
            return button;
        }

        // ---- What is on the screen ----

        /// <summary>The menu shows one of these pages, or null for another one.</summary>
        public void Opened(VisualElement page)
        {
            CloseInvite();
            open = page == Matches || page == Making || page == Room ? page : null;
            if (open == null) return;
            sure = false;
            Online.Connect();
            Online.Refresh();
            nextRefresh = Time.unscaledTime + RefreshEvery;
            if (name.focusController?.focusedElement != name) name.SetValueWithoutNotify(Online.Name);
            Refresh();
        }

        public void Tick()
        {
            if (open == null) return;
            if (noteUntil > 0 && Time.unscaledTime >= noteUntil)
            {
                noteUntil = 0;
                Refresh();
            }
            if (open != Matches || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshEvery;
            Online.Refresh();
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
            Say(TextOf(trouble));
            if (trouble == Trouble.BadName) name.SetValueWithoutNotify(Online.Name);
            if (trouble == Trouble.Account) PersonCard.AskAccount(open);
        }

        internal static string TextOf(Trouble trouble) => trouble switch
        {
            Trouble.Version => "Oyunun eski, önce güncelle",
            Trouble.NoRoom => "Böyle bir oda yok",
            Trouble.Started => "Bu savaş çoktan başladı",
            Trouble.Taken => "Bu ülkeyi başkası aldı",
            Trouble.Full => "Oda dolu",
            Trouble.TooMany => "Çok fazla odan var, birini bitir",
            Trouble.Crowded => "Sunucu şu an çok kalabalık, sonra dene",
            Trouble.BadName => "Bu isim olmaz, başka bir isim seç",
            Trouble.Account => "Herkese açık lobi için hesap gerekiyor",
            Trouble.Waiting => $"Savaşları yarım bıraktın, {System.Math.Ceiling(Online.Held / 60):0} dakika bekle",
            Trouble.Quiet => $"Çok hızlı yazdın, {System.Math.Ceiling(Online.Held):0} saniye bekle",
            Trouble.Twice => "Bu hesapla zaten bu lobidesin",
            Trouble.Banned => "Bu sunucuya artık giremezsin",
            Trouble.NotReady => "En az iki kişi olmalı ve herkes ülkesini seçmeli",
            _ => "Olmadı, tekrar dene"
        };

        void OnSaid(LineData line)
        {
            if (open != Room) return;
            chat.Refresh();
            if (line.name != Online.Name) sound.PlayPanel();
        }

        void Refresh()
        {
            if (open == null) return;
            if (Online.Lobby != null && (Online.Lobby.open || open != Room))
            {
                Turn(Online.Lobby.open ? OpenLobby : Room);
                return;
            }
            if (Online.Lobby == null && open == Room)
            {
                Turn(Matches);
                return;
            }
            bool on = Online.Now == Online.State.On;
            if (noteUntil <= 0) note.text = roomNote.text = on ? "" : "Sunucuya bağlanılıyor…";
            join.SetEnabled(on && !Online.Asking && code.value.Length == Wire.CodeLength);
            make.SetEnabled(on && !Online.Asking);
            if (open == Matches) ShowCards();
            if (open == Room) ShowRoom();
        }

        // ---- My matches ----

        void ShowCode(string text)
        {
            var clean = new System.Text.StringBuilder();
            foreach (char c in text.ToUpperInvariant()) if (Wire.CodeSigns.IndexOf(c) >= 0) clean.Append(c);
            string signs = clean.ToString();
            if (signs != text) code.SetValueWithoutNotify(signs);
            bool typing = code.focusController != null && code.focusController.focusedElement == code;
            for (int i = 0; i < letters.Length; i++)
            {
                letters[i].text = i < signs.Length ? signs[i].ToString() : "";
                letters[i].EnableInClassList("code-letter--next", typing && i == signs.Length);
            }
            join?.SetEnabled(Online.Now == Online.State.On && signs.Length == Wire.CodeLength);
        }

        void ShowCards()
        {
            var text = new System.Text.StringBuilder();
            foreach (var c in Online.Cards) text.Append(JsonUtility.ToJson(c));
            if (shownCards == text.ToString() && cards.childCount > 0) return;
            shownCards = text.ToString();
            cards.Clear();
            var grid = new VisualElement();
            grid.AddToClassList("cards-grid");
            cards.Add(grid);
            // What needs the player comes first, what is over last.
            var order = new List<CardData>(Online.Cards);
            int Rank(CardData c) => c.state == (int)RoomState.Over ? 1000000 : c.raid >= 0 ? -1 : c.state == (int)RoomState.Waiting ? 1 : 0;
            order.Sort((a, b) => Rank(a) != Rank(b) ? Rank(a).CompareTo(Rank(b)) : b.room.CompareTo(a.room));
            foreach (var c in order) grid.Add(Card(c));
            var plus = new Button(() => Turn(Making)) { name = "makeCard" };
            plus.AddToClassList("card-match");
            plus.AddToClassList("card-match--new");
            UiParts.Picture(plus, art.Of(Icon.Capture), "card-new-icon");
            UiParts.Text(plus, "ODA KUR", "card-new-text");
            grid.Add(plus);
        }

        VisualElement Card(CardData c)
        {
            bool waiting = c.state == (int)RoomState.Waiting, over = c.state == (int)RoomState.Over, raid = c.raid >= 0;
            var card = new Button(() =>
            {
                if (Online.Match != null && Online.Match.room == c.room) backToMatch();
                else Online.Enter(c.room);
            }) { name = "room" + c.room };
            card.AddToClassList("card-match");
            card.EnableInClassList("card-match--raid", raid);
            card.EnableInClassList("card-match--over", over);
            var on = session.DataOf(c.map);
            var home = Home(on, c.country);
            var at = raid ? Middle(on, c.raidAt) : home;
            var picture = new OwnerMap(on);
            if (waiting && c.map == MatchMaps.World) picture.Look(WholeWorld, 70); else picture.Look(at, waiting ? 40 : 13);
            picture.AddToClassList("card-map");
            if (c.owners != null && c.owners.Length == on.provinces.Length) picture.Own(p => c.owners[p]);
            if (raid && c.raidBy >= 0) picture.Pin(Troops(c.raidBy, c.raidSize), at);
            else if (c.country >= 0 && !waiting) picture.Pin(UiParts.Picture(null, art.Flag(c.country), "card-pin"), home);
            card.Add(picture);
            var plan = session.PlanOf((Scenario)c.scenario, c.map);
            bool won = c.winner >= 0 && (c.winner == c.country || plan != null && plan.Team[c.country] >= 0 && plan.Team[c.country] == plan.Team[c.winner]);
            string ribbon = over ? won ? "Kazandın" : $"{on.countries[Mathf.Max(0, c.winner)].name} kazandı"
                : waiting ? $"Oda {c.code}" : raid ? $"Saldırı var! {GameText.Duration(c.raid)}" : "Sakin";
            UiParts.Text(card, ribbon, "card-ribbon").EnableInClassList("card-ribbon--raid", raid);
            if (c.unread > 0) UiParts.Text(card, c.unread.ToString(), "badge").AddToClassList("card-badge");
            var foot = UiParts.Box(card, "card-foot");
            if (c.country >= 0) UiParts.Picture(foot, art.Flag(c.country), "card-flag");
            var texts = UiParts.Box(foot, "names");
            var who = UiParts.Text(texts, c.others == null || c.others.Length == 0 ? "Arkadaş bekleniyor" : string.Join(", ", c.others), "card-who");
            who.enableRichText = false;
            var story = ScenarioText.Of((Scenario)c.scenario);
            string info = story != null ? $"{story.Title} · {(waiting ? story.Time : session.DayText(c.time))}{(plan.Goal > 0 && !waiting ? $" · {c.provinces}/{plan.Goal}" : "")}" : waiting ? (c.map == MatchMaps.World ? "Dünya · " : "") + (c.quick ? "Hızlı savaş · 2 saat" : "Uzun savaş · 5 gün") : $"{session.DayText(c.time)} · {c.provinces}/{Balance.VictoryProvinces} puan";
            UiParts.Text(texts, info, "card-info");
            return card;
        }

        VisualElement Troops(int country, int size) => Troops(art, country, size, Icon.Infantry);

        internal static VisualElement Troops(GameArt art, int country, int size, Icon icon)
        {
            var plate = UiParts.Box(null, "troops");
            UiParts.Picture(plate, art.Of(icon), "troops-icon");
            UiParts.Picture(plate, art.Flag(country), "troops-flag");
            UiParts.Text(plate, size.ToString(), "troops-count");
            return plate;
        }

        /// <summary>Middle of all land that counts.</summary>
        static readonly Vector2 WholeWorld = new Vector2(2, 8);

        static Vector2 Middle(MapData on, int province) => province < 0 ? Vector2.zero : new Vector2(on.provinces[province].x, on.provinces[province].y);

        static Vector2 Home(MapData on, int country)
        {
            if (country >= 0) foreach (var p in on.provinces) if (p.capital && p.country == country) return new Vector2(p.x, p.y);
            return new Vector2(5, -8);
        }

        // ---- Making a room ----

        void Story(VisualElement box, Scenario which)
        {
            var button = new Button(() =>
            {
                scenario = which;
                if (!MatchMaps.Offers(ground, scenario)) ground = MatchMaps.Newest;
                ShowMaking();
            }) { name = "story" + (int)which };
            button.AddToClassList("story");
            var text = ScenarioText.Of(which);
            UiParts.Picture(button, art.Of(text?.Icon ?? Icon.Crown), "story-icon");
            UiParts.Text(button, text?.Title ?? "SERBEST", "story-text");
            box.Add(button);
            stories[(int)which] = button;
        }

        OwnerMap Kind(VisualElement box, int index, string title, string time, string text)
        {
            var button = new Button(() =>
            {
                quick = index == 1;
                if (!quick) scenario = Scenario.Free;
                ShowMaking();
            }) { name = index == 0 ? "kindLong" : "kindQuick" };
            button.AddToClassList("kind");
            var picture = new OwnerMap(session.DataOf(ground));
            if (ground == MatchMaps.World) picture.Look(index == 0 ? new Vector2(6, 11) : HomeWaters, index == 0 ? 52 : 20);
            else picture.Look(index == 0 ? new Vector2(5, -7) : new Vector2(4, -7), index == 0 ? 36 : 15);
            picture.AddToClassList("kind-map");
            button.Add(picture);
            if (index == 0)
            {
                var days = UiParts.Box(picture, "kind-days");
                for (int i = 0; i < 5; i++) UiParts.Box(days, "kind-day");
            }
            var tick = UiParts.Box(button, "kind-tick");
            tick.Add(new Glyph(Glyph.Kind.Tick));
            var words = UiParts.Box(button, "kind-words");
            var line = UiParts.Box(words, "kind-line");
            UiParts.Text(line, title, "kind-title");
            UiParts.Text(line, time, "kind-time");
            UiParts.Text(words, text, "kind-text");
            box.Add(button);
            kinds[index] = button;
            return picture;
        }

        /// <summary>Around Türkiye on the map of the world.</summary>
        static readonly Vector2 HomeWaters = new Vector2(8, 18);

        void ShowMaking()
        {
            GameMenu.MarkMap(grounds, ground);
            if (pictured != ground)
            {
                pictured = ground;
                both.Clear();
                Kind(both, 0, "UZUN SAVAŞ", "5 gün", "Telefon kapalıyken de sürer.\nGünde birkaç kez girip emir verirsin.");
                quickMap = Kind(both, 1, "HIZLI SAVAŞ", "2 saat", QuickText);
            }
            var text = ScenarioText.Of(scenario);
            for (int i = 0; i < stories.Length; i++) stories[i].EnableInClassList("story--on", i == (int)scenario);
            for (int i = 0; i < kinds.Length; i++) kinds[i].EnableInClassList("kind--on", (quick || text != null) == (i == 1));
            kinds[0].EnableInClassList("kind--off", text != null);
            // The quick match turns into the chosen story.
            kinds[1].Q<Label>(className: "kind-title").text = text?.Title ?? "HIZLI SAVAŞ";
            kinds[1].Q<Label>(className: "kind-time").text = text?.Time ?? "2 saat";
            kinds[1].Q<Label>(className: "kind-text").text = text?.Goal ?? QuickText;
            quickMap.ClearPins();
            ScenarioText.Paint(quickMap, session.DataOf(ground), art, session.PlanOf(scenario), true);
            if (text != null) quickMap.Look(text.Small, text.Small.z);
            else if (ground == MatchMaps.World)
            {
                int usa = Array.FindIndex(session.DataOf(ground).countries, c => c.code == "USA"), home = Array.FindIndex(data.countries, c => c.code == "TUR");
                quickMap.Pin(Troops(usa, 9), HomeWaters + new Vector2(-10, 2));
                quickMap.Pin(Troops(home, 8), HomeWaters + new Vector2(2.2f, -1.6f));
                quickMap.Pin(UiParts.Picture(null, art.Of(Icon.Plane), "kind-plane"), HomeWaters + new Vector2(8, 5));
            }
            else
            {
                int germany = Array.FindIndex(data.countries, c => c.code == "DEU"), home = Array.FindIndex(data.countries, c => c.code == "TUR");
                quickMap.Look(new Vector2(4, -7), 15);
                quickMap.Pin(Troops(germany, 9), new Vector2(-1.2f, -5.7f));
                quickMap.Pin(Troops(home, 8), new Vector2(5.8f, -9.5f));
                quickMap.Pin(UiParts.Picture(null, art.Of(Icon.Plane), "kind-plane"), new Vector2(8, -4));
            }
            level.Q<Label>(className: "make-value").text = Levels[bots];
        }

        // ---- The room ----

        SeatData Mine => Array.Find(Online.Seats, s => s.id == Online.Id);

        void Take(int country)
        {
            if (Online.Lobby == null || !(Plan?.Seats[country] ?? There.countries[country].playable)) return;
            var there = Array.Find(Online.Seats, s => s.country == country);
            if (there != null && there.id != Online.Id)
            {
                PersonCard.Show(Room, there, art);
                return;
            }
            sound.PlayOrder();
            Online.Pick(there != null ? -1 : country);
        }

        void Leave()
        {
            if (!sure)
            {
                sure = true;
                leave.text = "EMİN MİSİN?";
                leave.AddToClassList("menu-item--warn");
                return;
            }
            Online.Quit();
        }

        /// <summary>Of a country below the map of the world, with the space to the next.</summary>
        const float BenchHeight = 66;

        /// <summary>The map with the countries that can be taken in this room.</summary>
        void Build(LobbyData room)
        {
            built = room.room;
            var on = There;
            map?.RemoveFromHierarchy();
            map = new OwnerMap(on) { pickingMode = PickingMode.Position, Tapped = p => Take(Plan?.Provinces[p].owner ?? on.provinces[p].country) };
            map.AddToClassList("room-land");
            land.Insert(0, map);
            benches.Clear();
            // Seen whole, the world is too small for flags one could tap: its countries stand below it.
            bool world = room.map == MatchMaps.World;
            benches.style.display = world ? DisplayStyle.Flex : DisplayStyle.None;
            chat.Data = on;
            pins.Clear();
            ScenarioText.Paint(map, on, art, Plan, false);
            for (int c = 0; c < on.countries.Length; c++)
            {
                if (!(Plan?.Seats[c] ?? on.countries[c].playable)) continue;
                int country = c;
                var pin = new Button(() => Take(country));
                pin.AddToClassList("seat-pin");
                pins[c] = pin;
                if (world)
                {
                    pin.AddToClassList("seat-pin--bench");
                    benches.Add(pin);
                }
                else map.Pin(pin, new Vector2(on.countries[c].x, on.countries[c].y));
            }
        }

        /// <summary>A flag on the map and who sits there.</summary>
        /// <param name="lobby">Among strangers: free seats say so, and the tick stands for being ready.</param>
        /// <param name="free">What a free seat is called, or null for the usual.</param>
        internal void ShowSeat(Button pin, int country, SeatData seat, bool lobby, string free = null)
        {
            bool own = seat != null && seat.id == Online.Id;
            string text = seat == null ? free ?? "Boş" : own ? "Sen" : seat.name;
            string state = seat == null ? "-" : $"{seat.id}|{text}|{seat.online}|{seat.ready}|{seat.medals}", before = (string)pin.userData;
            if (before == state) return;
            pin.userData = state;
            pin.Clear();
            pin.EnableInClassList("seat-pin--taken", seat != null);
            pin.EnableInClassList("seat-pin--own", own);
            pin.EnableInClassList("seat-pin--free", seat == null && lobby);
            pin.EnableInClassList("seat-pin--gone", seat != null && !seat.online);
            UiParts.Picture(pin, art.Flag(country), "seat-flag");
            if (seat != null || lobby || free != null) UiParts.Text(pin, text, "seat-name").enableRichText = false;
            if (seat == null) return;
            MedalText.Row(pin, art, seat.medals, 3);
            if (!lobby || seat.ready) pin.Add(new Glyph(Glyph.Kind.Tick));
            // Only somebody new lands on the map with a jump.
            if (before != null && before.StartsWith(seat.id + "|")) return;
            pin.AddToClassList("seat-pin--new");
            pin.schedule.Execute(() => pin.RemoveFromClassList("seat-pin--new")).StartingIn(30);
        }

        void ShowRoom()
        {
            var room = Online.Lobby;
            bool wide = Screen.width > Screen.height;
            if (built != room.room) Build(room);
            var story = ScenarioText.Of((Scenario)room.scenario);
            float unit = 1000f / Mathf.Min(Screen.width, Screen.height), width = Screen.width * unit, height = Screen.height * unit;
            if (room.map == MatchMaps.World)
            {
                // From America to Japan across the page; taller pages show more sea.
                float across = wide ? width - 560 : width, high = wide ? height : height * .46f;
                int columns = across > 1300 ? 5 : high < 750 ? 4 : 3;
                foreach (var bench in benches.Children()) bench.style.width = Length.Percent(100f / columns - 1);
                high -= Mathf.Ceil(pins.Count / (float)columns) * BenchHeight + 20;
                map.Look(WholeWorld, Mathf.Min(across, high) * Mathf.Max(136 / across, 58 / high));
            }
            else if (story == null) map.Look(wide ? new Vector2(5, -8.5f) : new Vector2(6, -9), !wide ? 58 : Screen.width < Screen.height * 1.6f ? 56 : 50);
            else ScenarioText.Look(map, story.Large, wide ? width - 560 : width, wide ? height : height * .46f);
            roomCode.text = room.code;
            roomKind.text = story != null ? $"{story.Title} · {story.Time}" : (room.map == MatchMaps.World ? "Dünya · " : "") + (room.quick ? "Hızlı · 2 saat" : "Uzun · 5 gün");
            roomCount.text = $"{room.seats.Length} oyuncu · {pins.Count - room.seats.Length} bot";
            if (!sure)
            {
                leave.text = "ODADAN AYRIL";
                leave.RemoveFromClassList("menu-item--warn");
            }
            foreach (var (country, pin) in pins) ShowSeat(pin, country, Array.Find(room.seats, s => s.country == country), false, room.map == MatchMaps.World ? There.countries[country].name : null);
            if (room.map == MatchMaps.World)
            {
                map.ClearPins();
                foreach (var s in room.seats) if (s.country >= 0) map.Pin(UiParts.Picture(null, art.Flag(s.country), "land-pin"), new Vector2(There.countries[s.country].x, There.countries[s.country].y));
            }
            bool host = Mine != null && Mine.host, ready = room.seats.Length > 1 && Array.TrueForAll(room.seats, s => s.country >= 0);
            start.SetEnabled(host && ready && !Online.Asking);
            var maker = Array.Find(room.seats, s => s.host);
            if (noteUntil <= 0 && Online.Now == Online.State.On)
                roomNote.text = Mine != null && Mine.country < 0 ? "Haritadan ülkeni seç" : room.seats.Length < 2 ? "Arkadaşını davet et" : !ready ? "Herkes ülkesini seçsin" : host ? "Herkes hazır" : $"{maker?.name} başlatacak";
            chat.Refresh();
        }

        // ---- Inviting ----

        internal void ShowInvite(VisualElement page)
        {
            CloseInvite();
            invite = UiParts.Box(page, "popup-veil");
            invite.pickingMode = PickingMode.Position;
            var box = UiParts.Box(invite, "popup");
            var head = UiParts.Box(box, "popup-head");
            UiParts.Text(head, "DAVET ET", "popup-title");
            var close = UiParts.Cross(new Button(CloseInvite));
            close.AddToClassList("chat-close");
            head.Add(close);
            var picture = new OwnerMap(There);
            if (Online.Lobby.map == MatchMaps.World) picture.Look(new Vector2(6, 14), 40); else picture.Look(new Vector2(6, -6), 24);
            picture.AddToClassList("invite-map");
            box.Add(picture);
            var shade = UiParts.Box(picture, "invite-shade");
            UiParts.Box(shade, "invite-logo");
            var line = UiParts.Box(shade, "invite-line");
            UiParts.Text(line, "Seni savaşa çağırıyorum. Ülkeni seç!", "invite-text");
            UiParts.Text(line, Online.Lobby.code, "room-code");
            string words = $"Seni Dünya Savaşı'na çağırıyorum! Oda kodu: {Online.Lobby.code}";
            Button send = null, copy = null;
            void Done(Button button)
            {
                string before = button.text;
                button.text = "KOPYALANDI";
                button.schedule.Execute(() => button.text = before).StartingIn(1400);
            }
            send = Main("MESAJLA GÖNDER", () =>
            {
                GUIUtility.systemCopyBuffer = words;
                // On a computer there is nothing to send a message with, so it can be pasted.
                if (Application.isMobilePlatform) Application.OpenURL((Application.platform == RuntimePlatform.IPhonePlayer ? "sms:&body=" : "sms:?body=") + Uri.EscapeDataString(words));
                else Done(send);
            });
            box.Add(send);
            copy = new Button(() =>
            {
                GUIUtility.systemCopyBuffer = Online.Lobby.code;
                Done(copy);
            }) { text = "KODU KOPYALA", name = "copyCode" };
            copy.AddToClassList("menu-item");
            copy.AddToClassList("invite-copy");
            box.Add(copy);
            UiParts.Text(box, "Arkadaşın bu kodu Savaşlarım ekranında yazıp odana girer.", "popup-note");
        }

        void CloseInvite()
        {
            invite?.RemoveFromHierarchy();
            invite = null;
        }
    }
}
