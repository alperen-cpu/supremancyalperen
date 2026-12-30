using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>City signs and country names, laid out so that no two overlap. The player's own cities always show.</summary>
    public class MapLabels
    {
        class City
        {
            public int province;
            public Transform root;
            public Vector2 at;
            /// <summary>The whole sign with the name, the small one without, and a dot for foreign towns.</summary>
            public GameObject sign, badge, dot;
            public MeshRenderer signRim, badgeRim;
            /// <summary>Where it lies on the map; its place here turns with that.</summary>
            public Vector2 map;
            public Renderer signHouse, badgeHouse;
            public SortingGroup group;
            public TextMeshPro label;
            public float width;
            public bool capital, own, can, dark;
            public SpriteRenderer flag;
            public GameObject plus;
            public GameObject icons;
            public Vector2 iconArea;
            /// <summary>Where the planes are drawn among the icons.</summary>
            public Vector2 planes;
            public int[] units = new int[Balance.UnitCount];
            public bool army;
            /// <summary>A big flag flies here: the small one and the planes wait.</summary>
            public bool bare;
            /// <summary>The sign found room, and an army stands on it.</summary>
            public bool fits, under;
            /// <summary>An army needs the room of even the small sign: one of a city, or one that passes by.</summary>
            public bool hidden, passed;
        }

        class CountryLabel
        {
            public int country;
            public TextMeshPro text;
            public SpriteRenderer flag, mark;
            public Side side = Side.Unknown;
            public Vector2 map, at, size;
            public float flagHeight;

            /// <summary>Room for the name alone, or for the name with the flag above it.</summary>
            public Rect Area(Vector2 center, bool withFlag) =>
                withFlag ? Box(center, size) : Box(center + Vector2.down * (flagHeight / 2), size - new Vector2(0, flagHeight));
            public float weight;
        }

        public const float MarkerScale = .02f;
        /// <summary>Signs and armies are drawn larger on a wide, low screen, where the same share of its height is less for a finger.</summary>
        public static float Grow { get; set; } = 1;
        const float TextPadding = .2f;
        const float FadeIn = .028f, FullIn = .045f, FullOut = .16f, FadeOut = .26f;

        const int PerRow = 3;
        const float PlaneSize = 6.4f, IconSize = 8f, IconBottom = 1.7f, FlagWidth = 4.2f, CountryFlag = 1.9f;
        // A sign: its height, where its middle lies below the city, and what stands in it.
        const float SignHigh = 2.5f, SignY = -.55f, HouseWide = 1.9f, SignFlag = 1.75f, SignText = 14.5f, OwnFrom = 30;
        const int OrderOwn = MapDraw.OrderText + 14;

        readonly List<City> cities = new();
        readonly City[] byProvince;
        readonly MapDraw draw;
        readonly GameArt art;
        readonly Material dark, gold, grey, dim, white, pale, green;
        readonly Mesh disc, star, house, badge, badgeRim, plus;
        readonly List<CountryLabel> countryLabels = new();
        readonly List<Rect> placed = new(), signs = new(), ownSigns = new(), posts = new();
        readonly HashSet<int> gone = new();
        readonly float cityLabelZoom, capitalLabelZoom;

        /// <summary>The province whose sign finds room first; -1 for none.</summary>
        public int Selected { get; set; } = -1;

        /// <summary>Closer than this the town itself is drawn.</summary>
        public const float CloseFrom = 3.85f;
        /// <summary>Whether armies stand below the name of this province.</summary>
        public System.Func<int, bool> Aside = _ => false;
        /// <summary>How much lower the name stands, in map units.</summary>
        public System.Func<int, float> Drop = _ => 0;
        /// <summary>Where the number of planes belongs while the town is shown.</summary>
        public System.Func<int, Vector2?> Hangar = _ => null;
        bool close;

        /// <summary>Every sign that is to be seen, of any country, and the planes of the player.</summary>
        public readonly List<Rect> Names = new();

        /// <summary>Where the signs of the player's own cities are.</summary>
        public IReadOnlyList<Rect> OwnSigns => ownSigns;

        public MapLabels(MapData data, Transform parent, MapDraw draw, GameArt art, float cityZoom, float capitalZoom)
        {
            cityLabelZoom = cityZoom;
            capitalLabelZoom = capitalZoom;
            this.draw = draw;
            this.art = art;
            disc = MapMeshes.Marker("Şehir", 10, .5f, 1f);
            star = MapMeshes.Marker("Yıldız", 5, .92f, .45f);
            house = House();
            badge = MapArmies.Plate(SignHigh, SignHigh, .4f);
            badgeRim = MapArmies.Plate(SignHigh + .4f, SignHigh + .4f, .5f);
            plus = MapMeshes.Boxes("Artı", -.62f, -.16f, 1.24f, .32f, -.16f, -.62f, .32f, 1.24f);
            dark = draw.Fill(new Color(.066f, .094f, .11f), 0, 0);
            gold = draw.Fill(new Color(.85f, .67f, .27f), 0, 0);
            grey = draw.Fill(new Color(.43f, .45f, .46f), 0, 0);
            dim = draw.Fill(new Color(.25f, .27f, .28f), 0, 0);
            white = draw.Fill(new Color(.95f, .93f, .86f), 0, 0);
            pale = draw.Fill(new Color(.58f, .6f, .59f), 0, 0);
            green = draw.Fill(new Color(.31f, .62f, .23f), 0, 0);
            byProvince = new City[data.provinces.Length];
            for (int index = 0; index < data.provinces.Length; index++) cities.Add(byProvince[index] = Raise(data.provinces[index], index, parent));
            for (int i = 0; i < data.countries.Length; i++)
            {
                var c = data.countries[i];
                var text = Text(c.label, parent, c.size * 6.5f, Color.white);
                text.rectTransform.localPosition = new Vector3(c.x, c.y);
                text.characterSpacing = 12;
                text.fontStyle = FontStyles.Bold;
                var size = text.GetPreferredValues();
                float flagWidth = size.y * CountryFlag;
                var flag = art.Place(art.Flag(i), text.transform, new Vector2(0, size.y * .5f + flagWidth * .36f), flagWidth, MapDraw.OrderText);
                var mark = art.Place(null, text.transform, flag.transform.localPosition + new Vector3(flagWidth * .95f, 0), flagWidth * .85f, MapDraw.OrderText);
                size.y += flagWidth * .75f;
                countryLabels.Add(new CountryLabel { country = i, text = text, flag = flag, mark = mark, at = new Vector2(c.x, c.y), size = size, flagHeight = flagWidth * .75f, weight = c.size + (c.playable ? 10 : 0) });
            }
            countryLabels.Sort((x, y) => y.weight.CompareTo(x.weight));
            FixCountries();
        }

        /// <summary>Two houses with pitched roofs and a tower between them, with holes for the windows.</summary>
        static Mesh House()
        {
            var flat = new List<float>();
            var tris = new List<int>();
            void Part(params float[] corners)
            {
                int n = flat.Count / 2;
                flat.AddRange(corners);
                for (int i = 2; i < corners.Length / 2; i++) tris.AddRange(new[] { n, n + i - 1, n + i });
            }
            void Box(float x, float y, float u, float v) => Part(x, y, x, v, u, v, u, y);
            Part(-.95f, 0, -.58f, .36f, -.21f, 0);
            Box(-.86f, -.75f, -.68f, 0);
            Box(-.48f, -.75f, -.3f, 0);
            Box(-.68f, -.3f, -.48f, 0);
            Box(-.2f, -.75f, -.08f, .85f);
            Box(.08f, -.75f, .22f, .85f);
            foreach (float y in new[] { -.75f, -.32f, .12f, .6f }) Box(-.08f, y, .08f, y + .25f);
            Part(.27f, .1f, .61f, .44f, .95f, .1f);
            Box(.34f, -.75f, .52f, .1f);
            Box(.7f, -.75f, .88f, .1f);
            Box(.52f, -.3f, .7f, .1f);
            return MapMeshes.Fill("Ev", flat.ToArray(), tris.ToArray());
        }

        City Raise(ProvinceData p, int index, Transform parent)
        {
            var c = new City { province = index, map = new Vector2(p.x, p.y), at = new Vector2(p.x, p.y), capital = p.capital };
            c.root = new GameObject("Şehir " + p.name).transform;
            c.root.SetParent(parent, false);
            c.root.localPosition = c.at;
            c.group = c.root.gameObject.AddComponent<SortingGroup>();
            c.group.sortingOrder = MapDraw.OrderText;

            GameObject Under(string name, float y)
            {
                var o = new GameObject(name);
                o.transform.SetParent(c.root, false);
                o.transform.localPosition = new Vector3(0, y);
                return o;
            }
            MeshRenderer Part(string name, Mesh mesh, Material material, int order, GameObject under, float x = 0, float y = 0)
            {
                var part = draw.Add(name, mesh, material, order, under.transform);
                part.transform.localPosition = new Vector3(x, y);
                return part.GetComponent<MeshRenderer>();
            }

            c.sign = Under("Tabela", SignY);
            c.label = Text(p.name, c.sign.transform, SignText, Color.white);
            c.label.fontStyle = FontStyles.Bold;
            c.label.outlineWidth = 0;
            float text = c.label.GetPreferredValues().x, flag = p.capital ? SignFlag + .3f : 0;
            c.width = .45f + HouseWide + .3f + flag + text + .95f;
            float x = -c.width / 2 + .45f;
            c.signRim = Part("Çerçeve", MapArmies.Plate(c.width + .4f, SignHigh + .4f, .5f), grey, 0, c.sign);
            Part("Zemin", MapArmies.Plate(c.width, SignHigh, .4f), dark, 1, c.sign);
            c.signHouse = Part("Şehir", p.capital ? star : house, p.capital ? gold : white, 2, c.sign, x + HouseWide / 2);
            x += HouseWide + .3f;
            if (p.capital) c.flag = art.Place(art.Flag(p.country), c.sign.transform, new Vector2(x + SignFlag / 2, 0), SignFlag, 2);
            x += flag;
            c.label.rectTransform.localPosition = new Vector3(x + text / 2, 0);
            c.label.sortingOrder = 3;

            c.badge = Under("Rozet", SignY);
            c.badgeRim = Part("Çerçeve", badgeRim, grey, 0, c.badge);
            Part("Zemin", badge, dark, 1, c.badge);
            c.badgeHouse = Part("Şehir", p.capital ? star : house, p.capital ? gold : white, 2, c.badge);

            c.dot = Under("Nokta", 0);
            Part("Dış", disc, dark, 0, c.dot).transform.localScale = Vector3.one * 1.9f;
            Part("İç", disc, white, 1, c.dot).transform.localScale = Vector3.one * 1.3f;

            c.plus = Under("Geliştir", SignY + .95f);
            Part("Çerçeve", disc, white, 4, c.plus).transform.localScale = Vector3.one * 2.5f;
            Part("Zemin", disc, green, 5, c.plus).transform.localScale = Vector3.one * 2.15f;
            Part("Artı", plus, white, 6, c.plus);
            Show(c);
            return c;
        }

        /// <summary>Which of its signs a city shows.</summary>
        void Show(City c)
        {
            bool sign = c.fits && !c.under, badge = !sign && c.own && !c.hidden && !c.passed, dot = !sign && !c.own && !c.under;
            if (c.sign.activeSelf != sign) c.sign.SetActive(sign);
            if (c.badge.activeSelf != badge) c.badge.SetActive(badge);
            if (c.dot.activeSelf != dot) c.dot.SetActive(dot);
            bool add = c.own && c.can && (sign || badge);
            if (c.plus.activeSelf != add) c.plus.SetActive(add);
            if (add) c.plus.transform.localPosition = new Vector3((sign ? c.width : SignHigh) / 2 + .55f, c.plus.transform.localPosition.y);
        }

        void Colour(City c)
        {
            c.label.color = c.dark ? new Color(.68f, .7f, .68f) : Color.white;
            c.signRim.sharedMaterial = c.badgeRim.sharedMaterial = c.own ? gold : c.dark ? dim : grey;
            if (!c.capital) c.signHouse.sharedMaterial = c.badgeHouse.sharedMaterial = c.dark ? pale : white;
            if (c.flag) c.flag.color = c.dark ? new Color(.6f, .6f, .6f) : Color.white;
        }

        /// <summary>Own cities have a golden sign in front of the armies, and a green mark where something can be built.</summary>
        public void SetOwn(int province, bool own, bool can)
        {
            var c = byProvince[province];
            if (c.own == own && c.can == can) return;
            (c.own, c.can) = (own, can);
            c.group.sortingOrder = own ? OrderOwn : MapDraw.OrderText;
            Colour(c);
            Show(c);
        }

        /// <summary>The city whose sign is at this point, or -1.</summary>
        public int CityAt(Vector2 point)
        {
            int best = -1;
            float least = float.MaxValue;
            foreach (var c in cities)
            {
                bool sign = c.sign.activeInHierarchy;
                if (!sign && !c.badge.activeInHierarchy) continue;
                // A finger is thicker than a sign; above it stands the army, so most of the room is below.
                var d = (point - (Vector2)c.root.localPosition) / c.root.localScale.x - new Vector2(0, SignY);
                float side = (sign ? c.width : SignHigh) / 2;
                bool mark = c.plus.activeSelf && Vector2.Distance(d, new Vector2(side + .55f, .95f)) < 1.7f;
                if (!mark && (Mathf.Abs(d.x) > side + .6f || d.y > SignHigh / 2 + .35f || d.y < -SignHigh / 2 - 1.1f)) continue;
                d.x /= side;
                if (d.sqrMagnitude >= least) continue;
                least = d.sqrMagnitude;
                best = c.province;
            }
            return best;
        }

        /// <summary>Names of enemies and allies take their colour and a badge; unknown countries fade.</summary>
        public void SetSide(int country, Side side)
        {
            var c = countryLabels.Find(l => l.country == country);
            c.side = side;
            var color = side == Side.Unknown ? new Color(.62f, .64f, .64f) : Color.Lerp(side.Bright(), Color.white, side == Side.Own ? .55f : .35f);
            c.text.color = color;
            c.mark.sprite = side == Side.Enemy ? art.Of(Icon.War) : side == Side.Ally ? art.Of(Icon.Alliance) : null;
        }

        public void SetCityShade(int province, bool dark)
        {
            var c = byProvince[province];
            c.dark = dark;
            Colour(c);
        }

        /// <summary>A capital flies the flag of whoever holds it.</summary>
        public void SetOwner(int province, int country)
        {
            var flag = byProvince[province].flag;
            if (flag) flag.sprite = art.Flag(country);
        }

        /// <summary>Hides the small flag and the planes while a big flag flies over the city.</summary>
        public void SetBare(int province, bool bare)
        {
            var c = byProvince[province];
            c.bare = bare;
            if (c.flag) c.flag.enabled = !bare;
            if (c.icons) c.icons.SetActive(!bare);
        }

        /// <summary>Draws units with their number. Leaves the lowest place free for an army. Returns false when nothing changed.</summary>
        public bool SetIcons(int province, int[] units, bool army)
        {
            var c = byProvince[province];
            if (c.army == army && Same(c.units, units)) return false;
            c.army = army;
            c.units = units;
            Build(c);
            return true;
        }

        void Build(City c)
        {
            var units = c.units;
            bool army = c.army && !close;
            if (c.icons) Object.Destroy(c.icons);
            c.icons = new GameObject("Simgeler");
            c.icons.transform.SetParent(c.root, false);
            c.icons.SetActive(!c.bare);
            c.iconArea = army ? new Vector2(IconSize, MapArmies.Height) : Vector2.zero;

            Row(c, units, PlaneSize, (i, at) =>
            {
                if (i == (int)Unit.Plane) c.planes = at;
                art.Place(art.Of((Unit)i), c.icons.transform, at, PlaneSize, MapDraw.OrderText);
                var count = Text(units[i].ToString(), c.icons.transform, 32, Color.white);
                count.fontStyle = FontStyles.Bold;
                count.rectTransform.localPosition = at + new Vector2(PlaneSize * .36f, -PlaneSize * .26f);
                count.sortingOrder = MapDraw.OrderText + 3;
            });
        }

        /// <summary>Where the planes of a province are drawn, or null.</summary>
        public Vector2? PlanesOf(int province)
        {
            var c = byProvince[province];
            if (c.units[(int)Unit.Plane] == 0 || !c.icons || !c.icons.activeInHierarchy) return null;
            return c.root.localPosition + ((Vector3)c.planes + c.icons.transform.localPosition) * c.root.localScale.x;
        }

        /// <summary>The province whose planes are drawn at this point, or -1.</summary>
        /// <param name="reach">Map units a finger may be off; seen from close up the airfield counts, too.</param>
        public int PlanesAt(Vector2 point, float reach)
        {
            int best = -1;
            float least = float.MaxValue;
            foreach (var c in cities)
            {
                if (PlanesOf(c.province) is not { } at) continue;
                float far = Vector2.Distance(at, point), most = Mathf.Max(reach, PlaneSize * .62f * c.root.localScale.x);
                if (reach > 0 && Hangar(c.province) is { } field)
                {
                    field.y -= 78 * BattleEffects.Point;
                    far = Mathf.Min(far, Vector2.Distance(field, point));
                    most = Mathf.Max(most, 70 * BattleEffects.Point);
                }
                if (far > most || far >= least) continue;
                least = far;
                best = c.province;
            }
            return best;
        }

        static bool Same(int[] a, int[] b)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>Rows of at most <see cref="PerRow"/> pictures, stacked on what the city shows already.</summary>
        static void Row(City c, int[] amounts, float size, System.Action<int, Vector2> place)
        {
            int count = 0;
            foreach (int a in amounts) if (a > 0) count++;
            if (count == 0) return;
            int rows = (count + PerRow - 1) / PerRow, k = 0;
            for (int i = 0; i < amounts.Length; i++)
            {
                if (amounts[i] == 0) continue;
                int row = k / PerRow, inRow = Mathf.Min(PerRow, count - row * PerRow);
                place(i, new Vector2((k % PerRow - (inRow - 1) / 2f) * size, IconBottom + c.iconArea.y + (rows - row - .5f) * size));
                k++;
            }
            c.iconArea = new Vector2(Mathf.Max(c.iconArea.x, Mathf.Min(count, PerRow) * size), c.iconArea.y + rows * size);
        }

        /// <summary>Hides the name of a country that has no land left.</summary>
        public void SetGone(int country, bool isGone)
        {
            if (isGone) gone.Add(country); else gone.Remove(country);
        }

        /// <summary>Country names never move; capitals, then cities, fit around them. A name that finds no free spot is hidden until the player zooms in.</summary>
        public void Layout(float zoom)
        {
            placed.Clear();
            posts.Clear();
            float scale = zoom * MarkerScale * Grow;
            if (close != zoom < CloseFrom)
            {
                close = !close;
                foreach (var c in cities) if (c.icons) Build(c);
            }
            foreach (var c in cities)
            {
                bool show = c.own ? zoom < OwnFrom : zoom < (c.capital ? capitalLabelZoom : cityLabelZoom);
                if (c.root.gameObject.activeSelf != show) c.root.gameObject.SetActive(show);
                c.root.localPosition = c.at - new Vector2(0, close ? Drop(c.province) : 0);
                if (c.army) placed.Add(Above(c, Aside(c.province) ? -MapArmies.AsideBy : 0, new Vector2(IconSize, MapArmies.Height), scale));
                if (c.army) posts.Add(MapArmies.Post((Vector2)c.root.localPosition - new Vector2(0, Aside(c.province) ? MapArmies.AsideBy * scale : 0), zoom));
                c.root.localScale = Vector3.one * scale;
            }
            // Own signs lie in front of the armies: they only make way for each other.
            signs.Clear();
            if (Selected >= 0) PlaceSign(byProvince[Selected], scale);
            for (int pass = 0; pass < 3; pass++)
                foreach (var c in cities)
                    if (c.own && c.province != Selected && (c.capital ? 0 : c.can ? 1 : 2) == pass) PlaceSign(c, scale);
            placed.AddRange(signs);
            // A little lower than they are, so that the army of the city itself fits right above.
            ownSigns.Clear();
            foreach (var sign in signs) ownSigns.Add(new Rect(sign.x, sign.y, sign.width, sign.height - .12f * scale));
            // Planes that would cover a neighbour's stay hidden until the player zooms in or picks the province.
            if (Selected >= 0) PlaceIcons(byProvince[Selected], scale);
            foreach (var c in cities)
                if (Selected < 0 || c != byProvince[Selected]) PlaceIcons(c, scale);
            foreach (var c in cities)
                if (!c.own && c.capital && c.province != Selected) PlaceSign(c, scale);
            foreach (var c in countryLabels)
            {
                float relative = c.text.fontSize / 6.5f / zoom;
                float alpha = Mathf.InverseLerp(FadeIn, FullIn, relative) * (1 - Mathf.InverseLerp(FullOut, FadeOut, relative)) * .85f;
                // Close up, the flag on the capital takes over from the one above the name.
                float flagAlpha = alpha * Mathf.InverseLerp(capitalLabelZoom, capitalLabelZoom * 1.3f, zoom);
                bool withFlag = flagAlpha > .02f;
                c.text.enabled = alpha > .05f && !gone.Contains(c.country) && Reserve(c.Area(c.at, withFlag));
                if (c.side == Side.Unknown) alpha *= .75f;
                c.text.alpha = alpha;
                c.flag.enabled = c.text.enabled && withFlag;
                float shade = c.side == Side.Unknown ? .55f : 1;
                c.flag.color = new Color(shade, shade, shade, flagAlpha);
                c.mark.enabled = c.flag.enabled;
                c.mark.color = new Color(1, 1, 1, flagAlpha);
            }
            foreach (var c in cities)
                if (!c.own && !c.capital && c.province != Selected) PlaceSign(c, scale);
        }

        static Rect Above(City c, float from, Vector2 size, float scale) =>
            new((Vector2)c.root.localPosition + new Vector2(-size.x / 2, IconBottom + from) * scale, size * scale);

        void PlaceIcons(City c, float scale)
        {
            if (!c.icons || !c.root.gameObject.activeSelf) return;
            if (close)
            {
                var hangar = Hangar(c.province);
                if (hangar is { } h) c.icons.transform.localPosition = (h - (Vector2)c.root.localPosition) / scale - new Vector2(0, IconBottom + PlaneSize / 2);
                bool planes = !c.bare && hangar != null;
                if (c.icons.activeSelf != planes) c.icons.SetActive(planes);
                return;
            }
            float from = c.army ? MapArmies.Height : 0;
            var size = c.iconArea - new Vector2(0, from);
            bool show = !c.bare && size.y > .1f && Reserve(Above(c, from + .1f, size - new Vector2(0, .1f), scale));
            if (c.icons.activeSelf != show) c.icons.SetActive(show);
        }

        /// <summary>A foreign name half under an army is worse than none. Armies avoid the player's own signs; where one could not, the sign makes way.</summary>
        public void Cover(IReadOnlyList<Rect> armies)
        {
            Names.Clear();
            foreach (var c in cities)
            {
                if (!c.root.gameObject.activeSelf) continue;
                float scale = c.root.localScale.x;
                bool Under(Rect box)
                {
                    // As in Layout: an army may stand right on top of a sign of the player.
                    if (c.own) box.height -= .12f * scale;
                    for (int i = 0; i < armies.Count; i++) if (armies[i].Overlaps(box)) return true;
                    return false;
                }
                bool open = !c.own || c.province != Selected;
                c.under = open && c.fits && Under(SignBox(c, scale));
                var small = new Rect((Vector2)c.root.localPosition + new Vector2(-SignHigh / 2, SignY - SignHigh / 2 - .2f) * scale, new Vector2(SignHigh, SignHigh + .4f) * scale);
                c.passed = c.own && open && !c.hidden && (c.under || !c.fits) && Under(small);
                Show(c);
                if (c.sign.activeSelf) Names.Add(SignBox(c, scale));
                else if (c.badge.activeSelf) Names.Add(small);
                float over = c.army ? MapArmies.Height : 0;
                if (!close && c.icons && c.icons.activeSelf) Names.Add(Above(c, over, c.iconArea - new Vector2(0, over), scale));
            }
        }

        /// <param name="margin">Extra room around the sign, in label units.</param>
        static Rect SignBox(City c, float scale, float margin = 0)
        {
            var size = new Vector2(c.width + .4f + 2 * margin, SignHigh + .4f + 2 * margin) * scale;
            return new Rect((Vector2)c.root.localPosition + new Vector2(0, SignY * scale) - size / 2, size);
        }

        /// <summary>Armies stand where they are; the signs of cities make way.</summary>
        bool OnPost(Rect box)
        {
            foreach (var post in posts) if (post.Overlaps(box)) return true;
            return false;
        }

        /// <summary>The whole sign where it covers no other; the player's own cities keep at least the small one.</summary>
        void PlaceSign(City c, float scale)
        {
            if (!c.root.gameObject.activeSelf) return;
            var box = SignBox(c, scale, c.own ? 0 : .3f);
            c.fits = true;
            c.hidden = false;
            foreach (var other in c.own ? signs : placed) c.fits &= !other.Overlaps(box);
            bool picked = c.province == Selected;
            if (c.own && !picked) c.fits &= !OnPost(box);
            if (!c.fits)
            {
                // Smaller, and still in the way of others.
                box.xMin = c.root.localPosition.x - SignHigh / 2 * scale;
                box.width = SignHigh * scale;
                c.hidden = c.own && !picked && OnPost(box);
            }
            if (c.hidden)
            {
                Show(c);
                return;
            }
            (c.own ? signs : placed).Add(box);
            Show(c);
        }

        /// <summary>Gives every country name one spot for good: near its anchor, clear of capitals and of other names at every zoom it is visible.</summary>
        void FixCountries()
        {
            var taken = new List<(Rect box, float from, float to)>();
            foreach (var c in countryLabels)
            {
                float size = c.text.fontSize / 6.5f, from = size / FadeOut, to = size / FadeIn;
                Vector2 anchor = c.at;
                float best = float.MaxValue;
                for (int y = -6; y <= 6; y++)
                    for (int x = -4; x <= 4; x++)
                    {
                        var at = anchor + new Vector2(x * .12f * c.size.x, y * .25f * c.size.y);
                        var box = Box(at, c.size);
                        var name = c.Area(at, false);
                        float cost = 2 * (at - anchor).magnitude / c.size.y;
                        foreach (var other in taken)
                            if (other.from < to && other.to > from && other.box.Overlaps(box)) cost += 8;
                        for (float zoom = from; zoom < Mathf.Min(to, capitalLabelZoom); zoom *= 1.15f)
                            foreach (var city in cities)
                            {
                                if (!city.capital) break;
                                // Room for the flag and for an army standing above it.
                                float scale = zoom * MarkerScale;
                                var marker = new Rect(-IconSize / 2 * scale, -FlagWidth * .375f * scale, IconSize * scale, (FlagWidth * .375f + IconBottom + MapArmies.Height) * scale);
                                marker.position += (Vector2)city.root.localPosition;
                                if (name.Overlaps(marker)) cost += 1;
                            }
                        if (cost >= best) continue;
                        best = cost;
                        c.at = at;
                    }
                taken.Add((Box(c.at, c.size), from, to));
                c.map = c.at;
                Hang(c);
            }
        }

        /// <summary>The map has been turned; the next <see cref="Layout"/> finds room again.</summary>
        public void Turn()
        {
            foreach (var c in cities) c.at = MapTurn.In(c.map);
            foreach (var c in countryLabels)
            {
                c.at = MapTurn.In(c.map);
                Hang(c);
            }
        }

        static void Hang(CountryLabel c) => c.text.rectTransform.localPosition = c.at + Vector2.down * (c.flag.transform.localScale.x * .375f);

        bool Reserve(Rect box)
        {
            foreach (var other in placed)
                if (other.Overlaps(box)) return false;
            placed.Add(box);
            return true;
        }

        static Rect Box(Vector2 center, Vector2 size)
        {
            size += Vector2.one * (size.y * TextPadding);
            return new Rect(center - size / 2, size);
        }

        public static TextMeshPro Text(string content, Transform parent, float size, Color color)
        {
            var go = new GameObject("Yazı " + content);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshPro>();
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(1, 1);
            text.sortingOrder = MapDraw.OrderText + 2;
            text.outlineWidth = .22f;
            text.outlineColor = new Color32(12, 14, 16, 230);
            return text;
        }
    }
}
