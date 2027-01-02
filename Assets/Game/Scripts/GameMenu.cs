using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Title screen, country choice and settings. Also the pause menu once a match runs.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameMenu : MonoBehaviour
    {
        /// <summary>Country picked for the match that is about to load; -1 shows the title screen.</summary>
        static int next = -1;
        /// <summary>The save it goes to.</summary>
        static int nextSlot;
        /// <summary>After loading: straight into the saved match, or to the page with all of them.</summary>
        static bool straight, toSaves;
        /// <summary>A new match is about to begin, so the saved one is not wanted.</summary>
        public static bool Starting => next >= 0;
        /// <summary>The map that match is played on; one of <see cref="MatchMaps"/>.</summary>
        public static int NextMap { get; private set; } = MatchMaps.Newest;
        const int MainPage = 0, AccountPageIndex = 5;
        static readonly string[] Levels = { "Kolay", "Normal", "Zor" };

        [SerializeField] GameSession session;
        [SerializeField] MapView map;
        [SerializeField] MapCamera mapCamera;
        [SerializeField] GameHud hud;
        [SerializeField] GameAudio sound;
        [SerializeField] GameArt art;
        [SerializeField, Tooltip("Game/MenuMap")] Shader mapShader;

        VisualElement screen, menu;
        VisualElement[] pages;
        Button resume, start;
        /// <summary>Made when it is first watched.</summary>
        WarFilm film;
        MenuPhoto photo;
        OwnerMap matchMap;
        GeneralFace me;
        /// <summary>What the camera of the map draws while the menu does not cover it.</summary>
        int mapLayers;
        /// <summary>The page from which a country is chosen.</summary>
        int before;
        CountryMap countryMap;
        AccountPage account;
        FriendPages friends;
        LobbyPages lobbies;
        SavesPage saves;
        int page;
        VisualElement root;
        int choice = -1;
        /// <summary>The match has just been won, or the player is out: something to show, and something to tell.</summary>
        bool won, ended;
        /// <summary>The player's rocket has not been shown yet.</summary>
        bool launched;
        RocketLaunch launch;
        MedalMoment medal;
        MedalCase medals;
        /// <summary>Earned, but not shown yet.</summary>
        readonly Queue<(Medal medal, Grade grade)> earned = new();

        /// <summary>The menu covers the map.</summary>
        public bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => (next, straight, toSaves) = (-1, false, false);

        void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            screen = root.Q("screen");
            menu = root.Q("menu");
            pages = new[] { root.Q("menuMain"), root.Q("menuCountries"), root.Q("menuSettings"), root.Q("menuHelp"), root.Q("menuResult"), root.Q("menuAccount") };
            // With a match with friends on the screen, going back leaves it; the one against computers is still in its file.
            friends = new FriendPages(session, map.Newest, art, sound, LeaveFriends, Close) { Turn = Show };
            menu.Q("menuSafe").Add(friends.Matches);
            menu.Q("menuSafe").Add(friends.Making);
            menu.Add(friends.Room);
            lobbies = new LobbyPages(session, map.Newest, art, sound, friends, LeaveFriends) { Turn = Show };
            friends.OpenLobby = lobbies.Lobby;
            menu.Q("menuSafe").Add(lobbies.List);
            menu.Add(lobbies.Lobby);
            saves = new SavesPage(session, art, Levels)
            {
                Back = () => Show(MainPage), Play = PlaySave, Fresh = NewIn, Deleted = LoadSaves
            };
            menu.Q("menuSafe").Add(saves.Page);
            var about = AboutPage.Make(() => Show(2));
            menu.Q("menuSafe").Add(about);
            root.Q<Button>("aboutButton").clicked += () => Show(about);
            pages = new List<VisualElement>(pages) { friends.Matches, friends.Making, friends.Room, saves.Page, lobbies.List, lobbies.Lobby, about }.ToArray();
            var together = root.Q<Button>("friendsButton");
            UiParts.Show(together, Online.Available);
            var lobbyButton = root.Q<Button>("lobbyButton");
            UiParts.Show(lobbyButton, Online.Available);
            lobbyButton.clicked += () => Show(lobbies.List);
            together.clicked += () => Show(friends.Matches);
            Online.Changed += ShowAlerts;
            if (Online.Available && Online.Known) Online.Connect();
            ShowAlerts();
            account = new AccountPage(root, session, map.Newest, art, Load);
            Account.Changed += OnAccount;
            root.Q<Button>("accountButton").clicked += () => Show(AccountPageIndex);
            root.Q<Button>("accountBack").clicked += () => Show(MainPage);
            photo = new MenuPhoto(art.MenuPhoto);
            menu.Insert(0, photo);
            mapLayers = mapCamera.GetComponent<Camera>().cullingMask;
            root.Q("matchMap").Add(matchMap = new OwnerMap(map.Data));
            root.Q("meFace").Add(me = new GeneralFace(art));
            root.Q("settingsButton").Add(new Glyph(Glyph.Kind.Gear));
            menu.Query(className: "door-photo").ForEach(e => e.Add(new FootShade()));
            resume = root.Q<Button>("resumeButton");
            start = root.Q<Button>("startButton");
            resume.clicked += () => { if (session.Playing) Continue(); else NewMatch(); };
            start.clicked += () => Begin(choice, nextSlot);
            root.Q<Button>("newButton").clicked += NewMatch;
            root.Q<Button>("savesButton").clicked += () => Show(saves.Page);
            root.Q<Button>("settingsButton").clicked += () => Show(2);
            root.Q<Button>("helpButton").clicked += () => Show(3);
            root.Q<Button>("helpBack").clicked += () => Show(0);
            root.Q<Button>("helpGuide").clicked += () =>
            {
                FirstMatch.Wanted = true;
                NewMatch();
            };
            FillHelp(root.Q("helpList"));
            root.Q<Button>("countriesBack").clicked += () => Show(before);
            root.Q<Button>("settingsBack").clicked += () => Show(0);
            var open = root.Q<Button>("menuButton");
            for (int i = 0; i < 3; i++) UiParts.Box(open, "menu-bar");
            open.clicked += Open;
            Volume(root.Q<Slider>("musicSlider"), sound.Music, v => sound.Music = v);
            Volume(root.Q<Slider>("effectSlider"), sound.Effects, v => sound.Effects = v);
            FillVisuals(root.Q("visuals"));
            MatchReports.Send();
            var mapBox = root.Q("maps");
            FillMaps(mapBox, map.DataOf, number =>
            {
                if (ground == number) return;
                ground = number;
                MarkMap(mapBox, ground);
                FillCountries(root.Q("countryList"));
            });
            MarkMap(mapBox, ground);
            FillCountries(root.Q("countryList"));
            FillLevels(root.Q("levels"));
            root.Q<Button>("resultMap").clicked += Continue;
            root.Q<Button>("resultFilm").clicked += PlayFilm;
            root.Q<Button>("resultNew").clicked += () => { if (session.WithFriends) Show(Online.Match != null && Online.Match.open ? lobbies.List : friends.Matches); else NewMatch(); };
            // Shown from Update: the event comes in the middle of a step, too early to save the match.
            launch = new RocketLaunch(root, art, sound);
            medals = new MedalCase(root, art);
            medal = new MedalMoment(root, art);
            medals.Closed += Rest;
            medals.Picked += m =>
            {
                sound.PlayPanel();
                medal.Begin(m, MedalBox.Mine.GradeOf(m), false);
            };
            medal.Closed += all =>
            {
                if (all) medals.Begin(); else Rest();
            };
            session.Awarded += (m, g) => earned.Enqueue((m, g));
            var medalButton = root.Q<Button>("medalButton");
            medalButton.Add(new Glyph(Glyph.Kind.Medal));
            medalButton.clicked += medals.Begin;
            session.World.MatchWon += _ => won = ended = true;
            session.World.ProjectFinished += (c, k, _) => launched |= k == Project.Space && c == session.Player;
            session.World.CountryFell += country =>
            {
                ended |= country == session.Player;
                if (country == session.Player) ShowResult("ELENDİN", session.World.Scenario == Scenario.GreatWar ? "Başkentin düştü" : session.World.Plan == null && !session.World.WasReborn(country) ? "Halkın ayaklanırsa geri dönersin" : "Son eyaletini kaybettin", country);
            };

            if (session.WithFriends)
            {
                next = -1;
                LookHome();
                hud.Restart();
                Close();
            }
            else if (next >= 0)
            {
                session.Begin(next, Level, nextSlot);
                next = -1;
                LookHome();
                hud.Restart();
                Close();
                if (FirstMatch.Wanted) hud.Teach();
            }
            else
            {
                if (session.Playing) LookHome();
                bool go = straight && session.Playing, list = toSaves;
                straight = toSaves = false;
                if (go) Close();
                else
                {
                    Open();
                    if (list && page == MainPage) Show(saves.Page);
                }
                won = session.Playing && session.World.Winner >= 0;
            }
        }

        void OnDestroy()
        {
            Account.Changed -= OnAccount;
            Online.Changed -= ShowAlerts;
            friends?.Dispose();
            lobbies?.Dispose();
            account?.Dispose();
        }

        void ShowAlerts()
        {
            var badge = root.Q<Label>("friendsBadge");
            badge.text = Online.Alerts.ToString();
            UiParts.Show(badge, Online.Alerts > 0);
            int people = Online.Now == Online.State.On ? Online.Lobbies?.players ?? 0 : 0;
            root.Q<Label>("lobbyPeople").text = people > 0 ? $"{people} oyuncu" : "Herkese açık";
            UiParts.Show(root.Q("lobbyDot"), people > 0);
        }

        /// <summary>Back to the title screen, and out of a match with friends.</summary>
        void LeaveFriends()
        {
            if (!session.WithFriends)
            {
                Show(MainPage);
                return;
            }
            Online.Close();
            GameSession.Reload();
        }

        void Show(VisualElement page) => Show(System.Array.IndexOf(pages, page));

        void OnAccount()
        {
            if (Account.Other == null) return;
            // Also in the middle of a match: what is played before the choice may be thrown away by it.
            if (!IsOpen && !session.WithFriends) Open();
            else if (IsOpen && page == MainPage) Show(AccountPageIndex);
        }

        // ---- Saves ----

        /// <summary>To the countries, or to the saves when one has to go first.</summary>
        void NewMatch()
        {
            if (SaveFile.Free() >= 0) NewIn(SaveFile.Free()); else Show(saves.Page);
        }

        void NewIn(int slot)
        {
            (nextSlot, before) = (slot, page);
            Show(1);
        }

        void PlaySave(int slot)
        {
            if (session.Playing && !session.WithFriends && slot == session.Slot)
            {
                Continue();
                return;
            }
            session.Save();
            session.Drop();
            if (session.WithFriends) Online.Close();
            SaveFile.Slot = slot;
            straight = true;
            GameSession.Reload();
        }

        void LoadSaves()
        {
            toSaves = true;
            Load();
        }

        /// <summary>The files are not what they were: starts again from them.</summary>
        void Load()
        {
            session.Drop();
            GameSession.Reload();
        }

        // Coming back: another device may have gone on. On the way out nothing can be sent any more, see CloudClock.
        void OnApplicationPause(bool paused)
        {
            if (!paused) account?.Sync();
        }

        void ShowWinner()
        {
            var w = session.World;
            bool won = w.HasWon(session.Player);
            ShowResult(won ? "ZAFER" : "YENİLDİN", ScenarioText.Ending(w, session.Player, c => map.Data.countries[c].name), won ? session.Player : w.Winner);
        }

        /// <summary>The player's rocket rises; the clock of an own match waits for it.</summary>
        void Launch()
        {
            launched = false;
            int c = session.Player, site = session.World.SiteOf(c, Project.Space);
            if (site < 0) return;
            var p = map.Data.provinces[site];
            mapCamera.LookAt(new Vector2(p.x, p.y), 3);
            session.Paused = true;
            launch.Begin(c, map.Data.countries[c].name, session.World.Endless ? 0 : Balance.ProjectPoints, () => session.Paused = false);
        }

        /// <summary>Back to the map. A match that has been won goes on without an end.</summary>
        void Continue()
        {
            if (session.World.Winner >= 0 && !session.WithFriends)
            {
                session.World.Resume();
                session.Save();
            }
            Close();
        }

        /// <summary>The clock goes on once no page lies over the map.</summary>
        void Rest()
        {
            if (!medal.IsOpen && !medals.IsOpen && !launch.Running) session.Paused = IsOpen;
        }

        void LookHome()
        {
            foreach (var p in map.Data.provinces)
                if (p.capital && p.country == session.Player) mapCamera.LookAt(new Vector2(p.x, p.y), 7);
        }

        public static Difficulty Level
        {
            get => (Difficulty)PlayerPrefs.GetInt("zorluk", (int)Difficulty.Normal);
            set => PlayerPrefs.SetInt("zorluk", (int)value);
        }

        void FillLevels(VisualElement box)
        {
            for (int i = 0; i < Levels.Length; i++)
            {
                var level = (Difficulty)i;
                var button = new Button { text = Levels[i] };
                button.AddToClassList("level");
                button.EnableInClassList("level--on", Level == level);
                button.clicked += () =>
                {
                    Level = level;
                    foreach (var other in box.Children()) other.EnableInClassList("level--on", other == button);
                    // Easy matches may start with another income.
                    Choose(choice);
                };
                box.Add(button);
            }
        }

        void ShowResult(string title, string text, int flag)
        {
            Open();
            root.Q<Label>("resultTitle").text = title;
            root.Q<Label>("resultText").text = $"{text} · {session.ClockText()}";
            UiParts.SetPicture(root.Q("resultFlag"), art.Flag(flag));
            Standings.Fill(root.Q("resultList"), session, map.Data, art);
            // Someone who is out may go on watching the others, everybody else may play on.
            root.Q<Button>("resultMap").text = session.WithFriends && session.World.Winner >= 0 ? "HARİTAYA BAK" : session.World.HasFallen(session.Player) ? "İZLEMEYE DEVAM" : "OYNAMAYA DEVAM ET";
            root.Q<Button>("resultNew").text = session.WithFriends ? Online.Match != null && Online.Match.open ? "LOBİLER" : "SAVAŞLARIM" : SaveFile.Free() >= 0 ? "YENİ OYUN" : "KAYITLARIM";
            // Matches begun before the film was invented have no history to show.
            UiParts.Show(root.Q("resultFilm"), Film.Possible(session.World));
            sound.PlayResult(title == "ZAFER");
            Show(4);
        }

        static void Volume(Slider slider, float value, System.Action<float> set)
        {
            slider.SetValueWithoutNotify(value);
            slider.RegisterValueChangedCallback(e => set(e.newValue));
        }

        static void FillVisuals(VisualElement box)
        {
            Choice(box, "Grafik", Visuals.Quality, v => Visuals.Quality = v, "Düşük", "Orta", "Yüksek");
            Choice(box, "Akıcılık", Visuals.Rate < 60 ? 0 : 1, v => Visuals.Rate = v == 0 ? 30 : 60, "30 kare", "60 kare");
            Choice(box, "Duman ve ateş", Visuals.FullEffects ? 1 : 0, v => Visuals.FullEffects = v == 1, "Az", "Çok");
            Choice(box, "Gece ve gündüz", Visuals.Night ? 1 : 0, v => Visuals.Night = v == 1, "Kapalı", "Açık");
            Choice(box, "Ekran titremesi", Visuals.Shake ? 1 : 0, v => Visuals.Shake = v == 1, "Kapalı", "Açık");
        }

        /// <summary>A line with a name and buttons of which one is on.</summary>
        static void Choice(VisualElement box, string name, int now, System.Action<int> set, params string[] options)
        {
            var line = UiParts.Box(box, "option");
            UiParts.Text(line, name, "option-name");
            var buttons = new Button[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int n = i;
                buttons[i] = new Button { text = options[i], name = $"option{box.childCount}{i}" };
                buttons[i].AddToClassList("option-button");
                buttons[i].EnableInClassList("level--on", i == now);
                buttons[i].clicked += () =>
                {
                    set(n);
                    for (int k = 0; k < buttons.Length; k++) buttons[k].EnableInClassList("level--on", k == n);
                };
                line.Add(buttons[i]);
            }
        }

        /// <summary>The map the next match is played on.</summary>
        int ground = MatchMaps.Newest;
        MapData Ground => map.DataOf(ground);

        /// <summary>Two pictures to choose from: Europe, or the whole world. <see cref="MarkMap"/> says which one is chosen.</summary>
        internal static void FillMaps(VisualElement box, System.Func<int, MapData> dataOf, System.Action<int> choose)
        {
            foreach (var (number, title, middle, span) in new[] { (MatchMaps.Newest, "AVRUPA", new Vector2(3, -7), 44f), (MatchMaps.World, "DÜNYA", new Vector2(0, 9), 52f) })
            {
                var tile = new Button(() => choose(number)) { name = "map" + number };
                tile.AddToClassList("map-tile");
                var data = dataOf(number);
                var picture = new OwnerMap(data).Look(middle, span);
                picture.AddToClassList("map-tile-picture");
                tile.Add(picture);
                var texts = UiParts.Box(tile, "map-tile-texts");
                UiParts.Text(texts, title, "map-tile-name");
                UiParts.Text(texts, $"{System.Array.FindAll(data.countries, c => c.playable).Length} ülke · {data.provinces.Length} eyalet", "map-tile-info");
                box.Add(tile);
            }
        }

        internal static void MarkMap(VisualElement box, int number)
        {
            foreach (var tile in box.Children()) tile.EnableInClassList("map-tile--on", tile.name == "map" + number);
        }

        void FillCountries(VisualElement list)
        {
            list.Clear();
            var countries = Ground.countries;
            // Countries of the other map may not be on this one.
            int first = choice >= 0 ? choice : session.Player;
            if (first >= countries.Length || !countries[first].playable) first = System.Array.FindIndex(countries, c => c.playable);
            for (int i = 0; i < countries.Length; i++)
            {
                if (!countries[i].playable) continue;
                int country = i, provinces = 0;
                string capital = "";
                foreach (var p in Ground.provinces)
                {
                    if (p.country != i) continue;
                    provinces++;
                    if (p.capital) capital = p.name;
                }
                var tile = new Button();
                tile.AddToClassList("country");
                UiParts.Picture(tile, art.Flag(i), "country-flag");
                var texts = UiParts.Box(tile, "names");
                UiParts.Text(texts, countries[i].name, "country-name");
                UiParts.Text(texts, $"{capital} · {provinces} eyalet", "country-info");
                tile.clicked += () =>
                {
                    foreach (var other in list.Children()) other.EnableInClassList("country--on", other == tile);
                    Choose(country);
                };
                tile.EnableInClassList("country--on", i == first);
                list.Add(tile);
            }
            countryMap?.RemoveFromHierarchy();
            countryMap = new CountryMap(Ground);
            root.Q("detailMap").Add(countryMap);
            Choose(first);
        }

        void Choose(int country)
        {
            choice = country;
            var data = Ground;
            countryMap.Show(country);
            UiParts.SetPicture(root.Q("detailFlag"), art.Flag(country));
            root.Q<Label>("detailName").text = data.countries[country].name;
            var kinds = new int[Balance.ResourceCount];
            var rivals = root.Q("detailRivals");
            var neutrals = root.Q("detailNeutrals");
            rivals.Clear();
            neutrals.Clear();
            var met = new System.Collections.Generic.HashSet<int> { country };
            int count = 0;
            long area = 0;
            foreach (var p in data.provinces)
            {
                if (p.country != country) continue;
                count++;
                area += p.area;
                kinds[p.resource]++;
                foreach (int n in p.neighbors)
                {
                    int other = data.provinces[n].country;
                    if (met.Add(other)) UiParts.Picture(data.countries[other].playable ? rivals : neutrals, art.Flag(other), "detail-flag");
                }
            }
            if (rivals.childCount == 0) UiParts.Text(rivals, "Karadan yok, denizden gelebilirler", "detail-none");
            root.Q<Label>("detailInfo").text = $"{count} eyalet · {GameText.Number(area)} km²";
            var resources = root.Q("detailResources");
            resources.Clear();
            UiParts.Picture(resources, art.Of(Rules.Resource.Money), "yield-icon");
            UiParts.Text(resources, "+" + GameText.Number(Balance.CountryIncome(Rules.Resource.Money) * data.countries[country].ShareAt(Level)), "yield-text");
            for (int i = 0; i < kinds.Length; i++)
            {
                if (kinds[i] == 0) continue;
                UiParts.Picture(resources, art.Of((Rules.Resource)i), "yield-icon");
                UiParts.Text(resources, "×" + kinds[i], "yield-text");
            }
        }

        void FillHelp(VisualElement list)
        {
            foreach (var (icon, text) in new[]
            {
                (Icon.Money, "Eyaletlerin para, çelik, petrol ve asker üretir. Sanayi kurdukça gelir artar."),
                (Icon.Barracks, "Eyaletine dokun, kışla ya da tank fabrikası kur, sonra birlik yetiştir."),
                (Icon.War, "Karanlık ülkenin ordusunu göremezsin. Savaş ilan edince ortaya çıkar."),
                (Icon.Tank, "Orduna dokun, hedefe dokun, sonra Gönder'e bas. Parmağınla sürüklersen hemen yola çıkar. Düşmanla karşılaşınca her saat bir tur savaşılır."),
                (Icon.Manpower, $"Her birlik saatte {Balance.Upkeep:0} para bakım ister. Bir savaşta tarafın {Balance.CrowdFrom} birlikten sonrası çeyrek güçle vurur, {Balance.PressFrom} birliği geçerse kalabalıklaştıkça daha çok hasar yer."),
                (Icon.Barracks, $"Serbest oyunda ülkenin besleyebileceği kara birliği sınırlıdır: {Balance.ArmyBase:0} + her iki şehre 1 + her sanayi seviyesine {Balance.ArmyPerIndustry:0}. Uçak ve gemi sayılmaz. Şehir kaybedersen birliklerin dağılmaz, ama yenisi yetişmez."),
                (Icon.Oil, $"Yürüyen tank saatte {Balance.FuelOf(Rules.Unit.Tank):0}, uçan uçak {Balance.FuelOf(Rules.Unit.Plane):0}, giden savaş gemisi {Balance.FuelOf(Rules.Unit.Warship):0} petrol yakar. Petrol biterse uçak ve gemi yola çıkamaz."),
                (Icon.Ship, "Kıyıdan kıyıya ordu kendiliğinden gemiye biner: 2 saat biniş, denizde iki kat hasar."),
                (Icon.Plane, $"Hava üssündeki uçaklar {Balance.AirRange:0} km içindeki orduyu bir kez vurup döner. Başka üssüne dokunursan oraya taşınır."),
                (Icon.Peace, $"Savaş kazanan ordu rütbe alır: {Balance.WinsFor(1)} savaşta onbaşı, {Balance.WinsFor(2)} savaşta çavuş, {Balance.WinsFor(3)} savaşta başçavuş, en çok {RankText.Force(Balance.MostArmyRank)}. Yeni asker katılınca tecrübe biraz düşer."),
                (Icon.Crown, "Yaptıkların bütün maçlarda birikir ve madalya kazandırır. Madalyalar güç vermez, ana menüden bakarsın."),
                (Icon.Artillery, $"Topçu dururken {Balance.ShellRange:0} km içindeki en yakın düşmanı her saat vurur. Yakalanırsa zayıftır, yanına asker koy."),
                (Icon.Factory, "Sağ alttaki atoma dokun, araştırma başlat. Aynı anda bir tane sürer, biten gelişme bütün ülkende geçerli olur."),
                (Icon.AirDefence, "Hava savunması bulunduğu yerdeki orduları ve tesisi korur, uçakları bomba atmadan düşürür."),
                (Icon.Shipyard, "Tersane yalnız kıyı eyaletine kurulur. Yaralı gemi kendi limanında onarılır."),
                (Icon.Warship, $"Savaş gemisi denizde {Balance.FleetRange:0}, kıyıda {Balance.CoastRange:0} km içindeki düşmanı vurur. Denizde istediğin yerde bekler."),
                (Icon.Oil, $"Uçakla düşman şehrine dokunup petrol ya da çelik tesisini seç: geçen her uçak üretimi %{Balance.WreckPerPlane * 100:0} düşürür, en çok %{Balance.MostWreck * 100:0}. Tesis saatte %{Balance.RepairPerHour * 100:0.#} onarılır."),
                (Icon.Ship, $"Savaş gemisi düşman limanına {Balance.BlockadeRange:0} km'den yakın beklerse limanı kapatır: şehrin bütün geliri yarıya iner. Gemi gidince ya da batınca açılır."),
                (Icon.Fort, "Tahkimat savunanı korur. Yaralı ordu kendi toprağında yavaşça toparlanır."),
                (Icon.Capture, "Savunması kalmayan eyalet senin olur, tam verim için bir gün geçmesi gerekir."),
                (Icon.Alliance, "Barış ve ittifak için karşı tarafın kabul etmesi gerekir. İlk gün botlar saldırmaz."),
                (Icon.Crown, $"{Balance.VictoryProvinces} puana ilk ulaşan kazanır: her eyalet 1, biten her büyük proje {Balance.ProjectPoints} puan. {Balance.MatchLength / World.Day:0} oyun günü dolarsa en çok puanı olan kazanır. Maç bitince istersen süresiz devam edersin."),
                (Icon.Money, $"Ticaret: barışta olduğun bir ülkenin şehrine dokun, Ticaret yap de. İkiniz de saatte para alırsınız; uzak ve gelişmiş şehirler daha çok getirir. En çok {Balance.TradeRoutes} yolun olur. Savaş yolu bitirir, düşman gemisi yük gemini vurursa yol {Balance.TradePause:0} saat kapanır. Yakındaki savaş gemin onu korur."),
                (Icon.Industry, $"Büyük projeler: {Balance.ProjectCities} şehrinin sanayisini son seviyeye çıkar, sağdaki roketten nükleer santral, mega liman ve uzay üssünü sırayla kur. İlk ikisi gelir getirir, uydu bütün orduları gösterir. Şehri kaybeden projeyi ve puanını da kaybeder."),
                (Icon.Plane, "Uçakların ülkene giren düşmanı kendiliğinden vurur, düşecek üsten güvenli üsse kaçar. Düşen uçağı üssün kartından yenilersin."),
                (Icon.Hammer, $"Normal hızda saat gerçeğin {Balance.ClockRate:0} katı akar. Son eyaletini kaybeden elenir.")
            })
            {
                var row = UiParts.Box(list, "help");
                UiParts.Picture(row, art.Of(icon), "help-icon");
                UiParts.Text(row, text, "help-text");
            }
        }

        void Update()
        {
            if (launched && !IsOpen) Launch();
            if (won && !launch.Running)
            {
                won = false;
                ShowWinner();
            }
            if (ended)
            {
                ended = false;
                session.Tell();
            }
            if (earned.Count > 0 && !won && !launched && !launch.Running && !medal.IsOpen && !medals.IsOpen)
            {
                var (m, g) = earned.Dequeue();
                session.Paused = true;
                medal.Begin(m, g, true);
                sound.PlayResult(true);
            }
            medal?.Tick();
            launch?.Tick();
            if (!IsOpen && session.Cloud.Due(Time.unscaledTime)) account.Sync();
            if (film != null && film.Running) film.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f));
            else if (IsOpen) photo.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f));
            if (!IsOpen) return;
            friends.Tick();
            lobbies.Tick(page == MainPage);
        }

        void Show(int page)
        {
            this.page = page;
            friends.Opened(pages[page]);
            lobbies.Opened(pages[page]);
            if (pages[page] == saves.Page) saves.Fill();
            photo.Full = page != MainPage;
            if (page == MainPage) FillHome();
            for (int i = 0; i < pages.Length; i++)
            {
                UiParts.Show(pages[i], i == page);
                pages[i].RemoveFromClassList("menu-page--in");
            }
            // Next frame, so that the page slides in.
            pages[page].schedule.Execute(() => pages[page].AddToClassList("menu-page--in")).StartingIn(20);
        }

        void Open()
        {
            IsOpen = true;
            root.AddToClassList("in-menu");
            session.Paused = true;
            session.Save();
            UiParts.Show(menu, true);
            UiParts.Show(screen, false);
            Cover(true);
            if (session.WithFriends) Show(Online.Match != null && Online.Match.open ? lobbies.List : friends.Matches);
            else Show(Account.Other != null ? AccountPageIndex : MainPage);
            account.Sync();
        }

        /// <summary>The map rests under the menu. Its camera stays on, or nothing would clear the screen.</summary>
        void Cover(bool covered)
        {
            var camera = mapCamera.GetComponent<Camera>();
            camera.enabled = true;
            camera.cullingMask = covered ? 0 : mapLayers;
        }

        /// <summary>The match on the screen, and what is behind the doors.</summary>
        void FillHome()
        {
            bool on = session.Playing;
            int kept = 0, player = session.Player;
            for (int i = 0; i < SaveFile.Slots; i++) if (SaveFile.Exists(i)) kept++;
            root.Q("match").EnableInClassList("match--none", !on);
            root.Q<Label>("resumeText").text = on ? "DEVAM ET" : "SAVAŞA BAŞLA";
            root.Q<Label>("newInfo").text = SaveFile.Free() < 0 ? "Kayıt yeri dolu" : "Avrupa · Dünya";
            root.Q<Label>("savesInfo").text = kept == 0 ? "Boş" : $"{kept} / {SaveFile.Slots} dolu";
            var world = session.World;
            var generals = on ? world.GeneralsOf(player) : new List<General>();
            me.Set(generals.Count > 0 ? generals[0].Kind : GeneralKind.Celik, new Look(Mood.Calm), 31 * FacePaint.K, -1);
            if (!on)
            {
                root.Q<Label>("matchName").text = kept == 0 ? "İlk savaşın" : "Yeni savaş";
                root.Q<Label>("matchDay").text = kept == 0 && FirstMatch.Wanted ? "Ülkeni ve generalini seç. Rehber ilk fethine kadar yanında." : "Ülkeni ve generalini seç.";
                return;
            }
            var home = Vector2.zero;
            foreach (var p in map.Data.provinces) if (p.capital && p.country == player) home = new Vector2(p.x, p.y);
            matchMap.Look(home, 14).Own(world.OwnerOf);
            UiParts.SetPicture(root.Q("matchFlag"), art.Flag(player));
            root.Q<Label>("matchName").text = map.Data.countries[player].name;
            root.Q<Label>("matchDay").text = session.ClockText();
            int own = ScenarioText.Points(world, player), goal = world.Endless ? world.ProvinceCount : Balance.VictoryProvinces, place = 1;
            for (int c = 0; c < map.Data.countries.Length; c++) if (ScenarioText.Points(world, c) > own) place++;
            root.Q<Label>("matchCount").text = world.Winner >= 0 && !world.Endless ? world.Winner == player ? "Kazandın" : $"{map.Data.countries[world.Winner].name} kazandı" : $"{own} / {goal} {ScenarioText.Unit(world)}, {place}. sıra";
            root.Q("matchFill").style.width = Length.Percent(Mathf.Clamp01((float)own / goal) * 100);
        }

        void PlayFilm()
        {
            if (film == null)
            {
                film = new WarFilm(root, session, map, art, sound, mapShader, mapCamera.GetComponent<Camera>());
                film.Closed += () =>
                {
                    UiParts.Show(menu, true);
                    Cover(true);
                };
            }
            UiParts.Show(menu, false);
            film.Play();
        }

        void Close()
        {
            IsOpen = false;
            friends.Opened(null);
            lobbies.Opened(null);
            root.RemoveFromClassList("in-menu");
            session.Paused = false;
            Cover(false);
            UiParts.Show(menu, false);
            UiParts.Show(screen, true);
        }

        void Begin(int country, int slot)
        {
            // The match on the screen stays in its own save.
            session.Save();
            session.Drop();
            (next, nextSlot, NextMap) = (country, slot, ground);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
