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
        /// <summary>A new match is about to begin, so the saved one is not wanted.</summary>
        public static bool Starting => next >= 0;
        /// <summary>Real seconds between two copies to the cloud while a match runs.</summary>
        const float CloudEvery = 180;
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
        /// <summary>Made when the menu first opens; a new match starts without it.</summary>
        MenuMap scene;
        /// <summary>Made when it is first watched.</summary>
        WarFilm film;
        MenuShade shade;
        CountryMap countryMap;
        AccountPage account;
        float nextCloud;
        int page;
        VisualElement root;
        int choice = -1;
        /// <summary>The player has been told that a running match will be lost.</summary>
        bool warned;
        bool won;

        /// <summary>The menu covers the map.</summary>
        public bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => next = -1;

        void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            screen = root.Q("screen");
            menu = root.Q("menu");
            pages = new[] { root.Q("menuMain"), root.Q("menuCountries"), root.Q("menuSettings"), root.Q("menuHelp"), root.Q("menuResult"), root.Q("menuAccount") };
            account = new AccountPage(root, session, map.Data, art, Restore);
            Account.Changed += OnAccount;
            root.Q<Button>("accountButton").clicked += () => Show(AccountPageIndex);
            root.Q<Button>("accountBack").clicked += () => Show(MainPage);
            shade = new MenuShade();
            menu.Insert(0, shade);
            resume = root.Q<Button>("resumeButton");
            resume.Add(new PlayMark());
            root.Q<Label>("newInfo").text = $"{System.Array.FindAll(map.Data.countries, c => c.playable).Length} ülke";
            start = root.Q<Button>("startButton");
            resume.clicked += Continue;
            start.clicked += StartChosen;
            root.Q<Button>("newButton").clicked += () => Show(1);
            root.Q<Button>("settingsButton").clicked += () => Show(2);
            root.Q<Button>("helpButton").clicked += () => Show(3);
            root.Q<Button>("helpBack").clicked += () => Show(0);
            root.Q<Button>("helpGuide").clicked += () =>
            {
                FirstMatch.Wanted = true;
                Show(1);
            };
            FillHelp(root.Q("helpList"));
            root.Q<Button>("countriesBack").clicked += () => Show(0);
            root.Q<Button>("settingsBack").clicked += () => Show(0);
            var open = root.Q<Button>("menuButton");
            for (int i = 0; i < 3; i++) UiParts.Box(open, "menu-bar");
            open.clicked += Open;
            Volume(root.Q<Slider>("musicSlider"), sound.Music, v => sound.Music = v);
            Volume(root.Q<Slider>("effectSlider"), sound.Effects, v => sound.Effects = v);
            FillCountries(root.Q("countryList"));
            FillLevels(root.Q("levels"));
            root.Q<Button>("resultMap").clicked += Continue;
            root.Q<Button>("resultFilm").clicked += PlayFilm;
            root.Q<Button>("resultNew").clicked += () => Show(1);
            // Shown from Update: the event comes in the middle of a step, too early to save the match.
            session.World.MatchWon += _ => won = true;
            session.World.CountryFell += country =>
            {
                if (country == session.Player) ShowResult("ELENDİN", "Son eyaletini kaybettin", country);
            };

            if (next >= 0)
            {
                session.Begin(next, Level);
                next = -1;
                LookHome();
                hud.Restart();
                Close();
                if (FirstMatch.Wanted) hud.Teach();
            }
            else
            {
                if (session.Playing) LookHome();
                Open();
                won = session.Playing && session.World.Winner >= 0;
            }
        }

        void OnDestroy()
        {
            Account.Changed -= OnAccount;
            account?.Dispose();
        }

        void OnAccount()
        {
            if (Account.Other != null && IsOpen && page == MainPage) Show(AccountPageIndex);
        }

        /// <summary>Goes on with the match of another device.</summary>
        void Restore(byte[] save)
        {
            session.Drop();
            SaveFile.Write(save);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // Leaving: the copy goes up. Coming back: another device may have gone on.
        void OnApplicationPause(bool paused) => account?.Sync();

        void ShowWinner()
        {
            int winner = session.World.Winner;
            ShowResult(winner == session.Player ? "ZAFER" : "YENİLDİN", map.Data.countries[winner].name + (session.World.CountProvinces(winner) >= Balance.VictoryProvinces ? $" {Balance.VictoryProvinces} eyalete ulaştı" : " süre dolunca en büyük ülkeydi"), winner);
        }

        /// <summary>Back to the map. A match that has been won goes on without an end.</summary>
        void Continue()
        {
            if (session.World.Winner >= 0)
            {
                session.World.Resume();
                session.Save();
            }
            Close();
        }

        void LookHome()
        {
            foreach (var p in map.Data.provinces)
                if (p.capital && p.country == session.Player) mapCamera.LookAt(new Vector2(p.x, p.y), 7);
        }

        /// <summary>Only one match is kept, so starting over a running one takes a second tap.</summary>
        void StartChosen()
        {
            if (session.Playing && session.World.Winner < 0 && !session.World.HasFallen(session.Player) && !warned)
            {
                warned = true;
                start.text = "ESKİ MAÇ SİLİNSİN";
                start.AddToClassList("menu-item--warn");
                return;
            }
            Begin(choice);
        }

        static Difficulty Level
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
            root.Q<Button>("resultMap").text = session.World.HasFallen(session.Player) ? "İZLEMEYE DEVAM" : "OYNAMAYA DEVAM ET";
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

        void FillCountries(VisualElement list)
        {
            var countries = map.Data.countries;
            for (int i = 0; i < countries.Length; i++)
            {
                if (!countries[i].playable) continue;
                int country = i, provinces = 0;
                string capital = "";
                foreach (var p in map.Data.provinces)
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
                tile.EnableInClassList("country--on", i == session.Player);
                list.Add(tile);
            }
            countryMap = new CountryMap(map.Data);
            root.Q("detailMap").Add(countryMap);
            Choose(session.Player);
        }

        void Choose(int country)
        {
            choice = country;
            var data = map.Data;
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
            UiParts.Text(resources, "+" + GameText.Number(Balance.CountryIncome(Rules.Resource.Money) * data.countries[country].Share), "yield-text");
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
                (Icon.Tank, "Orduna dokun, sonra hedefe dokun. Düşmanla karşılaşınca her saat bir tur savaşılır."),
                (Icon.Manpower, $"Her birlik saatte {Balance.Upkeep:0} para bakım ister. Bir savaşta tarafın {Balance.CrowdFrom} birlikten sonrası çeyrek güçle vurur."),
                (Icon.Ship, "Kıyıdan kıyıya ordu kendiliğinden gemiye biner: 2 saat biniş, denizde iki kat hasar."),
                (Icon.Plane, $"Hava üssündeki uçaklar {Balance.AirRange:0} km içindeki orduyu bir kez vurup döner. Başka üssüne dokunursan oraya taşınır."),
                (Icon.Artillery, $"Topçu dururken {Balance.ShellRange:0} km içindeki en yakın düşmanı her saat vurur. Yakalanırsa zayıftır, yanına asker koy."),
                (Icon.Factory, "Sağ alttaki atoma dokun, araştırma başlat. Aynı anda bir tane sürer, biten gelişme bütün ülkende geçerli olur."),
                (Icon.AirDefence, "Hava savunması bulunduğu yerdeki orduları korur, uçakları bomba atmadan düşürür."),
                (Icon.Shipyard, "Tersane yalnız kıyı eyaletine kurulur. Yaralı gemi kendi limanında onarılır."),
                (Icon.Warship, $"Savaş gemisi denizde {Balance.FleetRange:0}, kıyıda {Balance.CoastRange:0} km içindeki düşmanı vurur. Denizde istediğin yerde bekler."),
                (Icon.Fort, "Tahkimat savunanı korur. Yaralı ordu kendi toprağında yavaşça toparlanır."),
                (Icon.Capture, "Savunması kalmayan eyalet senin olur, tam verim için bir gün geçmesi gerekir."),
                (Icon.Alliance, "Barış ve ittifak için karşı tarafın kabul etmesi gerekir. İlk gün botlar saldırmaz."),
                (Icon.Crown, $"{Balance.VictoryProvinces} eyalete ilk ulaşan kazanır. {Balance.MatchLength / World.Day:0} oyun günü dolarsa en büyük ülke kazanır. Maç bitince istersen süresiz devam edersin."),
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
            if (won)
            {
                won = false;
                ShowWinner();
            }
            if (Time.unscaledTime >= nextCloud)
            {
                nextCloud = Time.unscaledTime + CloudEvery;
                if (!IsOpen) account.Sync();
            }
            if (film != null && film.Running) film.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f));
            else if (IsOpen) scene.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f));
        }

        void Show(int page)
        {
            this.page = page;
            warned = false;
            shade.Full = page != 0;
            start.text = "SAVAŞA BAŞLA";
            start.RemoveFromClassList("menu-item--warn");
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
            session.Paused = true;
            session.Save();
            UiParts.Show(menu, true);
            UiParts.Show(screen, false);
            UiParts.Show(resume, session.Playing);
            root.Q("newButton").EnableInClassList("line--first", !session.Playing);
            if (session.Playing)
            {
                int own = session.World.CountProvinces(session.Player);
                UiParts.SetPicture(root.Q("resumeFlag"), art.Flag(session.Player));
                root.Q<Label>("resumeInfo").text = $"{map.Data.countries[session.Player].name} · {session.DayText()}\n{own} / {session.Goal} eyalet";
                root.Q("resumeFill").style.width = Length.Percent(Mathf.Clamp01((float)own / session.Goal) * 100);
            }
            scene ??= new MenuMap(map.Data, session, art, sound, mapShader, mapCamera.GetComponent<Camera>());
            scene.Show(true);
            Show(Account.Other != null ? AccountPageIndex : MainPage);
            account.Sync();
        }

        void PlayFilm()
        {
            if (film == null)
            {
                film = new WarFilm(root, session, map, art, sound, mapShader, mapCamera.GetComponent<Camera>());
                film.Closed += () =>
                {
                    UiParts.Show(menu, true);
                    scene.Show(true);
                };
            }
            scene.Show(false);
            UiParts.Show(menu, false);
            film.Play();
        }

        void Close()
        {
            IsOpen = false;
            session.Paused = false;
            scene?.Show(false);
            UiParts.Show(menu, false);
            UiParts.Show(screen, true);
        }

        static void Begin(int country)
        {
            next = country;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
