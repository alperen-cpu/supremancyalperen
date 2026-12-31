using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Clock and resource bars, province card, event log and the temporary test buttons.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameHud : MonoBehaviour
    {
        const float LogSeconds = 6, AlarmSeconds = 14, RefreshSeconds = .2f;
        static readonly (string button, float speed)[] Speeds = { ("pause", 0), ("speed1", (float)Balance.ClockRate), ("speed60", 60), ("speed3600", 3600) };

        [SerializeField] GameSession session;
        [SerializeField] MapView map;
        [SerializeField] MapCamera mapCamera;
        [SerializeField] GameArt art;
        [SerializeField] GameAudio sound;

        readonly List<(VisualElement line, float until)> log = new();
        readonly HashSet<Battle> ownBattles = new();
        readonly Label[] yields = new Label[Balance.ResourceCount];
        VisualElement root, screen, menuSafe, card, flag, playerFlag, logBox, occupation, coreFlag, occupationFill;
        Label clock, playerName, title, country;
        Button war, peace, alliance;
        InciteCard incite;
        Label score, rankingTime;
        VisualElement scoreGlow, scoreIcon, mission;
        string shownMission;
        bool lastDay;
        /// <summary>How many of <see cref="Alarms"/> have been raised for a country.</summary>
        int[] alarmed;
        /// <summary>Provinces at which everybody hears that a country is about to win.</summary>
        static readonly int[] Alarms = { Balance.VictoryProvinces - 10, Balance.VictoryProvinces - 5 };
        VisualElement ranking, rankingList, dockBox;
        OfferPanel offers;
        ResourceBar resources;
        VisualElement budget;
        CityPanel city;
        ArmyPanel army;
        AirPanel air;
        OrderDrag drag;
        /// <summary>A tapped order that waits for the player's word, and the card that asks.</summary>
        OrderDrag plan;
        OrderCard orderCard;
        WorksPlates plates;
        CitiesPage cities;
        ProjectsPage projects;
        RocketAlarm rockets;
        GeneralDock dock;
        GeneralChoice choice;
        GeneralBanner banner;
        RevoltBanner risen;
        RankBand ranks;
        /// <summary>Own cities the player has been told about.</summary>
        readonly HashSet<int> restless = new();
        FirstMatch guide;
        ResearchPanel research;
        ResearchButton researchButton;
        ResearchBanner researchBanner;
        /// <summary>Only in a match with friends.</summary>
        FriendHud friends;
        TradeHud trades;
        Compass compass;
        VisualElement[] sheets;
        Rect safeArea;
        float nextRefresh;
        int selected = -1;

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.Query<Button>(className: "close").ForEach(b => UiParts.Cross(b));
            root.pickingMode = PickingMode.Ignore;
            screen = root.Q("screen");
            menuSafe = root.Q("menuSafe");
            dockBox = root.Q("dock");
            card = root.Q("card");
            flag = root.Q("flag");
            playerFlag = root.Q("playerFlag");
            occupation = root.Q("occupation");
            coreFlag = root.Q("coreFlag");
            occupationFill = root.Q("occupationFill");
            logBox = root.Q("log");
            clock = root.Q<Label>("clock");
            playerName = root.Q<Label>("playerName");
            title = root.Q<Label>("title");
            country = root.Q<Label>("country");
            var yieldBox = root.Q("yields");
            for (int i = 0; i < yields.Length; i++)
            {
                var row = UiParts.Box(yieldBox, "cost");
                UiParts.Picture(row, art.Of((Rules.Resource)i), "yield-icon");
                yields[i] = UiParts.Text(row, "", "yield-text");
            }
            war = Bind("warButton", Icon.War, DeclareWar);
            peace = Bind("peaceButton", Icon.Peace, OnPeaceButton);
            alliance = Bind("allianceButton", Icon.Alliance, () => Propose(Relation.Alliance));
            incite = new InciteCard(card, session, map.Data, art, result =>
            {
                Told(result);
                nextRefresh = 0;
            });
            Bind("closeButton", () => Select(-1));
            var scoreButton = Bind("scoreButton", ToggleRanking);
            scoreIcon = UiParts.Picture(scoreButton, art.Of(Icon.Crown), "score-icon");
            score = UiParts.Text(scoreButton, "", "score-text");
            scoreGlow = UiParts.Box(scoreButton, "score-glow");
            scoreGlow.pickingMode = PickingMode.Ignore;
            scoreGlow.SendToBack();
            ranking = root.Q("ranking");
            rankingList = root.Q("rankingList");
            rankingTime = root.Q<Label>("rankingTime");
            Bind("rankingClose", ToggleRanking);
            UiParts.Show(ranking, false);
            offers = new OfferPanel(root.Q("offers"), session, art, Told);
            resources = new ResourceBar(root, session, art, ToggleBudget);
            budget = root.Q("budget");
            Bind("budgetClose", ToggleBudget);
            UiParts.Show(budget, false);
            city = new CityPanel(root, session, map.Data, art, sound, SelectAir, () => Select(-1));
            army = new ArmyPanel(root, session, map.Data, art, () => SelectArmy(null), Select, Recall);
            air = new AirPanel(root, session, map.Data, art, () => SelectAir(-1), Recall);
            for (int i = 0; i < Speeds.Length; i++)
            {
                var (id, speed) = Speeds[i];
                Bind(id, () => SetSpeed(speed)).Add(new SpeedIcon(i));
            }
            var aim = new OrderBox(root, art);
            researchButton = new ResearchButton(root, session, art, OpenResearch);
            orderCard = new OrderCard(root, art, GivePlan, OpenPlanned, DropPlan, Prefer);
            plates = new WorksPlates(root, session, map, mapCamera.GetComponent<Camera>(), art);
            sheets = new[] { card, city.Box, root.Q("armyCard"), root.Q("airCard"), orderCard.Box };
            cities = new CitiesPage(root, session, map.Data, art, sound, GoTo);
            projects = new ProjectsPage(root, session, map.Data, art, sound, p =>
            {
                var at = map.Data.provinces[p];
                mapCamera.LookAt(new Vector2(at.x, at.y), 3);
            });
            trades = new TradeHud(root, card, logBox, session, map, mapCamera.GetComponent<Camera>(), art, sound, Alarm, Told);
            rockets = new RocketAlarm(root, session, map, mapCamera.GetComponent<Camera>(), art);
            banner = new GeneralBanner(root, map, art);
            risen = new RevoltBanner(root, art);
            ranks = new RankBand(root, art);
            choice = new GeneralChoice(root, session, art, sound);
            compass = new Compass(() => { sound.PlayPanel(); mapCamera.North(); });
            var offerBox = root.Q("offers");
            offerBox.parent.Insert(offerBox.parent.IndexOf(offerBox), compass);
            dock = new GeneralDock(root, session, map, mapCamera, art, sound, aim) { Arriving = g => g == choice.Coming };
            choice.PlaceOf = dock.PlaceOf;
            guide = new FirstMatch(this, root, session, map, mapCamera, dock, choice, city, sound);
            dock.May = guide.MayGive;
            research = new ResearchPanel(root, session, art, sound);
            researchBanner = new ResearchBanner(root, art);
            drag = new OrderDrag(session, map, aim)
            {
                Taken = () => { cities.Close(); projects.Close(); Select(-1); },
                March = (a, target, units) => { if (guide.MayMarch(a, target)) Send(a, target, units, false); },
                Sail = (fleet, point, ships) => Steer(fleet, point, ships, false),
                Strike = Strike,
                Wreck = Wreck,
                Transfer = Transfer,
                Refused = OnRefused
            };
            plan = new OrderDrag(session, map, orderCard.Verdict)
            {
                March = (a, target, units) => Send(a, target, units, true),
                Sail = (fleet, point, ships) => Steer(fleet, point, ships, true),
                Strike = Strike,
                Wreck = Wreck,
                Transfer = Transfer
            };
            mapCamera.Grab = at => guide.MayGrab && drag.Take(at, mapCamera.Zoom, a => a == army.Army ? (int[])army.Send.Clone() : null, p => p == air.Base ? air.Count : session.World.PlanesReady(p));
            mapCamera.Dropped += OnDropped;
            mapCamera.Released += drag.Cancel;
            mapCamera.Tapped += OnTapped;
            mapCamera.IsOverUI = IsOver;
        }

        void Start()
        {
            session.World.RelationChanged += OnRelation;
            session.World.ProvinceCaptured += OnCaptured;
            session.World.ProvinceIntegrated += OnIntegrated;
            session.World.ProvinceChanged += OnChanged;
            session.World.BuildingFinished += OnBuilt;
            session.World.UnitFinished += OnTrained;
            session.World.BattleStarted += OnBattle;
            session.World.BattleEnded += OnBattleOver;
            session.World.ArmyMerged += OnMerged;
            session.World.ArmyDestroyed += OnDestroyed;
            session.World.OfferMade += OnOffer;
            session.World.OfferAnswered += OnAnswer;
            session.World.OffersChanged += OnOffers;
            session.World.BidsChanged += OnOffers;
            session.World.CountryFell += OnFell;
            session.World.AirStruck += OnStrike;
            session.World.WorksStruck += OnWrecked;
            session.World.PlanesFled += OnFled;
            session.World.ProjectStarted += OnProject;
            session.World.ProjectFinished += OnProjectDone;
            session.World.ProjectLost += OnProjectLost;
            session.World.BlockadeChanged += OnBlockade;
            session.World.RevoltStarted += OnRevolt;
            session.World.Incited += OnIncited;
            session.World.AgentCaught += OnAgentCaught;
            session.World.RevoltEnded += OnRevoltOver;
            session.World.CountryRose += OnRose;
            session.World.GeneralPromoted += OnPromoted;
            session.World.ArmyPromoted += OnRanked;
            session.World.GeneralWounded += OnWounded;
            session.World.ResearchFinished += OnResearched;
            map.Conquests.Counted += OnCounted;
            SetSpeed(session.Speed);
            if (session.WithFriends) friends = new FriendHud(this, root, session, map, mapCamera, art, sound);
            session.World.WaveCame += OnWave;
            session.World.OilHeld += OnOil;
            UiParts.SetPicture(scoreIcon, art.Of(ScenarioText.ScoreIcon(session.World)));
            mission = new VisualElement { pickingMode = PickingMode.Ignore };
            mission.AddToClassList("log-line");
            mission.AddToClassList("mission");
            logBox.Insert(0, mission);
            offers.Refresh();
            Refresh();
        }

        // ---- Scenarios ----

        /// <summary>The line that stays: when the next attack comes, or who is about to win with oil.</summary>
        void ShowMission()
        {
            var w = session.World;
            int holder = -1;
            string text = "";
            if (w.Winner < 0 && w.Scenario == Scenario.LastStand)
                text = w.WaveLeft >= 0 ? $"{w.Waves + 1}. saldırı {GameText.Duration(w.WaveLeft)} sonra" : $"Son saldırı geldi, {GameText.Duration(w.MatchLeft)} dayan";
            if (w.Winner < 0 && w.Scenario == Scenario.Oil)
                for (int c = 0; c < w.CountryCount; c++)
                    if (w.HoldLeft(c) >= 0)
                    {
                        holder = c;
                        text = c == session.Player ? $"Zafere {GameText.Duration(w.HoldLeft(c))}" : $"{Name(c)} {GameText.Duration(w.HoldLeft(c))} sonra kazanır";
                    }
            if (w.Winner < 0 && w.HasProjects)
                for (int c = 0; c < w.CountryCount; c++)
                    if (w.LaunchLeft(c) is >= 0 and var left && (holder < 0 || left < w.LaunchLeft(holder)))
                    {
                        holder = c;
                        text = c == session.Player ? $"Fırlatışa {ProjectText.Left(w, c)}" : $"{Name(c)} {ProjectText.Left(w, c)} sonra uydu fırlatır";
                    }
            UiParts.Show(mission, text.Length > 0);
            if (text == shownMission) return;
            shownMission = text;
            mission.Clear();
            UiParts.Picture(mission, art.Of(w.Scenario == Scenario.Oil ? Icon.Oil : w.HasProjects ? Icon.Crown : Icon.War), "log-icon");
            if (holder >= 0) UiParts.Picture(mission, art.Flag(holder), "log-flag");
            UiParts.Text(mission, text, "log-text");
            mission.EnableInClassList("mission--bad", holder >= 0 && holder != session.Player);
        }

        void OnWave(int wave)
        {
            Alarm(Icon.War, -1, $"{wave}. saldırı geldi", true);
            Refresh();
        }

        void OnOil(int who, bool held)
        {
            bool own = who == session.Player;
            if (held) Alarm(Icon.Oil, who, own ? $"{Balance.OilGoal} petrol şehri senin, bir gün koru" : $"{Name(who)} {Balance.OilGoal} petrol şehrini aldı", !own);
            else if (session.World.Winner < 0) Alarm(Icon.Oil, who, own ? "Petrol şehrini kaybettin, sayım durdu" : $"{Name(who)} sayımı durdu", false);
            nextRefresh = 0;
        }

        void Alarm(Icon icon, int who, string text, bool danger)
        {
            Warn(icon, who, text);
            var (line, _) = log[^1];
            line.AddToClassList("log-line--alarm");
            line.EnableInClassList("log-line--close", danger);
            log[^1] = (line, Time.unscaledTime + AlarmSeconds);
            if (danger) sound.PlayHorn();
        }

        /// <summary>The count of provinces lights up as the new flag reaches the top.</summary>
        void OnCounted(bool won)
        {
            nextRefresh = 0;
            scoreGlow.EnableInClassList("score-glow--lost", !won);
            scoreGlow.AddToClassList("score-glow--on");
            scoreGlow.schedule.Execute(() => scoreGlow.RemoveFromClassList("score-glow--on")).StartingIn(60);
        }

        /// <summary>Takes a beginner by the hand; the match has just begun.</summary>
        public void Teach() => guide.Begin();
        /// <summary>The province whose card is open, or -1.</summary>
        public int Selected => selected;
        public Rect WarBounds => war.worldBound;

        /// <summary>The player took over another country.</summary>
        public void Restart()
        {
            SelectArmy(null);
            Select(-1);
            research.Hide();
            cities.Close();
            projects.Close();
        }

        void OnDisable()
        {
            mapCamera.Tapped -= OnTapped;
            mapCamera.IsOverUI = null;
            mapCamera.Grab = null;
            mapCamera.Dropped -= OnDropped;
            mapCamera.Released -= drag.Cancel;
        }

        void OnDestroy()
        {
            friends?.Dispose();
            if (session == null || session.World == null) return;
            session.World.RelationChanged -= OnRelation;
            session.World.ProvinceCaptured -= OnCaptured;
            session.World.ProvinceIntegrated -= OnIntegrated;
            session.World.ProvinceChanged -= OnChanged;
            session.World.BuildingFinished -= OnBuilt;
            session.World.UnitFinished -= OnTrained;
            session.World.BattleStarted -= OnBattle;
            session.World.BattleEnded -= OnBattleOver;
            session.World.ArmyMerged -= OnMerged;
            session.World.ArmyDestroyed -= OnDestroyed;
            session.World.OfferMade -= OnOffer;
            session.World.OfferAnswered -= OnAnswer;
            session.World.OffersChanged -= OnOffers;
            session.World.BidsChanged -= OnOffers;
            trades.Dispose();
            session.World.CountryFell -= OnFell;
            session.World.AirStruck -= OnStrike;
            session.World.WorksStruck -= OnWrecked;
            session.World.PlanesFled -= OnFled;
            session.World.ProjectStarted -= OnProject;
            session.World.ProjectFinished -= OnProjectDone;
            session.World.ProjectLost -= OnProjectLost;
            session.World.BlockadeChanged -= OnBlockade;
            session.World.RevoltStarted -= OnRevolt;
            session.World.Incited -= OnIncited;
            session.World.AgentCaught -= OnAgentCaught;
            session.World.RevoltEnded -= OnRevoltOver;
            session.World.CountryRose -= OnRose;
            session.World.GeneralPromoted -= OnPromoted;
            session.World.ArmyPromoted -= OnRanked;
            session.World.GeneralWounded -= OnWounded;
            session.World.ResearchFinished -= OnResearched;
            session.World.WaveCame -= OnWave;
            session.World.OilHeld -= OnOil;
            if (map) map.Conquests.Counted -= OnCounted;
        }

        int Owner => session.World.OwnerOf(selected);

        Button Bind(string id, Action action)
        {
            var button = root.Q<Button>(id);
            button.clicked += action;
            return button;
        }

        Button Bind(string id, Icon icon, Action action)
        {
            var button = Bind(id, action);
            button.Insert(0, UiParts.Picture(null, art.Of(icon), "action-icon"));
            return button;
        }

        void Update()
        {
            clock.text = session.ClockText();
            city.Tick();
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + RefreshSeconds;
                resources.Refresh();
                city.Refresh();
                army.Refresh();
                if (air.Base >= 0 && session.World.OwnerOf(air.Base) != session.Player) SelectAir(-1);
                air.Refresh();
                if (air.Landed is var home and >= 0) SelectAir(home);
                score.text = ScenarioText.Score(session.World, session.Player, map.Conquests.Pending);
                ShowMission();
                if (ranking.style.display == DisplayStyle.Flex) Standings.Fill(rankingList, session, map.Data, art);
                double left = session.World.MatchLeft;
                rankingTime.text = session.World.Winner >= 0 ? "Maç bitti" : session.World.Endless ? $"Maçı {map.Data.countries[session.World.Champion].name} kazandı · Süresiz oyun" : ScenarioText.Aim(session.World);
                if (!lastDay && left <= World.Day && session.World.Winner < 0 && !session.World.Endless)
                {
                    lastDay = true;
                    Warn(Icon.Crown, -1, ScenarioText.LastDay(session.World.Scenario));
                }
                if (session.Playing && !session.Paused)
                {
                    WatchLeaders();
                    WatchPeople();
                }
                RefreshInfo();
            }
            for (int i = log.Count - 1; i >= 0; i--)
            {
                if (log[i].until >= Time.unscaledTime) continue;
                log[i].line.RemoveFromHierarchy();
                log.RemoveAt(i);
            }
            if (safeArea != Screen.safeArea || root.ClassListContains("wide") != Screen.width > Screen.height) ApplySafeArea();
        }

        void LateUpdate()
        {
            TickGenerals();
            compass.Show(mapCamera.Turned);
            root.EnableInClassList("turned", mapCamera.Turned != 0);
            plates.Tick(mapCamera.Zoom);
            trades.Tick(mapCamera.Zoom);
            rockets.Tick(mapCamera.Zoom, session.Playing && session.World.Winner < 0);
            // It waits while a medal or the menu lies over the map.
            ranks.Tick(session.Playing && session.World.Winner < 0 && (!session.Paused || session.WithFriends));
            friends?.Tick();
            if (plan.Active && (!session.Playing || !plan.TickPlan(mapCamera.Zoom))) ClosePlan();
            if (!drag.Active) return;
            if (!mapCamera.Holding) drag.Cancel();
            else drag.Tick(mapCamera.Finger, mapCamera.PointAt(mapCamera.Finger), mapCamera.Zoom);
        }

        void TickGenerals()
        {
            bool on = session.Playing && !session.Paused;
            UiParts.Show(dockBox, session.Playing);
            if (!on)
            {
                dock.Cancel();
                researchButton.Tick(false, sheets);
                cities.Tick(false, sheets);
                projects.Tick(false, sheets);
                if (!session.Playing || session.World.Winner >= 0) research.Hide();
                // Puts the cards away when the end came while they lay open.
                choice.Tick(false);
                return;
            }
            if (session.World.HasFallen(session.Player)) research.Hide();
            research.Tick();
            researchButton.Tick(!guide.On && !choice.IsOpen, sheets);
            cities.Tick(!guide.On && !choice.IsOpen, sheets);
            projects.Tick(!guide.On && !choice.IsOpen, sheets);
            researchBanner.Tick(!banner.Shown);
            choice.Tick(!research.IsOpen && !drag.Active && !dock.Dragging && !mapCamera.Busy);
            dock.Crowded = logBox.layout.height > 64;
            dock.Tick();
            banner.Tick();
            risen.Tick();
            guide.Tick();
        }

        void OnRanked(Army a)
        {
            if (a.Owner != session.Player) return;
            ranks.Tell(Name(map.Data.provinces, a), a);
            sound.PlayStar();
        }

        static string Name(ProvinceData[] provinces, Army a) => provinces[a.OnRoad ? a.To : a.From].name;

        void OnPromoted(General g)
        {
            if (g.Owner != session.Player) return;
            banner.Tell(g, false);
            sound.PlayStar();
        }

        void OpenResearch()
        {
            drag.Cancel();
            ClosePlan();
            dock.Cancel();
            cities.Close();
            projects.Close();
            research.Open();
        }

        void OnResearched(int who, Tech t)
        {
            if (who != session.Player) return;
            research.Finished(t);
            researchBanner.Tell(t);
            sound.PlayStar();
        }

        void OnWounded(General g)
        {
            if (g.Owner != session.Player || session.World.HasFallen(session.Player)) return;
            banner.Tell(g, true);
            sound.PlayWounded();
        }

        void OnDropped(Vector2 finger) => drag.Drop(mapCamera.PointAt(finger), mapCamera.Zoom, IsOver(finger));

        /// <summary>The box beside the finger has said why; at peace the card with the button for war opens.</summary>
        void OnRefused(int province)
        {
            sound.PlayError();
            if (province >= 0 && Sides.Of(session.World, session.Player, session.World.OwnerOf(province)) == Side.Unknown) Select(province);
        }

        public void ApplySafeArea()
        {
            if (root.panel == null) return;
            safeArea = Screen.safeArea;
            var from = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(safeArea.xMin, Screen.height - safeArea.yMax));
            var to = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(Screen.width - safeArea.xMax, safeArea.yMin));
            Arrange(Screen.width > Screen.height, from, to);
            screen.style.paddingLeft = from.x;
            screen.style.paddingRight = to.x;
            screen.style.paddingBottom = to.y;
            // Cards keep clear of the line at the lower edge and of the camera at the side.
            root.Query(className: "card").ForEach(c =>
            {
                bool wide = Screen.width > Screen.height;
                c.style.left = wide ? StyleKeyword.Null : from.x + 14;
                c.style.right = to.x + 14;
                c.style.bottom = to.y * .75f + 14;
            });
            menuSafe.style.marginLeft = from.x;
            menuSafe.style.marginTop = from.y;
            menuSafe.style.marginRight = to.x;
            menuSafe.style.marginBottom = to.y;
            root.Query(className: "safe").ForEach(e => (e.style.marginLeft, e.style.marginTop) = (from.x, from.y));
            root.Query(className: "safe-side").ForEach(e => (e.style.marginRight, e.style.marginTop, e.style.marginBottom) = (to.x, Screen.width > Screen.height ? from.y : 0, to.y));
            root.Query(className: "safe-corner").ForEach(e => (e.style.marginLeft, e.style.marginBottom) = (from.x, to.y));
            root.Query(className: "safe-pad").ForEach(e =>
            {
                float more = (float)e.userData;
                (e.style.paddingLeft, e.style.paddingTop, e.style.paddingRight, e.style.paddingBottom) = (from.x + more, more + (e.resolvedStyle.top >= 1 ? 0 : from.y), to.x + more, to.y + more);
            });
            root.EnableInClassList("wide", Screen.width > Screen.height);
            // iPads are nearly square: less room beside things in landscape and below them in portrait.
            root.EnableInClassList("tablet", Mathf.Max(Screen.width, Screen.height) < Mathf.Min(Screen.width, Screen.height) * 1.6f);
        }

        /// <summary>
        /// The bar reaches the edges of the screen. Upright, the country and the clock stand beside the camera and everything else in one row below;
        /// on a wide screen all of it is one row.
        /// </summary>
        void Arrange(bool wide, Vector2 from, Vector2 to)
        {
            VisualElement top = root.Q(className: "top"), ears = root.Q("ears"), bar = root.Q("bar"), stocks = root.Q("resources"), side = root.Q("earSide");
            top.style.marginLeft = -from.x;
            top.style.marginRight = -to.x;
            top.style.paddingLeft = from.x;
            top.style.paddingRight = to.x;
            var score = root.Q("scoreButton");
            if (wide)
            {
                bar.Insert(1, playerFlag);
                bar.Insert(2, playerName);
                bar.Insert(3, score);
                bar.Insert(4, clock);
                top.Add(stocks);
                top.style.paddingTop = from.y;
                UiParts.Show(ears, false);
                return;
            }
            ears.Insert(0, playerFlag);
            ears.Insert(1, playerName);
            side.Add(clock);
            side.Add(score);
            bar.Insert(1, stocks);
            UiParts.Show(ears, true);
            // Only where the camera sits in the middle is there room beside it.
            bool room = from.y > 80;
            foreach (var hole in Screen.cutouts) room &= hole.xMin > Screen.width * .2f && hole.xMax < Screen.width * .8f;
            top.style.paddingTop = room ? 0 : from.y;
            ears.style.height = room ? from.y : 62;
            ears.EnableInClassList("ears--beside", room);
        }

        public void SetSpeed(float speed)
        {
            session.Speed = speed;
            foreach (var s in Speeds) root.Q(s.button).EnableInClassList("speed--active", Mathf.Approximately(s.speed, speed));
        }

        /// <summary>What comes in, what the troops cost and what is left; opened by tapping the money.</summary>
        void ToggleBudget()
        {
            bool show = budget.style.display != DisplayStyle.Flex;
            UiParts.Show(budget, show);
            UiParts.Show(ranking, false);
            if (show) sound.PlayPanel();
            nextRefresh = 0;
        }

        void ToggleRanking()
        {
            bool show = ranking.style.display != DisplayStyle.Flex;
            UiParts.Show(ranking, show);
            UiParts.Show(budget, false);
            if (show) sound.PlayPanel();
            nextRefresh = 0;
        }

        void OnPeaceButton()
        {
            if (session.World.RelationOf(session.Player, Owner) == Relation.Alliance) session.Order(Command.Break(session.Player, Owner));
            else Propose(Relation.Peace);
        }

        void Propose(Relation wants)
        {
            Told(session.Order(Command.Propose(session.Player, Owner, wants)));
        }

        void DeclareWar() => Told(session.Order(Command.War(session.Player, Owner)));

        /// <summary>An order came too late: on the server things had already changed.</summary>
        public void Late(CommandResult result)
        {
            Told(result);
            if (result != CommandResult.AllianceFull && result != CommandResult.OathInTheWay && result != CommandResult.WarInTheWay) Warn(Icon.Hammer, -1, "Emir yetişmedi");
        }

        /// <summary>Says why a word to another country could not be given.</summary>
        public void Told(CommandResult result)
        {
            if (result == CommandResult.Ok)
            {
                sound.PlayOrder();
                return;
            }
            sound.PlayError();
            if (result == CommandResult.AllianceFull) Warn(Icon.Alliance, -1, $"Bir ittifakta en çok {Balance.PactSize} ülke olur");
            else if (result == CommandResult.OathInTheWay) Warn(Icon.Peace, -1, $"İttifakı bozdun, {GameText.Duration(session.World.OathLeft(session.Player))} savaş açamazsın");
            else if (result == CommandResult.TradeFull) Warn(Icon.Money, -1, "Yolların dolu, önce birini bitir");
            else if (result is CommandResult.PartnerFull or CommandResult.NoPath) Warn(Icon.Money, -1, "Ticaret yolu açılamadı");
            else if (result == CommandResult.WarInTheWay) Warn(Icon.War, -1, "Müttefiklerden biriyle savaş var");
            else if (result == CommandResult.NoConnection) Warn(Icon.War, -1, "Bağlantı yok");
        }

        /// <summary>Something the server does not allow just now.</summary>
        public void Told(string text)
        {
            sound.PlayError();
            Warn(Icon.Peace, -1, text);
        }

        void OnOffer(Offer offer)
        {
            if (offer.to == session.Player) sound.PlayOrder();
        }

        void OnOffers()
        {
            offers.Refresh();
            Refresh();
        }

        void OnAnswer(Offer offer, bool accepted)
        {
            if (offer.from != session.Player || accepted) return;
            Warn(offer.wants == Relation.Peace ? Icon.Peace : Icon.Alliance, offer.to, "Reddetti");
        }

        void OnFell(int country)
        {
            if (session.World.Plan?.Active[country] ?? Playable(country)) Warn(Icon.Capture, country, "Elendi");
            Refresh();
        }

        bool Playable(int index) => map.Data.countries[index].playable;
        bool Involved(int a, int b) => a == session.Player || b == session.Player;

        void OnRelation(int a, int b, Relation next)
        {
            Refresh();
            // Small wars against neutral countries far away are no news.
            if (!Involved(a, b) && !(Playable(a) && Playable(b))) return;
            var line = Log();
            UiParts.Picture(line, art.Flag(a), "log-flag");
            UiParts.Picture(line, art.Of(RelationIcon(next)), "log-icon");
            UiParts.Picture(line, art.Flag(b), "log-flag");
        }

        void OnCaptured(int province, int from, int to)
        {
            if (Involved(from, to)) LogProvince(art.Flag(to), "log-flag", Icon.Capture, province);
            Refresh();
        }

        void OnIntegrated(int province)
        {
            if (session.World.OwnerOf(province) == session.Player) LogProvince(art.Flag(session.Player), "log-flag", Icon.Crown, province);
            Refresh();
        }

        void OnChanged(int province)
        {
            nextRefresh = 0;
        }

        void OnBuilt(int province, Building b)
        {
            if (session.World.OwnerOf(province) == session.Player) LogProvince(art.Of(b), "log-icon", null, province);
        }

        void OnTrained(int province, Unit u)
        {
            if (session.World.OwnerOf(province) == session.Player) LogProvince(art.Of(u), "log-icon", null, province);
        }

        void LogProvince(Sprite picture, string style, Icon? icon, int province)
        {
            var line = Log();
            UiParts.Picture(line, picture, style);
            if (icon.HasValue) UiParts.Picture(line, art.Of(icon.Value), "log-icon");
            UiParts.Text(line, map.Data.provinces[province].name, "log-text");
        }

        bool Mine(Battle b)
        {
            foreach (var a in b.Armies) if (a.Owner == session.Player) return true;
            return b.Province >= 0 && session.World.OwnerOf(b.Province) == session.Player;
        }

        void OnBattle(Battle b)
        {
            if (!Mine(b)) return;
            ownBattles.Add(b);
            LogProvince(art.Of(Icon.War), "log-icon", null, b.Near);
        }

        void OnBattleOver(Battle b, int winner)
        {
            if (!ownBattles.Remove(b)) return;
            if (winner >= 0) LogProvince(art.Flag(winner), "log-flag", Icon.War, b.Near);
            else LogProvince(art.Of(Icon.War), "log-icon", null, b.Near);
        }

        void OnStrike(Flight f, Army target, int lost)
        {
            if (!Involved(f.Owner, target.Owner)) return;
            LogProvince(art.Flag(f.Owner), "log-flag", Icon.Plane, target.To);
            if (lost > 0) Warn(Icon.Plane, f.Owner, $"{lost} uçak düştü");
        }

        void OnWrecked(Flight f, int province, int lost)
        {
            int victim = session.World.OwnerOf(province);
            if (!Involved(f.Owner, victim)) return;
            var gives = session.World.SpecialtyOf(province);
            if (f.Count > 0 && session.World.IsSite(province)) Warn(Icon.Hammer, f.Owner, $"{Place(province)}: {ProjectText.Name((Project)session.World.ProjectIn(province)).ToLowerInvariant()} gecikti, {ProjectText.Left(session.World, victim)} kaldı");
            else if (f.Count > 0)
            {
                var line = Log();
                UiParts.Picture(line, art.Flag(f.Owner), "log-flag");
                UiParts.Picture(line, art.Of(gives), "log-icon");
                UiParts.Text(line, $"{Place(province)}: {GameText.Works(gives)} vuruldu, −%{session.World.DamageOf(province) * 100:0}", "log-text");
            }
            if (lost > 0) Warn(Icon.Plane, f.Owner, $"{lost} uçak düştü");
        }

        /// <summary>Planes got away from a base that falls, or did not.</summary>
        void OnFled(int who, int from, int to, int away, int lost)
        {
            nextRefresh = 0;
            if (who != session.Player) return;
            Alarm(Icon.Plane, -1, to < 0 ? $"{Place(from)} düştü, {lost} uçak gitti"
                : lost == 0 ? $"{Place(from)} düşüyor, {away} uçak {GameText.To(Place(to))} geçti"
                : $"{Place(from)} düştü, {away} uçak {GameText.To(Place(to))} kaçtı, {lost} kayıp", to < 0);
        }

        // ---- Great works ----

        void OnProject(int who, Project k, int province)
        {
            nextRefresh = 0;
            if (k != Project.Space || session.World.Winner >= 0) return;
            rockets.Tell(who, Name(who));
            sound.PlayHorn();
        }

        void OnProjectDone(int who, Project k, int province)
        {
            nextRefresh = 0;
            if (k == Project.Space && who != session.Player) Alarm(Icon.Crown, who, $"{Name(who)} uydusunu fırlattı", false);
            // The own rocket has a scene of its own, see GameMenu.
            if (who != session.Player || k == Project.Space) return;
            Alarm(Icon.Crown, who, $"{ProjectText.Name(k)} tamam, gelirin %{Balance.ProjectGain * 100:0} arttı", false);
            sound.PlayStar();
        }

        void OnProjectLost(int who, Project k, int province)
        {
            nextRefresh = 0;
            if (who == session.Player) Alarm(Icon.Capture, -1, $"{Place(province)} ile {ProjectText.Name(k).ToLowerInvariant()} gitti", true);
            else if (k == Project.Space) Alarm(Icon.Crown, who, $"{Name(who)} uzay üssünü kaybetti", false);
        }

        void OnBlockade(int province, int by)
        {
            int victim = session.World.OwnerOf(province);
            if (by >= 0 ? !Involved(by, victim) : victim != session.Player) return;
            Warn(Icon.Warship, by, by >= 0 ? $"{Place(province)} limanı kapandı, gelir yarıya indi" : $"{Place(province)} limanı açıldı");
            if (by >= 0) sound.PlayHorn();
        }

        // ---- Revolts ----

        VisualElement Unrest(string text)
        {
            var line = Log();
            UiParts.Picture(line, art.City("isyan-yuz"), "log-icon");
            UiParts.Text(line, text, "log-text");
            return line;
        }

        void OnRevolt(int province)
        {
            int victim = session.World.OwnerOf(province);
            if (victim != session.Player && !session.World.AtWar(victim, session.Player)) return;
            var line = Unrest($"{Place(province)} ayaklandı");
            if (victim != session.Player) return;
            line.AddToClassList("log-line--alarm");
            line.AddToClassList("log-line--close");
            log[^1] = (line, Time.unscaledTime + AlarmSeconds);
            sound.PlayHorn();
        }

        /// <summary>An agent is at work: the player hears of it in time to send troops.</summary>
        void OnIncited(int province, int by)
        {
            nextRefresh = 0;
            if (session.World.OwnerOf(province) != session.Player) return;
            // This says it already.
            restless.Add(province);
            var line = Log();
            UiParts.Picture(line, art.City("isyan-yuz"), "log-icon");
            UiParts.Picture(line, art.Flag(by), "log-flag");
            UiParts.Text(line, $"{GameText.Object(Place(province))} kışkırtıyor, {Balance.CalmGarrison} asker gönder", "log-text");
            line.AddToClassList("log-line--alarm");
            line.AddToClassList("log-line--close");
            log[^1] = (line, Time.unscaledTime + AlarmSeconds);
            sound.PlayHorn();
        }

        void OnAgentCaught(int province, int by)
        {
            nextRefresh = 0;
            if (by == session.Player) Unrest($"{GameText.In(Place(province))} ajanın yakalandı");
            else if (session.World.OwnerOf(province) == session.Player) Unrest($"{GameText.In(Place(province))} ajan yakalandı");
        }

        void OnRevoltOver(int province, bool won)
        {
            restless.Remove(province);
            if (session.World.OwnerOf(province) == session.Player) Unrest(won ? $"{Place(province)} isyancıların eline geçti" : $"{Place(province)} isyanı bastırıldı");
            nextRefresh = 0;
        }

        void OnRose(int country, int province)
        {
            string where = GameText.In(Place(province));
            if (country == session.Player) risen.Tell(country, "Geri döndün", $"{where} halk senin için ayaklandı");
            else if (Playable(country) || session.World.AtWar(country, session.Player)) risen.Tell(country, $"{Name(country)} geri döndü", $"{where} halk yeniden ayaklandı");
            else return;
            sound.PlayHorn();
            Refresh();
        }

        /// <summary>Tells the player once that one of their cities needs troops.</summary>
        void WatchPeople()
        {
            var w = session.World;
            int first = -1, count = 0;
            for (int p = 0; p < w.ProvinceCount; p++)
            {
                bool angry = w.OwnerOf(p) == session.Player && w.UnrestOf(p) >= Balance.Restless && !w.InRevolt(p) && w.RevoltLeft(p) >= 0;
                if (!angry)
                {
                    if (w.UnrestOf(p) < Balance.Restless / 2) restless.Remove(p);
                    continue;
                }
                if (!restless.Add(p)) continue;
                if (count++ == 0) first = p;
            }
            if (count > 0) Unrest(count == 1 ? $"{Place(first)} huzursuz, {Balance.CalmGarrison} asker gönder" : $"{Place(first)} ve {count - 1} şehir daha huzursuz");
        }

        void OnMerged(Army from, Army into)
        {
            if (army.Army == from) SelectArmy(into);
        }

        void OnDestroyed(Army a)
        {
            if (army.Army == a) SelectArmy(null);
            if (a.IsFleet && (a.Owner == session.Player || session.World.AtWar(a.Owner, session.Player))) Warn(Icon.Warship, a.Owner, "Savaş gemisi battı");
        }

        void Warn(Icon icon, int country, string text)
        {
            var line = Log();
            UiParts.Picture(line, art.Of(icon), "log-icon");
            if (country >= 0) UiParts.Picture(line, art.Flag(country), "log-flag");
            UiParts.Text(line, text, "log-text");
        }

        /// <summary>Tells the player in time that somebody comes close to winning.</summary>
        void WatchLeaders()
        {
            var w = session.World;
            if (w.Endless || w.Winner >= 0 || w.Plan != null && w.Plan.Goal == 0) return;
            alarmed ??= new int[w.CountryCount];
            for (int c = 0; c < alarmed.Length; c++)
            {
                // One voice speaks for a whole team.
                if (w.Plan != null && (w.Plan.Team[c] < 0 || c != Array.IndexOf(w.Plan.Team, w.Plan.Team[c]))) continue;
                int goal = w.Plan?.Goal ?? Balance.VictoryProvinces, more = goal - Balance.VictoryProvinces;
                int count = w.Plan != null ? w.CountTeam(c) : w.PointsOf(c), level = 0;
                bool land = w.Plan != null;
                foreach (int limit in Alarms) if (count >= limit + more) level++;
                // Some room below each limit, or a front that moves to and fro would raise it again and again.
                while (alarmed[c] > 0 && count < Alarms[alarmed[c] - 1] + more - 3) alarmed[c]--;
                if (level <= alarmed[c]) continue;
                alarmed[c] = level;
                int left = goal - count;
                bool close = level == Alarms.Length, own = w.SameTeam(c, session.Player);
                string who = w.Plan != null ? "Karşı blok" : map.Data.countries[c].name;
                string text = own ? $"Zafere {left} {(land ? "eyalet" : "puan")} kaldı"
                    : close ? $"{who} kazanmak üzere, {left} {(land ? "eyaleti" : "puanı")} kaldı"
                    : $"{who} {count} {(land ? "eyalete" : "puana")} ulaştı, {goal} olursa kazanır";
                Alarm(Icon.Crown, w.Plan != null ? -1 : c, text, close && !own);
                if (close && own) sound.PlayHorn();
            }
        }

        VisualElement Log()
        {
            var line = UiParts.Box(logBox, "log-line");
            log.Add((line, Time.unscaledTime + LogSeconds));
            if (log.Count > 4)
            {
                // Alarms stay until their time is up.
                int old = Mathf.Max(0, log.FindIndex(l => !l.line.ClassListContains("log-line--alarm")));
                log[old].line.RemoveFromHierarchy();
                log.RemoveAt(old);
            }
            return line;
        }

        bool IsOver(Vector2 point)
        {
            if (root.panel == null) return false;
            return root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(point.x, Screen.height - point.y))) != null;
        }

        // ---- Tapped orders ----

        /// <summary>Shows the way to a tapped target and asks. False when nothing can be sent there.</summary>
        bool Ask(Army a, Vector2 point, Army hit)
        {
            int hangar = a == null ? air.Base : -1, planes = air.Count;
            var units = a != null ? (int[])army.Send.Clone() : null;
            if (!plan.Plan(a, hangar, units, planes, point, hit, mapCamera.Zoom))
            {
                ClosePlan();
                return false;
            }
            int place = plan.Province;
            string start = a != null ? Place(a.From) : Place(hangar), goal = place >= 0 ? Place(place) : hit != null ? hit.IsFleet ? "Düşman donanma" : "Yoldaki ordu" : "Açık deniz";
            bool sum = true;
            if (units != null) foreach (int n in units) sum &= n == 0;
            orderCard.Show(start, goal, u => a == null ? u == Unit.Plane ? planes : 0 : sum ? a.CountOf(u) : units[(int)u], place >= 0 ? goal : null);
            ShowGoals();
            army.Covered = air.Covered = true;
            sound.PlayPanel();
            return true;
        }

        void ShowGoals()
        {
            var (foe, place, works) = plan.Choice;
            orderCard.Choose(foe, session.World.SpecialtyOf(place), works);
        }

        /// <summary>The player chose between the army and the works of the city.</summary>
        void Prefer(bool works)
        {
            if (!plan.Active || plan.Prefer(works, mapCamera.Zoom)) sound.PlayPanel(); else sound.PlayError();
            ShowGoals();
        }

        string Place(int province) => map.Data.provinces[province].name;

        void GivePlan()
        {
            if (!plan.Active) return;
            orderCard.Hide();
            army.Covered = air.Covered = false;
            plan.Confirm(mapCamera.Zoom);
            if (air.Base >= 0) map.ShowRange(air.Base);
        }

        void OpenPlanned()
        {
            int place = plan.Province;
            ClosePlan();
            if (air.Open) SelectAir(-1);
            Select(place);
        }

        /// <summary>The tap was a mistake: nothing stays in hand, so the next one cannot be another.</summary>
        void DropPlan()
        {
            ClosePlan();
            if (air.Open) SelectAir(-1);
            SelectArmy(null);
        }

        void ClosePlan()
        {
            plan.Cancel();
            orderCard.Hide();
            army.Covered = air.Covered = false;
            if (air.Base >= 0) map.ShowRange(air.Base);
        }

        /// <summary>From the list of cities to the city itself.</summary>
        void GoTo(int province, int building)
        {
            // Above the middle on an upright screen, left of it on a wide one: the card of the city takes the rest.
            bool tall = Screen.height > Screen.width;
            float zoom = Mathf.Min(mapCamera.Zoom, tall ? 7 : 5);
            var at = map.PointOf(province) + MapTurn.Out(tall ? new Vector2(0, -zoom * .45f) : new Vector2(zoom * .6f, 0));
            mapCamera.LookAt(at, zoom);
            Select(province);
            if (building >= 0) city.Choose((Building)building);
        }

        /// <summary>With one of the player's armies in hand a tap aims it, and the player is asked; otherwise it opens what was tapped.</summary>
        void OnTapped(Vector2 point)
        {
            dock.CloseCard();
            if (friends != null && friends.Tapped(point)) return;
            if (guide.On)
            {
                guide.Tapped();
                return;
            }
            // The sign of a city always means the city, even where an army stands on it.
            int sign = map.CityAt(point);
            var hit = sign >= 0 ? null : map.ArmyAt(point);
            if (sign < 0 && air.Base < 0 && TapPlanes(point, hit)) return;
            if (sign >= 0) point = map.PointOf(sign);
            if (air.Base >= 0)
            {
                if (Ask(null, point, hit)) return;
                int place = hit == null ? map.ProvinceAt(point) : hit.Owner == session.Player && !hit.OnRoad ? hit.From : -1;
                if (place >= 0 && place != air.Base && session.World.OwnerOf(place) == session.Player) Transfer(air.Base, place, air.Count);
                else if (hit != null && place < 0) Strike(air.Base, hit, air.Count);
                else SelectAir(-1);
                return;
            }
            var hand = army.Army;
            if (hand == null || hand.Owner != session.Player)
            {
                if (hit != null) SelectArmy(hit); else Select(sign >= 0 ? sign : map.ProvinceAt(point));
                return;
            }
            if (hit != null && hit.Owner == session.Player)
            {
                SelectArmy(hit == hand ? null : hit);
                return;
            }
            if (Ask(hand, point, hit)) return;
            // What follows is refused, and says why.
            if (hand.IsFleet)
            {
                Steer(hand, hit != null ? map.PointOf(hit) : point, army.Send[(int)Unit.Warship], true);
                return;
            }
            int target = hit != null ? hit.To : map.ProvinceAt(point);
            if (target < 0) SelectArmy(null); else Send(hand, target, army.Send, true);
        }

        /// <summary>Opens the card of the planes under the finger, on the ground or in the air.</summary>
        bool TapPlanes(Vector2 point, Army hit)
        {
            bool free = hit == null && army.Army == null;
            // A finger is wide; but next to an army, or with one in hand, only the plane itself counts.
            float reach = free ? mapCamera.Zoom * .12f : 0;
            var flight = map.FlightAt(point, free ? reach : mapCamera.Zoom * .05f);
            int hangar = flight != null ? -1 : map.PlanesAt(point, reach);
            if (hangar >= 0 && hit != null && Vector2.Distance(point, map.PlanesOf(hangar) ?? point) > Vector2.Distance(point, map.HandleOf(hit))) hangar = -1;
            if (flight != null)
            {
                Select(-1);
                sound.PlayPanel();
                air.Select(flight);
            }
            else if (hangar >= 0) SelectAir(hangar);
            return flight != null || hangar >= 0;
        }

        void Strike(int from, Army target, int planes)
        {
            var result = target.Owner == session.Player ? CommandResult.Invalid : session.Order(Command.Strike(session.Player, from, target, planes));
            if (Sent(result)) return;
            if (result == CommandResult.TooFar) Warn(Icon.Plane, -1, "Menzil dışında");
            else if (result == CommandResult.NoFuel) Warn(Icon.Oil, -1, "Petrol yok, uçaklar kalkamıyor");
            else if (result == CommandResult.AtPeace) Warn(Icon.Peace, target.Owner, "Önce savaş ilan et");
            else if (session.World.PlanesReady(from) == 0) Warn(Icon.Plane, -1, "Hazır uçak yok");
            else Warn(Icon.Plane, -1, "Düşman orduya dokun");
        }

        void Wreck(int from, int province, int planes)
        {
            var result = session.Order(Command.Wreck(session.Player, from, province, planes));
            if (Sent(result)) return;
            if (result == CommandResult.TooFar) Warn(Icon.Plane, -1, "Menzil dışında");
            else if (result == CommandResult.NoFuel) Warn(Icon.Oil, -1, "Petrol yok, uçaklar kalkamıyor");
            else if (result == CommandResult.AtPeace) Warn(Icon.Peace, session.World.OwnerOf(province), "Önce savaş ilan et");
            else Warn(Icon.Plane, -1, "Hazır uçak yok");
        }

        void Recall(Flight flight)
        {
            var result = session.Order(session.World.RecallOf(flight));
            Recalled(result, sound.PlayOrder);
            air.Refresh();
        }

        void Recall(Army a)
        {
            var result = session.Order(Command.Recall(session.Player, a.Id), out _);
            Recalled(result, a.IsFleet ? sound.PlayHorn : sound.PlayOrder);
            // Falling back under fire may cost the last of them.
            if (!a.Alive) SelectArmy(null); else army.Refresh();
            map.RefreshArmies();
        }

        void Recalled(CommandResult result, System.Action play)
        {
            if (result == CommandResult.Ok) play(); else sound.PlayError();
            if (result == CommandResult.NoPath) Warn(Icon.Peace, -1, "Dönecek yol yok");
            else if (result == CommandResult.NoConnection) Told(result);
        }

        void Transfer(int from, int to, int planes)
        {
            var result = session.Order(Command.Transfer(session.Player, from, to, planes));
            if (Sent(result)) return;
            if (result == CommandResult.TooFar) Warn(Icon.Plane, -1, "Menzil dışında");
            else if (result == CommandResult.NeedsBuilding) Warn(Icon.Plane, -1, "Orada hava üssü yok");
            else Warn(Icon.Plane, -1, "Hazır uçak yok");
        }

        /// <summary>Sounds the answer to an order for planes; the card closes when none are left.</summary>
        bool Sent(CommandResult result)
        {
            if (result != CommandResult.Ok)
            {
                sound.PlayError();
                return false;
            }
            sound.PlayOrder();
            if (air.Base < 0) return true;
            if (session.World.PlanesReady(air.Base) == 0) SelectAir(-1); else air.Refresh();
            return true;
        }

        void SelectAir(int province)
        {
            if (plan.Active) ClosePlan();
            if (province >= 0)
            {
                Select(-1);
                sound.PlayPanel();
            }
            air.Select(province);
            map.ShowRange(province);
        }

        /// <summary>Sends ships to a place at sea, or to the harbour of a tapped province.</summary>
        /// <param name="open">Shows its card afterwards.</param>
        void Steer(Army fleet, Vector2 point, int count, bool open)
        {
            var w = session.World;
            double x = point.x * GameSession.KilometresPerUnit, y = point.y * GameSession.KilometresPerUnit;
            int province = map.ProvinceAt(point);
            if (province >= 0)
            {
                if (!w.HasHarbour(province))
                {
                    sound.PlayError();
                    Warn(Icon.Warship, -1, "Gemi karaya çıkamaz");
                    return;
                }
                (x, y) = w.HarbourOf(province);
            }
            var moved = fleet;
            var result = open && count == 0 ? CommandResult.Invalid : session.Order(Command.Sail(session.Player, fleet, x, y, count), out moved);
            moved ??= fleet;
            if (result == CommandResult.Ok) sound.PlayHorn(); else sound.PlayError();
            if (result == CommandResult.Ok) SelectArmy(open ? moved : null);
            else if (result == CommandResult.NoFuel) Warn(Icon.Oil, -1, "Petrol yok, gemiler açılamıyor");
            else if (result == CommandResult.NoPath) Warn(Icon.Warship, -1, "Oraya deniz yolu yok");
            else if (result == CommandResult.Invalid) Warn(Icon.Warship, -1, "Gidecek gemi seç");
            map.RefreshArmies();
        }

        void Send(Army hand, int target, int[] units, bool open)
        {
            var result = session.Order(Command.Move(session.Player, hand, target, units), out var moved);
            moved ??= hand;
            int owner = session.World.OwnerOf(target);
            if (result == CommandResult.Ok || result == CommandResult.AlreadySo)
            {
                if (moved.Alive && session.World.BoardingLeft(moved) > 0) sound.PlayHorn(); else sound.PlayOrder();
                if (moved.Alive && moved.OnRoad && moved.CountOf(Unit.Tank) > 0) sound.PlayTanks();
            }
            else sound.PlayError();
            if (result == CommandResult.Ok) SelectArmy(open && moved.Alive ? moved : null);
            else if (result == CommandResult.AlreadySo) Select(target);
            else if (result == CommandResult.AtPeace)
            {
                Warn(Icon.Peace, owner, "Önce savaş ilan et");
                Select(target);
            }
            else if (result == CommandResult.NoPath) Warn(Icon.Peace, -1, "Oraya yol yok");
            else if (result == CommandResult.NoConnection) Told(result);
            else if (result == CommandResult.Invalid) Warn(Icon.Infantry, -1, "Gidecek birlik seç");
            map.RefreshArmies();
        }

        public void SelectArmy(Army next)
        {
            if (plan.Active) ClosePlan();
            if (next != null)
            {
                cities.Close();
                projects.Close();
            }
            if (next != null && (selected >= 0 || air.Open)) Select(-1);
            if (next != null && army.Army == null) sound.PlayPanel();
            army.Select(next);
            map.Select(next);
        }

        public void Select(int province)
        {
            if (plan.Active) ClosePlan();
            if (province >= 0)
            {
                cities.Close();
                projects.Close();
            }
            if (army.Army != null) SelectArmy(null);
            if (air.Open) SelectAir(-1);
            if (province >= 0 && selected < 0) sound.PlayPanel();
            selected = province;
            map.Select(province);
            Refresh();
        }

        void Refresh()
        {
            playerName.text = Name(session.Player);
            UiParts.SetPicture(playerFlag, art.Flag(session.Player));
            bool mine = selected >= 0 && Owner == session.Player;
            card.EnableInClassList("card--open", selected >= 0 && !mine);
            city.Select(mine ? selected : -1);
            trades.Select(mine ? -1 : selected);
            nextRefresh = 0;
            if (selected < 0 || mine) return;

            var p = map.Data.provinces[selected];
            var relation = session.World.RelationOf(session.Player, Owner);
            title.text = p.name;
            UiParts.SetPicture(flag, art.Flag(Owner));
            country.text = Name(Owner) + SideText(Owner);
            country.style.color = Color.Lerp(map.SideOf(Owner).Bright(), Color.white, .25f);
            bool canDeal = !session.World.Fixed(session.Player, Owner) && !session.World.IsClosed(selected) && session.World.Winner < 0 && !session.World.HasFallen(session.Player);
            bool asked = session.World.HasOffer(session.Player, Owner);
            UiParts.Show(war, canDeal && relation == Relation.Peace && session.World.Try(Command.War(session.Player, Owner)) != CommandResult.Invalid);
            UiParts.Show(alliance, canDeal && relation == Relation.Peace && Playable(Owner));
            UiParts.Show(peace, canDeal && relation != Relation.Peace);
            alliance.SetEnabled(!asked);
            peace.SetEnabled(!asked);
            alliance.Q<Label>().text = asked ? "Cevap bekleniyor" : "İttifak öner";
            peace.Q<Label>().text = relation == Relation.Alliance ? "İttifakı boz" : asked ? "Cevap bekleniyor" : "Barış öner";
            RefreshInfo();
        }

        void RefreshInfo()
        {
            if (selected < 0) return;
            var w = session.World;
            incite.Show(selected);
            trades.Fill();
            for (int i = 0; i < yields.Length; i++)
            {
                double amount = w.YieldOf(selected, (Rules.Resource)i);
                UiParts.Show(yields[i].parent, amount > 0);
                yields[i].text = "+" + GameText.Number(amount);
                yields[i].EnableInClassList("yield--hurt", w.BlockaderOf(selected) >= 0 || w.DamageOf(selected) > 0 && w.SpecialtyOf(selected) == (Rules.Resource)i);
            }
            UiParts.Show(occupation, w.IsOccupied(selected));
            if (!w.IsOccupied(selected)) return;
            UiParts.SetPicture(coreFlag, art.Flag(w.CoreOf(selected)));
            occupationFill.style.width = Length.Percent((float)w.IntegrationOf(selected) * 100);
        }

        string SideText(int index) => map.SideOf(index) switch { Side.Own => "", Side.Ally => " · Müttefik", Side.Enemy => " · Düşman", _ => " · Tarafsız" };
        static Icon RelationIcon(Relation r) => r == Relation.War ? Icon.War : r == Relation.Alliance ? Icon.Alliance : Icon.Peace;
        string Name(int index) => map.Data.countries[index].name;
    }
}
