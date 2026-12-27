using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;

namespace Game
{
    /// <summary>City markers, city names and country names, laid out so that no two names overlap.</summary>
    public class MapLabels
    {
        class City
        {
            public int province;
            public Transform root;
            public Vector2 at;
            public TextMeshPro label;
            public Vector2 size;
            public bool capital;
            public int side;
            public SpriteRenderer flag;
            public GameObject icons;
            public Vector2 iconArea;
            /// <summary>Where the planes are drawn among the icons.</summary>
            public Vector2 planes;
            public int[] levels = new int[Balance.BuildingCount], units = new int[Balance.UnitCount];
            public bool army;
            /// <summary>A big flag flies here: the small one and the buildings wait.</summary>
            public bool bare;
        }

        class CountryLabel
        {
            public int country;
            public TextMeshPro text;
            public SpriteRenderer flag, mark;
            public Side side = Side.Unknown;
            public Vector2 at, size;
            public float flagHeight;

            /// <summary>Room for the name alone, or for the name with the flag above it.</summary>
            public Rect Area(Vector2 center, bool withFlag) =>
                withFlag ? Box(center, size) : Box(center + Vector2.down * (flagHeight / 2), size - new Vector2(0, flagHeight));
            public float weight;
        }

        public const float MarkerScale = .02f;
        const float TextPadding = .2f;
        const float FadeIn = .028f, FullIn = .045f, FullOut = .16f, FadeOut = .26f;

        const int PerRow = 3;
        const float BuildingSize = 5.4f, PlaneSize = 6.4f, IconSize = 8f, IconBottom = 1.7f, FlagWidth = 4.2f, CountryFlag = 1.9f;

        readonly List<City> cities = new();
        readonly City[] byProvince;
        readonly MapDraw draw;
        readonly GameArt art;
        readonly Material pipBack, pipFront;
        readonly Mesh pip;
        readonly List<CountryLabel> countryLabels = new();
        readonly List<Rect> placed = new();
        readonly HashSet<int> gone = new();
        readonly float cityLabelZoom, capitalLabelZoom;

        /// <summary>The province whose buildings find room first; -1 for none.</summary>
        public int Selected { get; set; } = -1;

        /// <summary>Closer than this the town shows its buildings itself.</summary>
        public const float CloseFrom = 3.85f;
        /// <summary>Whether armies stand below the name of this province.</summary>
        public System.Func<int, bool> Aside = _ => false;
        /// <summary>How much lower the name stands, in map units.</summary>
        public System.Func<int, float> Drop = _ => 0;
        /// <summary>Where the number of planes belongs while the town is shown.</summary>
        public System.Func<int, Vector2?> Hangar = _ => null;
        bool close;

        public MapLabels(MapData data, Transform parent, MapDraw draw, GameArt art, float cityZoom, float capitalZoom)
        {
            cityLabelZoom = cityZoom;
            capitalLabelZoom = capitalZoom;
            var disc = MapMeshes.Marker("Şehir", 10, .5f, 1f);
            var dark = draw.Fill(new Color(.06f, .07f, .08f), 0, 0);
            var white = draw.Fill(new Color(.95f, .93f, .86f), 0, 0);
            var gold = draw.Fill(new Color(1f, .82f, .35f), 0, 0);
            this.draw = draw;
            this.art = art;
            pipBack = dark;
            pipFront = gold;
            pip = disc;
            byProvince = new City[data.provinces.Length];
            for (int index = 0; index < data.provinces.Length; index++)
            {
                var p = data.provinces[index];
                var root = new GameObject("Şehir " + p.name).transform;
                root.SetParent(parent, false);
                root.localPosition = new Vector3(p.x, p.y);
                SpriteRenderer flag = null;
                if (p.capital)
                {
                    flag = art.Place(art.Flag(p.country), root, Vector2.zero, FlagWidth, MapDraw.OrderText);
                }
                else
                {
                    draw.Add("Dış", disc, dark, MapDraw.OrderText, root).transform.localScale = Vector3.one * 1.5f;
                    draw.Add("İç", disc, white, MapDraw.OrderText + 1, root);
                }
                var text = Text(p.name, root, p.capital ? 27 : 23, Color.white);
                text.fontStyle = p.capital ? FontStyles.Bold : FontStyles.Normal;
                cities.Add(byProvince[index] = new City { province = index, at = new Vector2(p.x, p.y), root = root, flag = flag, label = text, size = text.GetPreferredValues(), capital = p.capital });
            }
            cities.Sort((x, y) => y.capital.CompareTo(x.capital));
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
            c.label.color = dark ? new Color(.58f, .6f, .6f) : Color.white;
            if (c.flag) c.flag.color = dark ? new Color(.5f, .5f, .5f) : Color.white;
        }

        /// <summary>A capital flies the flag of whoever holds it.</summary>
        public void SetOwner(int province, int country)
        {
            var flag = byProvince[province].flag;
            if (flag) flag.sprite = art.Flag(country);
        }

        /// <summary>Hides the small flag and the buildings while a big flag flies over the city.</summary>
        public void SetBare(int province, bool bare)
        {
            var c = byProvince[province];
            c.bare = bare;
            if (c.flag) c.flag.enabled = !bare;
            if (c.icons) c.icons.SetActive(!bare);
        }

        /// <summary>Draws buildings with a pip per level and, above them, units with their number. Leaves the lowest place free for an army. Returns false when nothing changed.</summary>
        public bool SetIcons(int province, int[] levels, int[] units, bool army)
        {
            var c = byProvince[province];
            if (c.army == army && Same(c.levels, levels) && Same(c.units, units)) return false;
            c.army = army;
            c.levels = levels;
            c.units = units;
            Build(c);
            return true;
        }

        void Build(City c)
        {
            int[] levels = c.levels, units = c.units;
            bool army = c.army && !close;
            if (c.icons) Object.Destroy(c.icons);
            c.icons = new GameObject("Simgeler");
            c.icons.transform.SetParent(c.root, false);
            c.icons.SetActive(!c.bare);
            c.iconArea = army ? new Vector2(IconSize, MapArmies.Height) : Vector2.zero;

            if (!close) Row(c, levels, BuildingSize, (i, at) =>
            {
                art.Place(art.Of((Building)i), c.icons.transform, at, BuildingSize, MapDraw.OrderText);
                for (int k = 0; k < levels[i]; k++)
                {
                    var p = at + new Vector2((k - (levels[i] - 1) / 2f) * 1.05f, -BuildingSize * .42f);
                    Pip(c.icons, pipBack, 1, p, 1.2f);
                    Pip(c.icons, pipFront, 2, p, .8f);
                }
            });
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

        void Pip(GameObject under, Material material, int order, Vector2 at, float size)
        {
            var piece = draw.Add("Seviye", pip, material, MapDraw.OrderText + order, under.transform).transform;
            piece.localPosition = at;
            piece.localScale = Vector3.one * size;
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
            float scale = zoom * MarkerScale;
            if (close != zoom < CloseFrom)
            {
                close = !close;
                foreach (var c in cities) if (c.icons) Build(c);
            }
            foreach (var c in cities)
            {
                bool show = zoom < (c.capital ? capitalLabelZoom : cityLabelZoom);
                if (c.root.gameObject.activeSelf != show) c.root.gameObject.SetActive(show);
                c.root.localPosition = c.at - new Vector2(0, close ? Drop(c.province) : 0);
                if (c.army) placed.Add(Above(c, Aside(c.province) ? -MapArmies.AsideBy : 0, new Vector2(IconSize, MapArmies.Height), scale));
                if (!show) continue;
                c.root.localScale = Vector3.one * scale;
                var marker = (c.capital ? new Vector2(FlagWidth, FlagWidth * .75f) : Vector2.one * 1.6f) * scale;
                placed.Add(new Rect((Vector2)c.root.localPosition - marker / 2, marker));
            }
            // Buildings that would cover a neighbour's stay hidden until the player zooms in or picks the province.
            if (Selected >= 0) PlaceIcons(byProvince[Selected], scale);
            foreach (var c in cities)
                if (Selected < 0 || c != byProvince[Selected]) PlaceIcons(c, scale);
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
                if (c.capital && c.root.gameObject.activeSelf) PlaceCity(c, scale);
            foreach (var c in cities)
                if (!c.capital && c.root.gameObject.activeSelf) PlaceCity(c, scale);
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

        /// <summary>A name half under an army is worse than none.</summary>
        public void Cover(IReadOnlyList<Rect> armies)
        {
            foreach (var c in cities)
            {
                if (!c.root.gameObject.activeSelf || !c.label.enabled) continue;
                float scale = c.root.localScale.x;
                var size = c.size * (.8f * scale);
                var box = new Rect((Vector2)c.root.localPosition + (Vector2)c.label.rectTransform.localPosition * scale - size / 2, size);
                bool under = false;
                for (int i = 0; i < armies.Count && !under; i++) under = armies[i].Overlaps(box);
                float alpha = under ? 0 : 1;
                if (c.label.alpha != alpha) c.label.alpha = alpha;
            }
        }

        void PlaceCity(City c, float scale)
        {
            float pad = c.size.y * TextPadding / 2;
            float side = c.size.x / 2 + pad + (c.capital ? FlagWidth / 2 + .1f : .9f), vertical = c.size.y / 2 + pad + (c.capital ? FlagWidth * .375f + .05f : .85f);
            c.label.enabled = false;
            // The side used last is tried first, so a name stays put while the player zooms.
            for (int k = 0, first = c.side; k < 4 && !c.label.enabled; k++)
            {
                int i = k == 0 ? first : k <= first ? k - 1 : k;
                var offset = i == 0 ? new Vector2(0, -vertical) : i == 1 ? new Vector2(0, vertical) : new Vector2(i == 2 ? side : -side, 0);
                if (!TryCity(c, scale, offset)) continue;
                c.label.enabled = true;
                c.side = i;
            }
        }

        bool TryCity(City c, float scale, Vector2 offset)
        {
            if (!Reserve(Box((Vector2)c.root.localPosition + offset * scale, c.size * scale))) return false;
            c.label.rectTransform.localPosition = offset;
            return true;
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
                c.text.rectTransform.localPosition = c.at + Vector2.down * (c.flag.transform.localScale.x * .375f);
            }
        }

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
