using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>What a match with friends adds to the map: who is there, the chat, the alliance, and what happened while away.</summary>
    public class FriendHud
    {
        const float BubbleSeconds = 7, PingSeconds = 6;

        readonly GameSession session;
        readonly MapView map;
        readonly MapCamera mapCamera;
        readonly GameArt art;
        readonly GameAudio sound;
        readonly GameHud hud;
        readonly VisualElement root, layer, strip, bubble, panel, ring, lost, pointing;
        readonly Button chatButton, pactButton;
        readonly Label unread;
        readonly ChatBox chat;
        VisualElement pact, away;
        readonly List<(VisualElement ring, int province, float until)> rings = new List<(VisualElement, int, float)>();
        LineData lastLine;
        float bubbleUntil, nextLook;
        string shownPact;
        bool sure, choosing;

        World World => session.World;
        int Me => session.Player;

        public FriendHud(GameHud hud, VisualElement root, GameSession session, MapView map, MapCamera mapCamera, GameArt art, GameAudio sound)
        {
            (this.hud, this.root, this.session, this.map, this.mapCamera, this.art, this.sound) = (hud, root, session, map, mapCamera, art, sound);
            root.AddToClassList("online");
            var area = root.Q(className: "log-area");
            strip = UiParts.Box(null, "seats");
            area.Insert(0, strip);
            var screen = root.Q("screen");
            ring = UiParts.Box(null, "pings");
            root.Insert(0, ring);

            var corner = UiParts.Box(null, "friend-corner");
            screen.Insert(1, corner);
            corner.AddToClassList("safe-corner");
            // Above everything else of the match, below the menu.
            layer = UiParts.Box(null, "friend-layer");
            root.Insert(root.IndexOf(root.Q("menu")), layer);
            bubble = UiParts.Box(corner, "friend-bubble");
            var row = UiParts.Box(corner, "friend-buttons");
            chatButton = new Button(() => OpenChat(lastLine)) { name = "chatButton" };
            chatButton.AddToClassList("round");
            chatButton.Add(new Glyph(Glyph.Kind.Chat));
            unread = UiParts.Text(chatButton, "", "badge");
            row.Add(chatButton);
            pactButton = new Button(OpenPact) { name = "pactButton" };
            pactButton.AddToClassList("round");
            UiParts.Picture(pactButton, art.Of(Icon.Alliance), "round-icon");
            row.Add(pactButton);
            // Teams are made for good.
            UiParts.Show(pactButton, World.Scenario != Scenario.Blocs && World.Scenario != Scenario.LastStand);

            panel = UiParts.Box(null, "chat-panel");
            panel.pickingMode = PickingMode.Position;
            panel.AddToClassList("safe-pad");
            panel.userData = 18f;
            layer.Add(panel);
            chat = new ChatBox(map.Data, art, session.World, !Online.Match.open) { Closed = CloseChat, Show = Look, Point = Point, Failed = () => hud.Told(CommandResult.NoConnection) };
            panel.Add(chat);
            UiParts.Show(panel, false);

            pointing = UiParts.Box(screen, "pointing");
            UiParts.Text(pointing, "Göstereceğin yere dokun", "pointing-text");
            UiParts.Show(pointing, false);
            lost = UiParts.Box(screen, "lost");
            UiParts.Text(lost, "Bağlantı koptu, yeniden bağlanıyor…", "lost-text");
            UiParts.Show(lost, false);

            Online.Changed += Refresh;
            Online.Said += OnSaid;
            Online.Failed += OnFailed;
            Online.Refused += OnRefused;
            Refresh();
            if (Online.Away != null) ShowAway(Online.Away);
            Online.Away = null;
        }

        public void Dispose()
        {
            Online.Changed -= Refresh;
            Online.Said -= OnSaid;
            Online.Failed -= OnFailed;
            Online.Refused -= OnRefused;
        }

        void OnFailed(Trouble trouble)
        {
            if (trouble == Trouble.Quiet) hud.Told(FriendPages.TextOf(trouble));
        }

        string NameOf(int country)
        {
            var seat = Array.Find(Online.Seats, s => s.country == country);
            return country == Me ? "Sen" : seat != null ? seat.name : map.Data.countries[country].name;
        }

        // ---- Who is there ----

        void Refresh()
        {
            strip.Clear();
            strip.EnableInClassList("seats--many", Online.Seats.Length > 5);
            var seats = new List<SeatData>(Online.Seats);
            seats.Sort((a, b) => a.country == Me ? -1 : b.country == Me ? 1 : a.country.CompareTo(b.country));
            foreach (var s in seats)
            {
                if (s.country < 0) continue;
                bool here = s.online || s.country == Me, fallen = World.HasFallen(s.country);
                var seat = UiParts.Box(strip, "seat");
                seat.name = "seat" + s.country;
                seat.EnableInClassList("seat--blocked", s.blocked);
                if (s.country != Me)
                {
                    var who = s;
                    seat.pickingMode = PickingMode.Position;
                    seat.RegisterCallback<ClickEvent>(_ => PersonCard.Show(layer, who, art));
                }
                seat.EnableInClassList("seat--gone", !here || fallen);
                UiParts.Picture(seat, art.Flag(s.country), "seat-strip-flag");
                UiParts.Text(seat, s.country == Me ? "Sen" : s.name, "seat-strip-name").enableRichText = false;
                MedalText.Row(seat, art, s.medals, 1);
                if (fallen) UiParts.Text(seat, "Elendi", "seat-strip-bot");
                else if (s.standIn) UiParts.Text(seat, "Bot oynuyor", "seat-strip-bot");
                if (here && !fallen) UiParts.Box(seat, "seat-dot");
            }
            ShowUnread();
            if (Open) chat.Refresh();
            shownPact = null;
        }

        // ---- Chat ----

        bool Open => panel.style.display == DisplayStyle.Flex;

        void OnSaid(LineData line)
        {
            bool own = line.country == Me;
            if (line.province >= 0) Ping(line.province);
            if (Open)
            {
                chat.Refresh();
                if (!own) sound.PlayPanel();
                return;
            }
            if (own) return;
            Online.Unread++;
            lastLine = line;
            ShowUnread();
            sound.PlayPanel();
            bubble.Clear();
            bubble.Add(chat.Bubble(line, true));
            bubbleUntil = Time.unscaledTime + BubbleSeconds;
        }

        void ShowUnread()
        {
            unread.text = Online.Unread.ToString();
            UiParts.Show(unread, Online.Unread > 0);
        }

        void OpenChat(LineData line)
        {
            hud.Select(-1);
            hud.SelectArmy(null);
            Online.Unread = 0;
            lastLine = null;
            bubble.Clear();
            ShowUnread();
            UiParts.Show(panel, true);
            chat.Open(line);
            sound.PlayPanel();
        }

        void CloseChat() => UiParts.Show(panel, false);

        /// <summary>The next tap on the map is a place to show to the others.</summary>
        void Point()
        {
            choosing = true;
            CloseChat();
            UiParts.Show(pointing, true);
        }

        /// <summary>A tap on the map. True when it was meant for this.</summary>
        public bool Tapped(Vector2 point)
        {
            if (!choosing) return false;
            choosing = false;
            UiParts.Show(pointing, false);
            int province = map.ProvinceAt(point);
            if (province >= 0) chat.SendPlace(province);
            return true;
        }

        void Look(int province)
        {
            var at = map.PointOf(province);
            // Beside the chat, not below it.
            float zoom = 7;
            at -= MapTurn.Out(Screen.width > Screen.height ? new Vector2(zoom * .55f, 0) : new Vector2(0, zoom * .5f));
            mapCamera.LookAt(at, zoom);
            Ping(province);
        }

        void Ping(int province)
        {
            var circle = UiParts.Box(ring, "ping");
            UiParts.Box(circle, "ping-ring");
            rings.Add((circle, province, Time.unscaledTime + PingSeconds));
        }

        void OnRefused(RefusedData refused)
        {
            var result = (CommandResult)refused.result;
            // The same button pressed twice before the first answer came is no news.
            if (result == CommandResult.Busy || result == CommandResult.AlreadySo) return;
            hud.Late(result);
        }

        // ---- Every picture ----

        public void Tick()
        {
            float now = Time.unscaledTime;
            if (bubbleUntil > 0 && now >= bubbleUntil)
            {
                bubbleUntil = 0;
                bubble.Clear();
            }
            if (rings.Count > 0) MoveRings(now);
            if (now < nextLook) return;
            nextLook = now + .25f;
            UiParts.Show(lost, Online.Now != Online.State.On);
            if (pact != null) FillPact();
        }

        void MoveRings(float now)
        {
            var cam = mapCamera.GetComponent<Camera>();
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var (circle, province, until) = rings[i];
                if (now >= until)
                {
                    circle.RemoveFromHierarchy();
                    rings.RemoveAt(i);
                    continue;
                }
                var at = root.WorldToLocal(RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, map.PointOf(province), cam));
                circle.style.left = at.x;
                circle.style.top = at.y;
                float t = (until - now) % 1.5f / 1.5f;
                circle[0].style.scale = new Scale(Vector2.one * Mathf.Lerp(1.15f, .2f, t));
                circle[0].style.opacity = Mathf.Clamp01(t * 1.6f);
            }
        }

        // ---- Alliance ----

        void OpenPact()
        {
            sound.PlayPanel();
            CloseChat();
            sure = false;
            shownPact = null;
            pact = UiParts.Box(layer, "popup-veil");
            pact.pickingMode = PickingMode.Position;
            FillPact();
        }

        void ClosePact()
        {
            pact?.RemoveFromHierarchy();
            pact = null;
        }

        void FillPact()
        {
            var w = World;
            var members = w.PactOf(Me);
            var asked = new List<int>();
            foreach (var o in w.Offers) if (o.from == Me && o.wants == Relation.Alliance) asked.Add(o.to);
            string state = string.Join(",", members) + "|" + string.Join(",", asked) + "|" + sure + "|" + w.OathLeft(Me).ToString("0").Length + w.Winner;
            if (state == shownPact) return;
            shownPact = state;
            pact.Clear();
            var box = UiParts.Box(pact, "popup");
            box.AddToClassList("popup--pact");
            var head = UiParts.Box(box, "popup-head");
            UiParts.Text(head, "İTTİFAK", "popup-title");
            UiParts.Text(head, $"{(members.Count > 1 ? members.Count : 0)}/{Balance.PactSize}", "popup-count");
            UiParts.Box(head, "space");
            var close = UiParts.Cross(new Button(ClosePact) { name = "pactClose" });
            close.AddToClassList("chat-close");
            head.Add(close);

            var chain = UiParts.Box(box, "pact-chain");
            for (int i = 0; i < Balance.PactSize; i++)
            {
                if (i > 0) UiParts.Picture(chain, art.Of(Icon.Alliance), "pact-link").EnableInClassList("pact-link--open", i >= members.Count);
                var medal = UiParts.Box(chain, "medal");
                int country = i < members.Count ? members[i] : i - members.Count < asked.Count ? asked[i - members.Count] : -1;
                if (country < 0)
                {
                    medal.AddToClassList("medal--empty");
                    medal.Add(new Glyph(Glyph.Kind.Plus));
                    continue;
                }
                medal.style.borderTopColor = medal.style.borderBottomColor = medal.style.borderLeftColor = medal.style.borderRightColor = Color.Lerp(map.CountryColor(country), Color.white, .3f);
                medal.EnableInClassList("medal--asked", i >= members.Count);
                UiParts.Picture(medal, art.Flag(country), "medal-flag");
                UiParts.Text(medal, NameOf(country), "medal-name").enableRichText = false;
                if (i >= members.Count) UiParts.Text(medal, "soruldu", "medal-asked");
            }

            // Whom the player could still ask, friends first.
            if (members.Count < Balance.PactSize)
            {
                var row = UiParts.Box(box, "pact-ask");
                var could = new List<int>();
                foreach (var s in Online.Seats) if (s.country >= 0) could.Add(s.country);
                for (int c = 0; c < w.CountryCount; c++) if ((World.Plan?.Active[c] ?? map.Data.countries[c].playable) && !could.Contains(c)) could.Add(c);
                foreach (int c in could)
                {
                    if (c == Me || w.Try(Command.Propose(Me, c, Relation.Alliance)) != CommandResult.Ok) continue;
                    int other = c;
                    var button = new Button(() => hud.Told(session.Order(Command.Propose(Me, other, Relation.Alliance)))) { name = "ask" + c };
                    button.AddToClassList("pact-button");
                    UiParts.Picture(button, art.Flag(c), "pact-flag");
                    bool person = Array.Exists(Online.Seats, s => s.country == c);
                    UiParts.Text(button, person ? NameOf(c) : "Bot", person ? "pact-name" : "pact-bot").enableRichText = false;
                    row.Add(button);
                }
                if (row.childCount == 0) UiParts.Text(row, "Şu an çağırabileceğin kimse yok", "popup-note");
            }

            var facts = UiParts.Box(box, "pact-facts");
            Fact(facts, Icon.Fort, "Birbirinize saldıramazsınız");
            Fact(facts, Icon.Infantry, "Ordularını haritada görürsün");
            Fact(facts, Icon.War, $"Bozan {Balance.OathHours} oyun saati yeni savaş açamaz");
            if (w.OathLeft(Me) > 0) UiParts.Text(box, $"İttifakı bozdun: {GameText.Duration(w.OathLeft(Me))} savaş açamazsın", "pact-oath");
            if (members.Count < 2) return;
            var leave = new Button(() =>
            {
                if (!sure)
                {
                    sure = true;
                    FillPact();
                    return;
                }
                sure = false;
                hud.Told(session.Order(Command.Break(Me, members[1])));
            }) { text = sure ? "EMİN MİSİN?" : "İTTİFAKTAN AYRIL", name = "pactLeave" };
            leave.AddToClassList("menu-item");
            leave.AddToClassList("pact-leave");
            leave.EnableInClassList("menu-item--warn", sure);
            box.Add(leave);
        }

        void Fact(VisualElement box, Icon icon, string text)
        {
            var fact = UiParts.Box(box, "pact-fact");
            UiParts.Picture(fact, art.Of(icon), "pact-fact-icon");
            UiParts.Text(fact, text, "pact-fact-text");
        }

        // ---- While you were away ----

        void ShowAway(AwayData data)
        {
            away = UiParts.Box(layer, "away");
            away.AddToClassList("safe-pad");
            away.userData = 40f;
            hud.ApplySafeArea();
            away.pickingMode = PickingMode.Position;
            var head = UiParts.Box(away, "friends-head");
            UiParts.Text(head, "SEN YOKKEN", "friends-title");
            UiParts.Text(head, GameText.Duration(data.seconds), "away-time");
            var tiles = UiParts.Box(away, "away-tiles");
            var news = new List<NewsData>(data.news ?? Array.Empty<NewsData>());
            int Rank(NewsData n) => (NewsKind)n.kind switch { NewsKind.Raid => 0, NewsKind.Lost => 1, NewsKind.Taken => 2, NewsKind.Blockade => 3, NewsKind.Wrecked => 4, NewsKind.Revolt => 4, NewsKind.Incited => 4, NewsKind.Project => 0, NewsKind.Razed => 1, NewsKind.Stopped => 3, NewsKind.Freighter => 4, NewsKind.Fled => 4, NewsKind.StandIn => 5, NewsKind.Rose => 5, NewsKind.Fell => 6, _ => 7 };
            int downed = 0;
            foreach (var n in news) if ((NewsKind)n.kind == NewsKind.Downed) downed += n.what;
            news.RemoveAll(n => (NewsKind)n.kind == NewsKind.Downed);
            news.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            for (int i = 0; i < news.Count && i < 3; i++) Tile(tiles, news[i]);
            if (news.Count == 0) Tile(tiles, null);
            if (downed > 0) Renewal(downed);
            var foot = UiParts.Box(away, "away-foot");
            var sum = UiParts.Box(foot, "away-sum");
            UiParts.Picture(sum, art.Of(Icon.Industry), "away-icon");
            UiParts.Text(sum, $"+{GameText.Number(data.money)} para", "away-text");
            UiParts.Box(sum, "space");
            UiParts.Text(sum, data.before == data.now ? $"{data.now} eyalet" : $"{data.before} > {data.now} eyalet", "away-count");
            var go = new Button(() =>
            {
                away.RemoveFromHierarchy();
                away = null;
            }) { text = "SAVAŞA DÖN", name = "awayGo" };
            go.AddToClassList("menu-item");
            go.AddToClassList("menu-item--main");
            go.AddToClassList("friends-main");
            foot.Add(go);
        }

        /// <summary>Planes that were shot down meanwhile, and the button that orders as many new ones.</summary>
        void Renewal(int downed)
        {
            var renew = new Button { name = "awayRenew" };
            renew.AddToClassList("renew");
            renew.AddToClassList("away-renew");
            UiParts.Picture(renew, art.Of(Unit.Plane), "renew-icon");
            var words = UiParts.Text(renew, $"{downed} uçak düştü · Yenile", "renew-text");
            UiParts.Picture(renew, art.Of(Rules.Resource.Money), "renew-money");
            UiParts.Text(renew, GameText.Number(downed * World.CostOf(Me, Unit.Plane, 1).money), "renew-text");
            renew.clicked += () =>
            {
                session.Order(Command.Renew(Me));
                renew.SetEnabled(false);
                words.text = $"{downed} uçak sırada";
            };
            away.Add(renew);
        }

        void Tile(VisualElement box, NewsData n)
        {
            var d = map.Data;
            int home = Array.FindIndex(d.provinces, p => p.capital && p.country == Me);
            var kind = n == null ? NewsKind.Taken : (NewsKind)n.kind;
            int place = n != null && n.province >= 0 ? n.province : n != null && n.country >= 0 ? Array.FindIndex(d.provinces, p => p.capital && p.country == n.country) : home;
            var at = map.PointOf(place);
            string where = n != null && n.province >= 0 ? d.provinces[n.province].name : "";
            string text = n == null ? "Her şey sakin" : kind switch
            {
                NewsKind.Taken => $"{where} senin",
                NewsKind.Lost => $"{where} gitti",
                NewsKind.Raid => $"{where} · saldırı geliyor, {GameText.Duration(n.seconds)}",
                NewsKind.StandIn => $"{NameOf(n.country)} uzun süredir yok, bot oynuyor",
                NewsKind.Wrecked => $"{where} · tesis vuruldu, −%{n.what}",
                NewsKind.Blockade => $"{where} limanı kapandı",
                NewsKind.Freighter => $"{where} yolunda yük gemin vuruldu",
                NewsKind.Revolt => $"{where} ayaklandı",
                NewsKind.Incited => $"{where} kışkırtılıyor",
                NewsKind.Rose => $"{NameOf(n.country)} geri döndü",
                NewsKind.Fell => $"{NameOf(n.country)} elendi",
                NewsKind.Stopped => $"{NameOf(n.country)} ordusunu uçakların vurdu, {n.what} birlikten {n.more} kaldı",
                NewsKind.Fled => $"{where} düşerken {n.what} uçak {GameText.To(d.provinces[Mathf.Max(0, n.more)].name)} geçti",
                NewsKind.Project => n.country == Me ? $"{where} · {ProjectText.Name((Project)n.what)} tamam" : $"{NameOf(n.country)} uzay üssü kuruyor",
                NewsKind.Razed => $"{where} ile {ProjectText.Name((Project)n.what).ToLowerInvariant()} gitti",
                _ => $"{ResearchText.Name((Tech)n.what)} araştırıldı"
            };
            var tile = new Button(() => { if (n != null && n.province >= 0) mapCamera.LookAt(at, 7); });
            tile.AddToClassList("away-tile");
            var picture = new OwnerMap(d).Own(World.OwnerOf).Look(at, 10);
            picture.AddToClassList("away-map");
            var pin = kind == NewsKind.Researched ? UiParts.Picture(null, art.Of(ResearchText.Picture((Tech)n.what)), "away-pin")
                : kind == NewsKind.Taken && n != null ? UiParts.Picture(null, art.Of(Icon.Capture), "away-pin")
                : UiParts.Picture(null, n == null ? art.Flag(Me) : art.Flag(n.country), "away-pin-flag");
            picture.Pin(pin, at);
            tile.Add(picture);
            var words = UiParts.Text(tile, text, "away-words");
            words.enableRichText = false;
            words.EnableInClassList("away-words--good", kind is NewsKind.Taken or NewsKind.Stopped && n != null || kind == NewsKind.Project && n.country == Me);
            words.EnableInClassList("away-words--bad", kind is NewsKind.Raid or NewsKind.Lost or NewsKind.Wrecked or NewsKind.Blockade or NewsKind.Revolt or NewsKind.Incited or NewsKind.Razed or NewsKind.Freighter || kind == NewsKind.Project && n.country != Me);
            box.Add(tile);
        }
    }
}
