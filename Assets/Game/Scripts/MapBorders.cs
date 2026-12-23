using Game.Rules;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>Every line on the map. Coasts never change; the rest follows owners and diplomacy.</summary>
    public class MapBorders
    {
        readonly MapData data;
        readonly float[][] wirePaths;
        readonly MeshFilter[] tint;
        readonly Color[] colors;
        readonly Material[] tintMaterials;
        readonly MeshFilter[] sides = new MeshFilter[3];
        readonly MeshFilter province, country, glow, wire;
        readonly Material glowMaterial;

        public MapBorders(MapData data, MapDraw draw, Shader wireShader, Color[] colors, Color sea, Color shallow)
        {
            this.data = data;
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
            draw.Add("Sığ su", shore.Build("Sığ su"), draw.Line(shallow, sea, .45f, 0, 1, 0, BlendOp.Max), MapDraw.OrderShore);
            draw.Add("Kıyılar", coast.Build("Kıyı"), draw.Line(new Color(.05f, .08f, .1f, .9f), .008f, .9f), MapDraw.OrderCountry);

            tint = new MeshFilter[colors.Length];
            tintMaterials = new Material[colors.Length];
            for (int i = 0; i < tint.Length; i++)
            {
                tintMaterials[i] = draw.Line(Color.black, Color.black, .2f, 0, 1, i + 1, BlendOp.Min);
                tint[i] = draw.Add("Kenar " + data.countries[i].name, null, tintMaterials[i], MapDraw.OrderTint);
            }
            province = draw.Add("Eyalet sınırları", null, draw.Line(new Color(.04f, .05f, .06f, .7f), .004f, .8f), MapDraw.OrderProvince);
            country = draw.Add("Ülke sınırları", null, draw.Line(new Color(.05f, .05f, .06f, .95f), .006f, 1.4f), MapDraw.OrderCountry);
            for (int i = 0; i < sides.Length; i++)
                sides[i] = draw.Add("Taraf sınırı " + (Side)i, null, draw.Line(((Side)i).Bright(), .035f, 3.2f), MapDraw.OrderCountry);
            glowMaterial = draw.Line(new Color(.95f, .16f, .06f, .6f), new Color(.8f, .1f, .03f, 0), .26f, 7, 1, 0, BlendOp.Add);
            glow = draw.Add("Savaş parlaması", null, glowMaterial, MapDraw.OrderGlow);
            wire = draw.Add("Dikenli tel", null, new Material(wireShader), MapDraw.OrderWire);
        }

        public void Animate(float time)
        {
            var c = glowMaterial.color;
            c.a = .5f + .14f * Mathf.Sin(time * 2.2f);
            glowMaterial.color = c;
        }

        public void Rebuild(World world, int viewer)
        {
            for (int i = 0; i < tint.Length; i++)
            {
                // Known countries get a rim in the colour of their side; the dark ones keep a dull one.
                var side = Sides.Of(world, viewer, i);
                Color rim = side == Side.Unknown ? side.Land(colors[i]) * .6f : side.Bright() * (side == Side.Own ? .75f : .7f), land = side.Land(colors[i]) * 1.15f;
                rim.a = land.a = 1;
                tintMaterials[i].color = rim;
                tintMaterials[i].SetColor("_FadeColor", land);
                tintMaterials[i].SetFloat("_World", side == Side.Unknown ? .1f : .3f);
            }
            var sideStrips = new[] { new StripBuilder(), new StripBuilder(), new StripBuilder() };
            var provinceStrip = new StripBuilder();
            var countryStrip = new StripBuilder();
            var glowStrip = new StripBuilder();
            var wireStrip = new StripBuilder();
            var tintStrips = new StripBuilder[tint.Length];
            for (int i = 0; i < tint.Length; i++) tintStrips[i] = new StripBuilder();

            for (int i = 0; i < data.borders.Length; i++)
            {
                var b = data.borders[i];
                if (b.a < 0) continue;
                int left = b.b >= 0 ? world.OwnerOf(b.b) : -1, right = world.OwnerOf(b.a);
                if (left == right)
                {
                    provinceStrip.Add(b.p, -1, 1, false);
                    continue;
                }
                tintStrips[right].Add(b.p, 0, -1, false);
                if (left >= 0) tintStrips[left].Add(b.p, 0, 1, false);
                var mine = Sides.Of(world, viewer, right);
                if (mine != Side.Unknown) sideStrips[(int)mine].Add(b.p, 0, -1, false);
                var theirs = left >= 0 ? Sides.Of(world, viewer, left) : Side.Unknown;
                if (theirs != Side.Unknown) sideStrips[(int)theirs].Add(b.p, 0, 1, false);
                if (b.b == -1) continue;

                var relation = left >= 0 ? world.RelationOf(left, right) : Relation.Peace;
                countryStrip.Add(b.p, -1, 1, false);
                if (relation != Relation.War) continue;
                var path = wirePaths[i] ??= StripBuilder.Smooth(StripBuilder.Subdivide(b.p, .05f), 10);
                glowStrip.Add(path, 0, -1, false, 8);
                glowStrip.Add(path, 0, 1, false, 8);
                wireStrip.Add(path, -1, 1, false, 4);
            }

            for (int i = 0; i < tint.Length; i++) Set(tint[i], tintStrips[i]);
            Set(province, provinceStrip);
            Set(country, countryStrip);
            for (int i = 0; i < sides.Length; i++) Set(sides[i], sideStrips[i]);
            Set(glow, glowStrip);
            Set(wire, wireStrip);
        }

        static void Set(MeshFilter filter, StripBuilder strip)
        {
            if (filter.sharedMesh) Object.Destroy(filter.sharedMesh);
            filter.sharedMesh = strip.IsEmpty ? null : strip.Build(filter.name);
        }
    }
}
