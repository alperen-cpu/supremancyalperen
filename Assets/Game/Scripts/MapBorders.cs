using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>Every line on the map. Coasts never change; the rest follows owners and diplomacy.</summary>
    public class MapBorders
    {
        /// <summary>One set of the lines that follow owners and diplomacy.</summary>
        class Layers
        {
            public MeshFilter[] tint, sides;
            public MeshFilter province, country, glow, wire;
            /// <summary>Copies made for a spreading conquest; null for the lines of the whole map.</summary>
            public List<Material> own;
        }

        class Strips
        {
            public readonly StripBuilder[] tint;
            public readonly StripBuilder[] sides = { new(), new(), new() };
            public readonly StripBuilder province = new(), country = new(), glow = new(), wire = new();
            public Strips(int countries) => tint = new StripBuilder[countries];
        }

        readonly MapData data;
        readonly MapDraw draw;
        readonly float[][] wirePaths;
        readonly Color[] colors;
        readonly Material[] tintMaterials, sideMaterials = new Material[3];
        readonly Material provinceMaterial, countryMaterial, glowMaterial, wireMaterial;
        readonly Layers all;
        readonly Dictionary<Conquest, (Layers old, Layers next)> spreading = new();

        public MapBorders(MapData data, MapDraw draw, Shader wireShader, Color[] colors, Color sea, Color shallow)
        {
            this.data = data;
            this.draw = draw;
            this.colors = colors;
            wirePaths = new float[data.borders.Length][];

            var shore = new StripBuilder();
            var coast = new StripBuilder();
            foreach (var b in data.borders)
            {
                if (b.b != -1) continue;
                shore.Add(StripBuilder.Subdivide(b.p, .06f), 0, 1, false, 24);
                coast.Add(b.p, -1, 1, false);
            }
            draw.Add("Sığ su", shore.Build("Sığ su"), MapDraw.Ground(draw.Line(shallow, sea, .45f, 0, 1, 0, BlendOp.Max)), MapDraw.OrderShore);
            draw.Add("Kıyılar", coast.Build("Kıyı"), MapDraw.Ground(draw.Line(new Color(.05f, .08f, .1f, .9f), .008f, .9f)), MapDraw.OrderCountry);

            tintMaterials = new Material[colors.Length];
            for (int i = 0; i < colors.Length; i++) tintMaterials[i] = MapDraw.Ground(draw.Line(Color.black, Color.black, .2f, 0, 1, i + 1, BlendOp.Min));
            provinceMaterial = MapDraw.Ground(draw.Line(new Color(.04f, .05f, .06f, .7f), .004f, .8f));
            countryMaterial = MapDraw.Ground(draw.Line(new Color(.05f, .05f, .06f, .95f), .006f, 1.4f));
            for (int i = 0; i < sideMaterials.Length; i++) sideMaterials[i] = MapDraw.Ground(draw.Line(((Side)i).Bright(), .035f, 3.2f));
            glowMaterial = MapDraw.Ground(draw.Line(new Color(.95f, .16f, .06f, .6f), new Color(.8f, .1f, .03f, 0), .26f, 7, 1, 0, BlendOp.Add));
            wireMaterial = new Material(wireShader);
            all = new Layers { tint = new MeshFilter[colors.Length], sides = new MeshFilter[3] };
            Warm();
        }

        /// <summary>Shows every kind of spreading line once, too small to be seen, so that the first conquest does not have to wait for its shaders.</summary>
        void Warm()
        {
            var strip = new StripBuilder();
            strip.Add(new[] { 0, 0, .001f, 0 }, -1, 1, false);
            var fill = draw.Fill(Color.clear, .1f, 0);
            fill.SetFloat("_Mask", 0);
            foreach (var m in new[] { tintMaterials[0], provinceMaterial, glowMaterial, wireMaterial, fill })
            {
                var material = new Material(m);
                material.EnableKeyword("_WAVE");
                // Everything lies inside a wave this large, and only what is outside is kept.
                material.SetVector(WaveId, new Vector4(0, 0, 1000, 1));
                var piece = draw.Add("Isınma", strip.Build("Isınma"), material, MapDraw.OrderShore);
                // In view wherever the camera is.
                piece.sharedMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000);
                Object.Destroy(piece.sharedMesh, 3);
                Object.Destroy(material, 3);
                Object.Destroy(piece.gameObject, 3);
            }
            Object.Destroy(fill);
        }

        public void Animate(float time)
        {
            var c = glowMaterial.color;
            c.a = .5f + .14f * Mathf.Sin(time * 2.2f);
            glowMaterial.color = c;
            foreach (var pair in spreading)
            {
                if (pair.Value.old != null) Move(pair.Value.old, pair.Key.Wave(1), c);
                Move(pair.Value.next, pair.Key.Wave(-1), c);
            }
        }

        static void Move(Layers layers, Vector4 wave, Color glow)
        {
            foreach (var m in layers.own) m.SetVector(WaveId, wave);
            if (layers.glow) layers.glow.GetComponent<MeshRenderer>().sharedMaterial.color = glow;
        }

        static readonly int WaveId = Shader.PropertyToID("_Wave");

        /// <summary>The old lines go and the new ones stay as they are; building all lines anew takes too long to do it for this.</summary>
        public void Settle(Conquest c)
        {
            if (!spreading.TryGetValue(c, out var pair) || pair.old == null) return;
            Remove(pair.old);
            foreach (var m in pair.next.own) m.DisableKeyword("_WAVE");
            spreading[c] = (null, pair.next);
        }

        /// <summary>Lines around land that is being taken are drawn twice: as they were outside the wave, and as they are inside it.</summary>
        public void Rebuild(World world, int viewer, List<Conquest> conquests)
        {
            for (int i = 0; i < colors.Length; i++)
            {
                // Known countries get a rim in the colour of their side; the dark ones keep a dull one.
                var side = Sides.Of(world, viewer, i);
                Color rim = side == Side.Unknown ? side.Land(colors[i]) * .6f : side.Bright() * (side == Side.Own ? .75f : .7f), land = side.Land(colors[i]) * 1.15f;
                rim.a = land.a = 1;
                tintMaterials[i].color = rim;
                tintMaterials[i].SetColor("_FadeColor", land);
                tintMaterials[i].SetFloat("_World", side == Side.Unknown ? .1f : .3f);
            }
            foreach (var pair in spreading)
            {
                if (pair.Value.old != null) Remove(pair.Value.old);
                Remove(pair.Value.next);
            }
            spreading.Clear();

            var strips = new Strips(colors.Length);
            var old = new Strips[conquests.Count];
            var next = new Strips[conquests.Count];
            for (int i = 0; i < data.borders.Length; i++)
            {
                var b = data.borders[i];
                if (b.a < 0) continue;
                int left = b.b >= 0 ? world.OwnerOf(b.b) : -1, right = world.OwnerOf(b.a);
                int holder = conquests.Count - 1;
                while (holder >= 0 && conquests[holder].Province != b.a && conquests[holder].Province != b.b) holder--;
                if (holder < 0)
                {
                    Add(strips, world, viewer, i, left, right);
                    continue;
                }
                Add(next[holder] ??= new Strips(colors.Length), world, viewer, i, left, right);
                Add(old[holder] ??= new Strips(colors.Length), world, viewer, i, Before(b.b, left), Before(b.a, right));
            }
            int Before(int province, int now)
            {
                foreach (var c in conquests) if (c.Province == province) return c.From;
                return now;
            }
            Set(all, strips);
            for (int i = 0; i < old.Length; i++)
            {
                if (old[i] == null) continue;
                Layers Fresh() => new() { tint = new MeshFilter[colors.Length], sides = new MeshFilter[3], own = new List<Material>() };
                var pair = (Fresh(), Fresh());
                Set(pair.Item1, old[i]);
                Set(pair.Item2, next[i]);
                spreading[conquests[i]] = pair;
            }
        }

        void Add(Strips to, World world, int viewer, int border, int left, int right)
        {
            var b = data.borders[border];
            if (left == right)
            {
                to.province.Add(b.p, -1, 1, false);
                return;
            }
            (to.tint[right] ??= new StripBuilder()).Add(b.p, 0, -1, false);
            if (left >= 0) (to.tint[left] ??= new StripBuilder()).Add(b.p, 0, 1, false);
            var mine = Sides.Of(world, viewer, right);
            if (mine != Side.Unknown) to.sides[(int)mine].Add(b.p, 0, -1, false);
            var theirs = left >= 0 ? Sides.Of(world, viewer, left) : Side.Unknown;
            if (theirs != Side.Unknown) to.sides[(int)theirs].Add(b.p, 0, 1, false);
            if (b.b == -1) return;

            var relation = left >= 0 ? world.RelationOf(left, right) : Relation.Peace;
            to.country.Add(b.p, -1, 1, false);
            if (relation != Relation.War) return;
            var path = wirePaths[border] ??= StripBuilder.Smooth(StripBuilder.Subdivide(b.p, .05f), 10);
            to.glow.Add(path, 0, -1, false, 8);
            to.glow.Add(path, 0, 1, false, 8);
            to.wire.Add(path, -1, 1, false, 4);
        }

        void Set(Layers layers, Strips strips)
        {
            for (int i = 0; i < colors.Length; i++) Set(layers, ref layers.tint[i], strips.tint[i], "Kenar", tintMaterials[i], MapDraw.OrderTint);
            Set(layers, ref layers.province, strips.province, "Eyalet sınırları", provinceMaterial, MapDraw.OrderProvince);
            Set(layers, ref layers.country, strips.country, "Ülke sınırları", countryMaterial, MapDraw.OrderCountry);
            for (int i = 0; i < strips.sides.Length; i++) Set(layers, ref layers.sides[i], strips.sides[i], "Taraf sınırı", sideMaterials[i], MapDraw.OrderCountry);
            Set(layers, ref layers.glow, strips.glow, "Savaş parlaması", glowMaterial, MapDraw.OrderGlow);
            Set(layers, ref layers.wire, strips.wire, "Dikenli tel", wireMaterial, MapDraw.OrderWire);
        }

        void Set(Layers layers, ref MeshFilter filter, StripBuilder strip, string name, Material material, int order)
        {
            bool empty = strip == null || strip.IsEmpty;
            if (filter && filter.sharedMesh) Object.Destroy(filter.sharedMesh);
            if (!filter)
            {
                if (empty) return;
                if (layers.own != null)
                {
                    material = new Material(material);
                    material.EnableKeyword("_WAVE");
                    layers.own.Add(material);
                }
                filter = draw.Add(name, null, material, order);
            }
            filter.sharedMesh = empty ? null : strip.Build(name);
        }

        static void Remove(Layers layers)
        {
            foreach (var m in layers.own) Object.Destroy(m);
            foreach (var f in layers.tint) Remove(f);
            foreach (var f in layers.sides) Remove(f);
            Remove(layers.province);
            Remove(layers.country);
            Remove(layers.glow);
            Remove(layers.wire);
        }

        static void Remove(MeshFilter filter)
        {
            if (!filter) return;
            Object.Destroy(filter.sharedMesh);
            Object.Destroy(filter.gameObject);
        }
    }
}
