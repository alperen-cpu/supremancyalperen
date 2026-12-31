using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Shows a <see cref="World"/> on the province map and answers "which province is here".</summary>
    public class MapView : MonoBehaviour
    {
        [SerializeField] TextAsset mapJson, seaJson;
        [SerializeField, Tooltip("Süren maçların eski haritaları, ilkinden başlayarak")] TextAsset[] olderMaps, olderSeas;
        [SerializeField, Tooltip("MatchMaps.World")] TextAsset worldJson, worldSeaJson;
        [SerializeField] Shader fillShader;
        [SerializeField] Shader lineShader;
        [SerializeField] Shader wireShader;
        [SerializeField] Shader routeShader;
        [SerializeField] Shader radarShader;
        [SerializeField] Camera cam;
        [SerializeField] GameArt art;
        [SerializeField] Color sea = new(.10f, .19f, .27f);
        [SerializeField] Color outside = new(.24f, .26f, .27f);
        /// <summary>Foreign towns and capitals show from this near on.</summary>
        const float CityLabelZoom = 8.5f, CapitalLabelZoom = 13;

        readonly Dictionary<int, Material> occupied = new();
        MapDraw draw;
        MapBorders borders;
        MapLabels labels;
        MapArmies armies;
        MapFlights flights;
        MapShells shells;
        Conquests conquests;
        Night night;
        Cities cities;
        LandMask landMask;
        OrderArrow arrow;
        readonly Moods moods = new();
        (double hours, float speed)? clock;
        /// <summary>Everything that stands on the map; see <see cref="MapTurn"/>.</summary>
        Transform upright;
        World world;
        Bounds[] bounds;
        MeshRenderer[] land;
        Color[] colors;
        Material[] landMaterials, tintMaterials;
        MeshRenderer[] tint;
        Roads roads;
        Scars scars;
        MeshFilter selectFill, selectLine;
        Material selectMaterial;
        const float SignSeconds = .7f;
        float lastZoom = -1, nextSigns;
        int viewer;
        bool bordersDirty;
        bool[] shut;
        OilMarks oil, marks;
        Blockades blockades;
        Revolts revolts;
        /// <summary>Null until a match is on the map.</summary>
        public MapTrades Trades { get; private set; }

        static readonly MapData[] maps = new MapData[MatchMaps.Count];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => System.Array.Clear(maps, 0, maps.Length);

        /// <summary>Which of <see cref="MatchMaps"/> is on the screen. Set before the map wakes up.</summary>
        public int Number { get; set; } = MatchMaps.Newest;
        /// <summary>The map on the screen, and the one new matches are played on.</summary>
        public MapData Data => DataOf(Number);
        public MapData Newest => DataOf(MatchMaps.Newest);

        public MapData DataOf(int number) => maps[number - 1] ??= MapData.Load(FileOf(number, mapJson, worldJson, olderMaps));
        public LaneData[] LanesOf(int number) => JsonUtility.FromJson<SeaData>(FileOf(number, seaJson, worldSeaJson, olderSeas).text).lanes;
        static TextAsset FileOf(int number, TextAsset newest, TextAsset world, TextAsset[] older) => number switch { MatchMaps.Newest => newest, MatchMaps.World => world, _ => older[number - 1] };
        public Rect Area { get; private set; }

        void Awake()
        {
            MapTurn.Reset();
            upright = new GameObject("Dik duranlar").transform;
            upright.SetParent(transform, false);
            draw = new MapDraw(fillShader, lineShader, routeShader, radarShader, transform);
            cam.backgroundColor = sea;
            // The colour along the borders is gathered in the alpha of the picture, which an HDR one does not have.
            cam.allowHDR = false;
            art.Terrain.Load(Number == MatchMaps.World);
            BuildLand();
            borders = new MapBorders(Data, draw, wireShader, art.Terrain, colors);
            roads = new Roads(Data, draw, landMask);
            selectMaterial = draw.Fill(new Color(1, 1, 1, .25f), 0, 0);
            selectFill = draw.Add("Seçim", null, selectMaterial, MapDraw.OrderSelect);
            selectLine = draw.Add("Seçim çizgisi", null, draw.Line(new Color(1f, .92f, .6f), .015f, 2.2f), MapDraw.OrderSelect + 1);
            labels = new MapLabels(Data, upright, draw, art, CityLabelZoom, CapitalLabelZoom);
            night = new Night(cam, art, Data, Number == MatchMaps.World, draw, transform, upright);
            armies = new MapArmies(Data, draw, art, upright, night, at => landMask.IsLand(MapTurn.Out(at)), moods);
            armies.Signs = labels.OwnSigns;
            armies.Tidied += () => labels.Cover(armies.Covered);
            armies.StandingChanged += ShowIcons;
            flights = new MapFlights(draw, art, upright);
            flights.Raids = armies.Raids;
            shells = new MapShells(draw, art, upright, armies) { Staged = (guns, target) => armies.Sea.Shows(guns) && armies.Sea.Shows(target) };
            cities = new Cities(Data, draw, art, upright, night, landMask, cam) { Seen = b => armies.Seen(b), Sees = (guns, target) => shells.Sees(guns, target), SeesFlight = f => flights.Sees(f), ImpactIn = armies.Raids.ImpactIn, ImpactOn = armies.Raids.ImpactOn, Attacker = (b, p) => armies.AttackerSpot(b) };
            scars = new Scars(art, transform) { Field = Battlefield };
            armies.Aside = labels.Aside = cities.ArmyAside;
            armies.Drop = labels.Drop = cities.Drop;
            armies.Under = at => ProvinceAt(MapTurn.Out(at));
            cities.Moved += () => lastZoom = -1;
            armies.Stages.Aside = cities.BattleAside;
            labels.Hangar = cities.Hangar;
            flights.Runway = cities.Runway;
            flights.Rolling = cities.Rolling;
            arrow = new OrderArrow(draw, art, Data, transform);
            conquests = new Conquests(Data, draw, art, labels, armies.Stages, cam);
            conquests.Changed += () => bordersDirty = true;
            conquests.Settled += borders.Settle;
            conquests.Ended += p => { if (occupied.TryGetValue(p, out var material)) ShadeOccupied(p, material); };
        }

        /// <summary>The land of a country takes no part in this match.</summary>
        bool Closed(int country) => world.Plan != null && System.Array.TrueForAll(Data.provinces, p => p.country != country || world.IsClosed(System.Array.IndexOf(Data.provinces, p)));

        /// <summary>Connects the map to a match. Call once, after Awake.</summary>
        public void Bind(World match)
        {
            world = match;
            moods.Bind(match);
            armies.Bind(match);
            flights.Bind(match);
            shells.Bind(match);
            cities.Bind(match);
            scars.Bind(match);
            world.AirStruck += OnStruck;
            world.WorksStruck += OnWorksStruck;
            world.RelationChanged += OnRelation;
            world.ProjectFinished += OnSatellite;
            world.ProjectLost += OnSatellite;
            world.ProvinceCaptured += OnCaptured;
            world.ProvinceIntegrated += Paint;
            world.ProvinceChanged += ShowIcons;
            for (int i = 0; i < land.Length; i++) Paint(i);
            // In some matches countries are gone, or not in it, from the start.
            shut = new bool[colors.Length];
            for (int c = 0; c < colors.Length; c++)
            {
                shut[c] = Closed(c);
                labels.SetGone(c, world.CountProvinces(c) == 0 || shut[c]);
            }
            if (world.Plan?.Oil.Length > 0) oil = new OilMarks(world.Plan.Oil, Data, draw, art, upright, world);
            var refineries = new List<int>();
            for (int p = 0; p < land.Length; p++) if (world.HasWorks(p) && world.SpecialtyOf(p) == Rules.Resource.Oil && !world.IsOil(p) && !world.IsClosed(p)) refineries.Add(p);
            marks = new OilMarks(refineries.ToArray(), Data, draw, art, upright, world, true);
            marks.Viewer = viewer;
            blockades = new Blockades(world, draw, transform) { Viewer = viewer };
            revolts = new Revolts(world, Data, draw, art, upright, night, cities, armies) { Viewer = viewer, Names = labels.Names };
            Trades = new MapTrades(world, Data, draw, art, landMask, transform, upright) { Viewer = viewer };
            armies.Crowded = world.Rejoices;
            bordersDirty = true;
        }

        void OnStruck(Flight f, Army target, int lost)
        {
            if (flights.Sees(f) && !armies.Raids.Strike(f, target, lost, Place(f.Base), cam.orthographicSize, Eye))
                armies.Burst(MapTurn.In(new Vector2((float)f.X, (float)f.Y) / 100));
            armies.Sea.Struck(target);
        }

        /// <summary>Warships of this country have hit a freighter.</summary>
        public void Raid(TradeRoute t, int by)
        {
            if (Trades?.HitOf(t) is not { } hit) return;
            Army near = null;
            foreach (var f in world.Fleets)
                if (f.Owner == by && (near == null || Vector2.Distance(armies.Standing(f), hit) < Vector2.Distance(armies.Standing(near), hit))) near = f;
            if (near != null && world.Sees(viewer, near)) shells.Fire(armies.Standing(near), hit, 3);
            armies.Burst(hit);
        }

        void OnWorksStruck(Flight f, int province, int lost)
        {
            if (flights.Sees(f) && !armies.Raids.Strike(f, province, cities.TargetOf(province), lost, Place(f.Base), cam.orthographicSize, Eye))
                armies.Burst(cities.TargetOf(province));
        }

        /// <summary>Where planes go to bomb the works of a province: the building itself, or the city from far away.</summary>
        public Vector2 WorksOf(int province) => cam.orthographicSize < MapLabels.CloseFrom ? MapTurn.Out(cities.TargetOf(province)) : PointOf(province);

        /// <summary>The same places in the upright layer; see <see cref="MapTurn"/>.</summary>
        Vector2 Place(int province) => MapTurn.In(PointOf(province));
        Vector2 Eye => MapTurn.In(cam.transform.position);

        /// <summary>The camera has turned: what stands on the map follows.</summary>
        void Follow()
        {
            float turn = cam.transform.eulerAngles.z;
            // Straight again means exactly straight.
            turn = Mathf.Abs(Mathf.DeltaAngle(0, turn)) < .001f ? 0 : turn * Mathf.Deg2Rad;
            if (turn == MapTurn.Angle) return;
            var spin = MapTurn.Set(turn);
            upright.localRotation = turn == 0 ? Quaternion.identity : cam.transform.rotation;
            labels.Turn();
            cities.Turn(spin);
            armies.Turn(spin);
            flights.Turn(spin);
            shells.Turn(spin);
            night.Turn(spin);
            revolts?.Turn(spin);
            lastZoom = -1;
        }

        /// <summary>The province whose refinery, steelworks or oil mark is here, or -1.</summary>
        public int WorksAt(Vector2 point)
        {
            point = MapTurn.In(point);
            if (cam.orthographicSize >= MapLabels.CloseFrom) return marks.At(point);
            for (int c = 0; c < world.CountryCount; c++)
                if (world.ProjectOf(c) is { Active: true } now && world.SiteOf(c, (Project)now.what) is >= 0 and var site && Vector2.Distance(cities.ProjectOf(site), point) < .5f * cities.ScaleOf(site)) return site;
            for (int p = 0; p < land.Length; p++)
                if (world.HasWorks(p) && Vector2.Distance(Place(p), point) < 5 && Vector2.Distance(cities.WorksOf(p), point) < .42f * cities.ScaleOf(p)) return p;
            return -1;
        }

        /// <summary>Told before every picture how late it is in the match, in hours since midnight of the first day, and how fast time runs.</summary>
        public void SetClock(double hours, float speed) => clock = (hours, speed);
        /// <summary>No match is on.</summary>
        public void StopClock() => clock = null;

        /// <summary>Every country comes out of the dark with the player's satellite, and goes back when it is lost.</summary>
        void OnSatellite(int country, Project what, int province)
        {
            if (country == viewer && what == Project.Space) Shade();
        }

        void OnRelation(int a, int b, Relation next)
        {
            if (a == viewer || b == viewer) Shade();
            bordersDirty = true;
        }

        /// <summary>Darkens every country the player is neither allied nor at war with.</summary>
        void Shade()
        {
            for (int c = 0; c < colors.Length; c++)
            {
                var side = Sides.Of(world, viewer, c);
                bool gone = shut != null && shut[c];
                TerrainArt.Shade(landMaterials[c], gone ? (Color)ScenarioText.Shut : side.Land(colors[c], world.Knows(viewer, c)), world.Knows(viewer, c) && !gone);
                tintMaterials[c].color = landMaterials[c].color;
                labels.SetSide(c, side);
            }
            for (int p = 0; p < land.Length; p++) labels.SetCityShade(p, !world.Knows(viewer, world.OwnerOf(p)));
            foreach (var pair in occupied) ShadeOccupied(pair.Key, pair.Value);
            armies.Refresh();
            bordersDirty = true;
            lastZoom = -1;
        }

        void ShadeOccupied(int province, Material material, float stripes = 1)
        {
            var side = Sides.Of(world, viewer, world.OwnerOf(province));
            TerrainArt.Shade(material, side.Land(colors[world.OwnerOf(province)], world.Knows(viewer, world.OwnerOf(province))), world.Knows(viewer, world.OwnerOf(province)));
            material.SetColor("_Stripe", Color.Lerp(material.color, side.Land(colors[world.CoreOf(province)]), stripes));
        }

        void BuildLand()
        {
            // The sea is drawn, too, so that it grows dark at night.
            var water = new Mesh { name = "Deniz", vertices = new[] { new Vector3(-SeaSize, -SeaSize), new Vector3(-SeaSize, SeaSize), new Vector3(SeaSize, SeaSize), new Vector3(SeaSize, -SeaSize) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            water.RecalculateBounds();
            draw.Add("Deniz", water, art.Terrain.Sea(), MapDraw.OrderShore - 1);
            landMask = new LandMask(Data);
            draw.Add("Harita dışı", MapMeshes.Fill("Harita dışı", Data.backVerts, Data.backTris), art.Terrain.Land(Color.Lerp(Color.black, outside, .42f), 0, false), MapDraw.OrderOutside);

            colors = new Color[Data.countries.Length];
            landMaterials = new Material[colors.Length];
            tintMaterials = new Material[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                ColorUtility.TryParseHtmlString(Data.countries[i].color, out colors[i]);
                landMaterials[i] = art.Terrain.Land(colors[i], i + 1);
                tintMaterials[i] = art.Terrain.Tint(i + 1);
            }

            bounds = new Bounds[Data.provinces.Length];
            land = new MeshRenderer[bounds.Length];
            tint = new MeshRenderer[bounds.Length];
            var all = new Bounds();
            for (int i = 0; i < bounds.Length; i++)
            {
                var p = Data.provinces[i];
                var mesh = MapMeshes.Fill(p.name, p.verts, p.tris);
                land[i] = draw.Add(p.name, mesh, landMaterials[p.country], MapDraw.OrderLand).GetComponent<MeshRenderer>();
                tint[i] = draw.Add("Kenar rengi", mesh, tintMaterials[p.country], MapDraw.OrderTint).GetComponent<MeshRenderer>();
                bounds[i] = mesh.bounds;
                if (i == 0) all = mesh.bounds; else all.Encapsulate(mesh.bounds);
            }
            Area = new Rect(all.min, all.size);
        }

        const float SeaSize = 200;

        void OnCaptured(int province, int from, int to)
        {
            var before = new Material(land[province].sharedMaterial);
            Paint(province);
            conquests.Begin(province, from, to, land[province].GetComponent<MeshFilter>().sharedMesh, bounds[province], before, tintMaterials[from], Sides.Of(world, viewer, to).Land(colors[to]));
            Destroy(before);
            ShowIcons(province);
            labels.SetGone(from, world.CountProvinces(from) == 0);
            labels.SetGone(to, false);
            bordersDirty = true;
            lastZoom = -1;
        }

        /// <summary>Only the player's own planes are drawn; enemy ones stay secret.</summary>
        public void ShowIconsOf(int country)
        {
            viewer = Trades.Viewer = marks.Viewer = blockades.Viewer = revolts.Viewer = cities.Viewer = armies.Viewer = conquests.Viewer = flights.Viewer = shells.Viewer = country;
            armies.Refresh();
            Shade();
            for (int i = 0; i < land.Length; i++) ShowIcons(i);
        }

        void ShowIcons(int province)
        {
            var units = new int[Balance.UnitCount];
            if (world.OwnerOf(province) == viewer) units[(int)Unit.Plane] = world.UnitsOf(province, Unit.Plane);
            Sign(province);
            if (labels.SetIcons(province, units, armies.StandsAt(province))) lastZoom = -1;
        }

        void Sign(int province)
        {
            bool own = world.OwnerOf(province) == viewer;
            labels.SetOwn(province, own, own && world.MayImprove(viewer, province));
        }

        void Paint(int province)
        {
            int owner = world.OwnerOf(province);
            labels.SetOwner(province, owner);
            labels.SetCityShade(province, !world.Knows(viewer, owner));
            tint[province].sharedMaterial = tintMaterials[owner];
            if (occupied.Remove(province, out var old)) Destroy(old);
            if (!world.IsOccupied(province))
            {
                land[province].sharedMaterial = landMaterials[owner];
                return;
            }
            var material = art.Terrain.Land(colors[owner], owner + 1);
            ShadeOccupied(province, material);
            occupied[province] = material;
            land[province].sharedMaterial = material;
        }

        void LateUpdate()
        {
            Follow();
            var pulse = selectMaterial.color;
            pulse.a = .2f + .1f * Mathf.Sin(Time.unscaledTime * 4);
            selectMaterial.color = pulse;

            if (world != null)
            {
                conquests.Tick();
                foreach (var pair in occupied)
                {
                    pair.Value.SetFloat("_StripeAmount", 1 - (float)world.IntegrationOf(pair.Key));
                    if (conquests.Of(pair.Key) is { } c) ShadeOccupied(pair.Key, pair.Value, c.Stripes);
                }
                if (bordersDirty) borders.Rebuild(world, viewer, conquests.Active.FindAll(c => c.Spreading));
                bordersDirty = false;
                borders.Animate(Time.unscaledTime);
            }

            float zoom = cam.orthographicSize;
            // Phones on their side; nearly square tablets need nothing.
            float grow = Mathf.Clamp(cam.aspect / 1.45f, 1, 1.5f);
            if (MapLabels.Grow != grow)
            {
                MapLabels.Grow = grow;
                lastZoom = -1;
            }
            if (world != null && Time.unscaledTime >= nextSigns)
            {
                nextSigns = Time.unscaledTime + SignSeconds;
                for (int i = 0; i < land.Length; i++) Sign(i);
            }
            cities.Tick(zoom, Eye, clock?.speed ?? 0);
            roads.Tick(zoom);
            if (world != null)
            {
                scars.Tick(zoom);
                moods.Tick();
            }
            armies.Tick(zoom, Eye);
            flights.Tick(zoom, Eye, Place);
            shells.Tick(zoom, armies.Selected);
            arrow.Tick(zoom);
            oil?.Tick(zoom);
            marks?.Tick(zoom);
            blockades?.Tick(zoom);
            Trades?.Tick(zoom, cam.aspect, clock is { speed: > 0 });
            revolts?.Tick(zoom, Eye, cam.aspect);
            if (clock is { } now && !AlwaysDay && Visuals.Night) night.Tick(now.hours, now.speed, armies.Stages.Near);
            else night.Off();
            if (Mathf.Approximately(zoom, lastZoom)) return;
            lastZoom = zoom;
            labels.Layout(zoom);
            labels.Cover(armies.Covered);
        }

        void OnDestroy() => night?.Dispose();

        /// <summary>Where the ground of a province is burnt: where its battle stood, and on a shore as much nearer to the city as it takes to be on land.</summary>
        Vector2 Battlefield(int province)
        {
            Vector2 city = PointOf(province), aside = MapTurn.Out(cities.FieldAside(province));
            for (float far = 1; far > .1f; far -= .25f)
                if (ProvinceAt(city + aside * far) == province) return city + aside * far;
            return city;
        }

        public int ProvinceAt(Vector2 point)
        {
            int best = -1;
            for (int i = 0; i < Data.provinces.Length; i++)
            {
                var b = bounds[i];
                if (point.x < b.min.x || point.x > b.max.x || point.y < b.min.y || point.y > b.max.y) continue;
                if (best >= 0 && Data.provinces[i].area > Data.provinces[best].area) continue;
                foreach (var ring in Data.provinces[i].rings)
                    if (Inside(point, ring.p)) { best = i; break; }
            }
            return best;
        }

        internal static bool Inside(Vector2 q, float[] p)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
                if (p[i + 1] > q.y != p[j + 1] > q.y && q.x < (p[j] - p[i]) * (q.y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i])
                    inside = !inside;
            return inside;
        }

        public void Select(int index)
        {
            labels.Selected = index;
            lastZoom = -1;
            if (selectLine.sharedMesh) Destroy(selectLine.sharedMesh);
            if (selectFill.sharedMesh) Destroy(selectFill.sharedMesh);
            selectLine.sharedMesh = selectFill.sharedMesh = null;
            if (index < 0) return;
            var p = Data.provinces[index];
            selectFill.sharedMesh = MapMeshes.Fill("Seçim", p.verts, p.tris);
            var strip = new StripBuilder();
            foreach (var ring in p.rings) strip.Add(ring.p, -1, 1, true);
            selectLine.sharedMesh = strip.Build("Seçim çizgisi");
        }

        /// <summary>Shows how far planes reach from this province; -1 hides it.</summary>
        public void ShowRange(int province) => flights.ShowRange(province);
        public bool Sees(Flight f) => flights.Sees(f);
        public bool Sees(Army guns, Army target) => shells.Sees(guns, target);

        /// <summary>The land of a province.</summary>
        public Mesh MeshOf(int province) => land[province].GetComponent<MeshFilter>().sharedMesh;
        /// <summary>A plain colour of which only the inside of a wave, or its edge, is seen. See <see cref="Conquest"/>.</summary>
        public Material WaveFill()
        {
            var m = draw.Fill(Color.white, 0, 0);
            m.SetFloat("_Mask", 0);
            m.EnableKeyword("_WAVE");
            return m;
        }
        /// <summary>It is day everywhere, whatever the clock says.</summary>
        public bool AlwaysDay { get; set; }

        /// <summary>Where on the map an army is right now.</summary>
        public Vector2 PointOf(Army army) => armies.OnMap(army);
        public Vector2 PointOf(int province) => new(Data.provinces[province].x, Data.provinces[province].y);
        /// <summary>Provinces changing hands on screen.</summary>
        public Conquests Conquests => conquests;
        /// <summary>Battles seen from close up; they make their own noise.</summary>
        public BattleStages Stages => armies.Stages;
        public SeaStages Sea => armies.Sea;
        public AirRaids Raids => armies.Raids;
        public Cities Cities => cities;
        /// <summary>How far below a city there is room under its name and its army.</summary>
        public float BelowArmy(int province) => armies.Below(province);
        public Army ArmyAt(Vector2 point) => armies.At(MapTurn.In(point));
        /// <summary>The city whose sign is here, or -1.</summary>
        public int CityAt(Vector2 point) => labels.CityAt(MapTurn.In(point));
        /// <summary>The province whose planes are drawn here, or -1.</summary>
        /// <param name="reach">Map units a finger may be off its picture.</param>
        public int PlanesAt(Vector2 point, float reach = 0) => labels.PlanesAt(MapTurn.In(point), reach);
        /// <summary>The player's planes in the air at this point, or null.</summary>
        public Flight FlightAt(Vector2 point, float reach) => flights.At(MapTurn.In(point), reach, out _);
        public Vector2? PlanesOf(int province) => labels.PlanesOf(province) is { } at ? MapTurn.Out(at) : null;
        /// <summary>The arrow of an order that is being dragged.</summary>
        public OrderArrow Arrow => arrow;
        public Army Held { set => armies.Held = value; }
        /// <summary>The army a general is about to be given to.</summary>
        public Army Marked { set => armies.Marked = value; }
        public Moods Moods => moods;
        public Army ArmyNear(Vector2 point, System.Func<Army, bool> such) => armies.Near(MapTurn.In(point), such);
        /// <summary>The piece of this army jumps up a little.</summary>
        public void Pop(Army army) => armies.Pop(army);
        public Vector2 HandleOf(Army army) => MapTurn.Out(armies.HandleOf(army));
        public void AddWay(List<Vector2> way, Army army, IReadOnlyList<int> route) => armies.AddWay(way, army, route);
        public void Select(Army army) => armies.Selected = army;
        /// <summary>Call after an order so the map shows it at once.</summary>
        public void RefreshArmies() => armies.Refresh();

        public Color CountryColor(int index) => colors[index];
        public Side SideOf(int country) => Sides.Of(world, viewer, country);
    }
}
