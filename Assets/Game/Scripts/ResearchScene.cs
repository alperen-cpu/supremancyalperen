using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>A small play without words that shows what a step changes: the old way beside the new one.</summary>
    public class ResearchScene : VisualElement
    {
        static readonly Color Green = GeneralText.Hex(0x6fbf4a), Red = GeneralText.Hex(0xd8452f), Fire = GeneralText.Hex(0xffe3a0);

        readonly GameArt art;
        readonly ResearchPen pen;
        Tech tech;
        float since;
        /// <summary>Points per point of the drawing.</summary>
        float z;

        public ResearchScene(GameArt art)
        {
            this.art = art;
            pickingMode = PickingMode.Ignore;
            AddToClassList("research-scene");
            pen = new ResearchPen(art, this);
            generateVisualContent += c =>
            {
                pen.Paint(c);
                Play();
            };
        }

        public void Set(Tech next)
        {
            tech = next;
            since = Time.unscaledTime;
        }

        public void Tick()
        {
            pen.Words();
            Play();
            pen.WordsDone();
            MarkDirtyRepaint();
        }

        float W => contentRect.width;
        float H => contentRect.height;

        void Play()
        {
            if (!(W > 0)) return;
            z = Mathf.Min(W / 440, H / 330);
            float t = Time.unscaledTime - since;
            var show = ResearchText.Show(tech);
            bool sea = tech is Tech.Landing or Tech.Hulls or Tech.SeaGuns or Tech.Navy;
            if (sea) Sea(); else Land();
            if (show == Showing.Health) Health(t % 4.2f, sea);
            else if (show == Showing.Hits) Hits(t % 3.4f);
            else if (show == Showing.Reach) Reach(t % 4.4f);
            else if (show == Showing.Speed) Speed(t % 3.8f);
            else Coins(t, show == Showing.Income);
        }

        void Land()
        {
            float s = Mathf.Max(W / 1100, H / 620);
            pen.Quad(new Rect(W / 2 - 550 * s, H / 2 - 315 * s, 1100 * s, 630 * s), Color.white, Color.white, art.Ground);
            Color dark = new(.03f, .04f, .05f, .55f), light = new(.03f, .04f, .05f, .12f);
            pen.Quad(new Rect(0, 0, W, H * .4f), dark, light);
            pen.Quad(new Rect(0, H * .4f, W, H * .6f), light, dark);
        }

        void Sea()
        {
            pen.Quad(new Rect(0, 0, W, H), GeneralText.Hex(0x0f2438), GeneralText.Hex(0x1c456b));
            var foam = new Color(.59f, .78f, .92f, .16f);
            for (int i = 0; i < 26; i++)
            {
                float x = (ResearchPen.Rnd(i) * W + Time.unscaledTime * 12) % W, y = ResearchPen.Rnd(i + 40) * H;
                pen.Line(foam, 3, false, x, y, x + 7, y - 2.6f, x + 14, y - 3.5f, x + 21, y - 2.6f, x + 28, y);
            }
        }

        void Tag(bool now, float x, float y, float size, int align = 0) => pen.Text(now ? "YENİ" : "ESKİ", x, y, size * z, now ? ResearchPen.Gold : ResearchPen.Old, align);

        void Blast(float x, float y, float q, float size)
        {
            if (q < 0 || q > .7f) return;
            pen.Glow(x, y, (30 + 70 * ResearchPen.Smooth(q / .15f)) * size, 1 - q / .5f);
            var smoke = new Color(.16f, .13f, .11f, .5f * (1 - q / .7f));
            for (int i = 0; i < 5; i++) pen.Disc(x + (ResearchPen.Rnd(i) - .5f) * 100 * size * q, y - q * 70 * size - i * 4, (8 + 22 * q) * size, smoke);
        }

        void Shot(float x, float y, float toX, float toY, float q)
        {
            if (q > 0 && q < .12f) pen.Glow(x, y, 46, 1 - q / .12f);
            if (q <= 0 || q >= .2f) return;
            float a = q / .2f, b = Mathf.Max(0, a - .3f);
            pen.Line(Fire, 4, false, Mathf.Lerp(x, toX, b), Mathf.Lerp(y, toY, b), Mathf.Lerp(x, toX, a), Mathf.Lerp(y, toY, a));
        }

        void Health(float q, bool sea)
        {
            var icon = ResearchText.Unit(tech);
            float gain = 1 + (float)Balance.Gain(tech), ex = 66 * z, ey = 68 * z, x = W / 2 + 34 * z, y = H / 2 + 42 * z, p = q % .5f;
            // The last shot misses, so that the new one is left standing.
            int n = Mathf.Min(5, Mathf.FloorToInt(q / .5f));
            for (int f = 0; f < 2; f++)
            {
                float at = x + (f == 1 ? 92 : -92) * z, left = Mathf.Max(0, (f == 1 ? gain : 1) - n * .2f);
                bool dead = left < .001f;
                pen.Alpha = dead ? .28f : 1;
                pen.Picture(icon, at, y, 150 * z);
                pen.Alpha = 1;
                float w = 104 * z, c = left / gain, old = Mathf.Min(c, 1 / gain);
                pen.Fill(new Rect(at - w / 2 - 2, y - 96 * z - 2, w + 4, 16), 4, ResearchPen.Night);
                pen.Fill(new Rect(at - w / 2, y - 96 * z, w * old, 12), 0, Green);
                pen.Fill(new Rect(at - w / 2 + w * old, y - 96 * z, w * (c - old), 12), 0, ResearchPen.Gold);
                Tag(f == 1, at, y + 90 * z, 21);
                if (q >= 3) continue;
                if (!dead) Shot(ex, ey, at - 10 * z, y - 20 * z, p);
                Blast(at + (ResearchPen.Rnd(n) - .5f) * 50 * z, y - 10 * z, p - .18f, .45f * z);
            }
            pen.Picture(sea ? Icon.Warship : Icon.Tank, ex - 6 * z, ey - 6 * z, 96 * z);
        }

        void Hits(float q)
        {
            var icon = ResearchText.Unit(tech);
            var target = tech == Tech.Radar ? Icon.Plane : tech == Tech.Navy ? Icon.WarshipBack : Icon.TankBack;
            Icon? beside = tech == Tech.Elite ? Icon.Infantry : tech == Tech.Navy ? Icon.Ship : null;
            for (int f = 0; f < 2; f++)
            {
                float y = H / 2 + (f == 1 ? 78 : -66) * z, ax = 88 * z, hx = W - 100 * z, p = q - .5f - f * .18f;
                float hit = ResearchPen.Smooth((p - .2f) / .15f), a = 1 - hit * .42f, b = f == 1 ? a - hit * .42f * (float)Balance.Gain(tech) * 1.6f : a;
                float kick = p > 0 && p < .25f ? 8 * (1 - p / .25f) : 0, w = 100 * z;
                if (f == 1 && beside.HasValue) pen.Picture(beside.Value, ax + 30 * z, y - 34 * z, 86 * z);
                pen.Picture(icon, ax - kick, y, 124 * z);
                pen.Picture(target, hx, y, 116 * z, target == Icon.Plane);
                Shot(ax + 58 * z, y - 10 * z, hx - 34 * z, y - 8 * z, p);
                Blast(hx - 8 * z, y - 6 * z, p - .18f, (f == 1 ? 1.05f : .6f) * z);
                pen.Fill(new Rect(hx - w / 2 - 2, y - 72 * z, w + 4, 16), 4, ResearchPen.Night);
                pen.Fill(new Rect(hx - w / 2, y - 72 * z + 2, w * b, 12), 0, Red);
                pen.Fill(new Rect(hx - w / 2 + w * b, y - 72 * z + 2, w * (a - b), 12), 0, ResearchPen.Gold);
                Tag(f == 1, W / 2 - 12 * z, y + 44 * z, 20);
                if (f == 1 && p > .3f) pen.Text(ResearchText.Value(tech), W / 2 - 6 * z, y - 36 * z - 18 * ResearchPen.Smooth((p - .3f) / .4f), 32 * z, ResearchPen.Gold);
            }
        }

        void Reach(float q)
        {
            var icon = ResearchText.Unit(tech);
            var target = tech == Tech.SeaGuns ? Icon.WarshipBack : Icon.TankBack;
            var (before, after) = ResearchText.Reach(tech);
            float full = Mathf.Min(W * .62f, H), ax = 84 * z, ay = H - 84 * z, old = full * (float)(before / after), now = Mathf.Lerp(old, full, ResearchPen.Smooth((q - .7f) / .8f));
            float hx = ax + Mathf.Cos(-.52f) * (old + full) / 2, hy = ay + Mathf.Sin(-.52f) * (old + full) / 2, p = q - 1.9f;
            pen.Disc(ax, ay, now, new Color(1, .84f, .41f, .09f));
            pen.Ring(ax, ay, now, 4, ResearchPen.Gold);
            pen.Disc(ax, ay, old, new Color(.745f, .784f, .77f, .06f));
            pen.Dashes(ax, ay, old, 3, ResearchPen.Old);
            pen.Picture(p > 1.15f && target == Icon.TankBack ? Icon.Wreck : target, hx, hy, 104 * z);
            if (icon == Icon.Plane)
            {
                float u = ResearchPen.Smooth((q - 1.6f) / 1.3f);
                pen.Picture(icon, Mathf.Lerp(ax, hx, u), Mathf.Lerp(ay, hy, u) - Mathf.Sin(u * Mathf.PI) * 30 * z, 104 * z);
                if (u > .97f) Blast(hx, hy, p - 1, 1.1f * z);
            }
            else
            {
                pen.Picture(icon, ax, ay, 128 * z);
                float u = p / .95f;
                if (u > 0 && u < 1)
                {
                    float bx = Mathf.Lerp(ax + 40 * z, hx, u), by = Mathf.Lerp(ay - 30 * z, hy, u) - Mathf.Sin(u * Mathf.PI) * 80 * z;
                    pen.Glow(bx, by, 20 * z, 1);
                    pen.Disc(bx, by, 5 * z, GeneralText.Hex(0xfff0c0));
                }
                if (p > 0) pen.Glow(ax + 46 * z, ay - 34 * z, 50 * z, 1 - p / .15f);
                Blast(hx, hy, p - .95f, 1.1f * z);
            }
            void Sign(double km, float r, Color c, float a)
            {
                float x = ax + Mathf.Cos(a) * r, y = ay + Mathf.Sin(a) * r;
                pen.Fill(new Rect(x - 46 * z, y - 15 * z, 92 * z, 30 * z), 5, ResearchPen.Night);
                pen.Text($"{km:0} km", x, y + 1, 20 * z, c);
            }
            Sign(before, old, ResearchPen.Old, -1.02f);
            if (q > 1.2f) Sign(after, full, ResearchPen.Gold, -.12f);
        }

        void Speed(float q)
        {
            const float whole = 2.6f;
            var (before, after, on) = ResearchText.Hours(tech);
            for (int f = 0; f < 2; f++)
            {
                float need = f == 1 ? whole * (float)(after / before) : whole, y = H / 2 + (f == 1 ? 74 : -70) * z, u = Mathf.Clamp01(q / need), x = 124 * z, w = W - 162 * z;
                if (u >= 1 && f == 1) pen.Glow(64 * z, y, 80 * z, .5f * (1 - ResearchPen.Smooth((q - need) / .6f)));
                pen.Alpha = .35f + .65f * u;
                pen.Picture(on, 64 * z, y - 4 * z, (u >= 1 ? 112 : 96) * z);
                pen.Alpha = 1;
                pen.Fill(new Rect(x, y - 13 * z, w, 26 * z), 6, ResearchPen.Night);
                pen.Fill(new Rect(x + 3, y - 13 * z + 3, Mathf.Max(8, (w - 6) * u), 26 * z - 6), 4, f == 1 ? ResearchPen.Gold : ResearchPen.Old);
                Tag(f == 1, x, y - 34 * z, 20, -1);
                pen.Text(ResearchText.Short(f == 1 ? after : before), x + w, y - 34 * z, 26 * z, f == 1 ? ResearchPen.Gold : ResearchPen.Soft, 1);
                if (u >= 1) pen.Tick(x + w - 20 * z, y, 20 * z, GeneralText.Hex(0x17301a));
            }
        }

        void Coins(float t, bool income)
        {
            double before = income ? Balance.CountryIncome(Rules.Resource.Money) : Balance.Upkeep, after = before * (income ? 1 + Balance.Gain(tech) : 1 - Balance.Gain(tech));
            for (int f = 0; f < 2; f++)
            {
                float x = W / 2 + (f == 1 ? 104 : -104) * z, y = H / 2 + (income ? 44 : 58) * z;
                pen.Picture(income ? Icon.Industry : Icon.Infantry, x, y, 150 * z);
                int n = income ? f == 1 ? 11 : 9 : f == 1 ? 6 : 8;
                for (int i = 0; i < n; i++)
                {
                    float u = (t * .42f + (float)i / n) % 1, cx = x + (ResearchPen.Rnd(i + f * 20) - .5f) * 110 * z, cy = income ? y - 40 * z - u * 110 * z : H / 2 - 58 * z + u * 84 * z;
                    pen.Alpha = Mathf.Sin(u * Mathf.PI);
                    pen.Picture(Icon.Money, cx, cy, 44 * z);
                }
                pen.Alpha = 1;
                pen.Text((income ? "+" : "−") + (f == 1 ? after : before).ToString("0"), x, 34 * z, 34 * z, f == 1 ? ResearchPen.Gold : ResearchPen.Soft);
                Tag(f == 1, x, H - 20 * z, 20);
            }
        }
    }
}
