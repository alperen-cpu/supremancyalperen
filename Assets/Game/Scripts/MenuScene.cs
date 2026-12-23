using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The living picture behind the menu: layers that drift apart, jets passing over, shelling on the horizon and embers.</summary>
    public class MenuScene
    {
        struct Ember
        {
            public Vector2 at, speed;
            public float size, life, age;
        }

        const float FlightSeconds = 11, FlightPause = 9;
        // Kare resmin içindeki yerler, 0-1
        const float Horizon = .635f;
        static readonly Vector3[] Formation = { new(0, 0, .2f), new(.17f, .06f, .15f), new(.3f, .13f, .11f) };

        readonly VisualElement root, stage, back, front, flash, embersBox;
        readonly VisualElement[] jets = new VisualElement[Formation.Length];
        readonly Ember[] embers = new Ember[70];
        readonly GameAudio sound;
        float flight = -2, nextFlash = 3, flashAge = 10;
        bool heard;

        public MenuScene(VisualElement root, GameAudio sound)
        {
            this.root = root;
            this.sound = sound;
            stage = UiParts.Box(root, "stage");
            back = UiParts.Box(stage, "stage-back");
            flash = UiParts.Box(stage, "stage-flash");
            for (int i = 0; i < jets.Length; i++) jets[i] = UiParts.Box(root, "stage-jet");
            front = UiParts.Box(root, "stage-front");
            embersBox = UiParts.Box(root, "stage-embers");
            embersBox.generateVisualContent += DrawEmbers;
            for (int i = 0; i < embers.Length; i++) embers[i].life = Random.Range(0, 5f);
        }

        public void Tick(float dt)
        {
            float w = root.resolvedStyle.width, h = root.resolvedStyle.height, t = Time.unscaledTime;
            if (float.IsNaN(w) || w <= 0) return;
            bool wide = w > h;

            // The square picture always covers the screen; in landscape the tank stands on the right.
            float side = wide ? w * 1.3f : h * 1.1f;
            var corner = wide ? new Vector2(-side * .015f, -side * .37f) : new Vector2((w - side) / 2, -side * .06f);
            var sway = new Vector2(Mathf.Sin(t * .17f), Mathf.Sin(t * .23f) * .35f);
            Put(stage, corner + sway * (side * .003f), new Vector2(side, side));
            Put(front, corner + sway * (side * .009f), new Vector2(side, side));

            Fly(dt, w, h, wide);
            Shell(dt, side);
            Drift(dt, w, h);
        }

        static void Put(VisualElement e, Vector2 at, Vector2 size)
        {
            e.style.left = 0;
            e.style.top = 0;
            e.style.width = size.x;
            e.style.height = size.y;
            e.style.translate = new Translate(at.x, at.y);
        }

        void Fly(float dt, float w, float h, bool wide)
        {
            flight += dt;
            if (flight > FlightSeconds + FlightPause) flight = 0;
            if (flight < 0 || flight < dt * 2) heard = false;
            if (flight > 1.2f && !heard)
            {
                heard = true;
                sound.PlayFlight();
            }
            float along = flight / FlightSeconds, unit = Mathf.Max(w, h * .75f);
            for (int i = 0; i < jets.Length; i++)
            {
                var f = Formation[i];
                float width = unit * f.z * (wide ? 1.15f : 1.7f), x = Mathf.Lerp(w + unit * .1f, -unit * 1.1f, along) + f.x * unit, y = h * (wide ? .14f : .3f) - along * h * (wide ? .16f : .2f) + f.y * unit * (wide ? .55f : 1) + Mathf.Sin(Time.unscaledTime * 1.3f + i) * 3;
                Put(jets[i], new Vector2(x, y), new Vector2(width, width * .625f));
                jets[i].style.display = flight >= 0 && along < 1 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        void Shell(float dt, float side)
        {
            flashAge += dt;
            nextFlash -= dt;
            if (nextFlash <= 0)
            {
                nextFlash = Random.Range(2.5f, 7f);
                flashAge = 0;
                float size = side * Random.Range(.12f, .26f);
                Put(flash, new Vector2(Random.Range(.05f, .95f) * side - size / 2, Horizon * side - size * .55f), new Vector2(size, size));
                sound.PlayFar(Random.Range(.25f, .5f));
            }
            // A burst, a second flicker, then an afterglow.
            flash.style.opacity = Mathf.Clamp01(Mathf.Exp(-flashAge * 9) + .7f * Mathf.Exp(-Mathf.Abs(flashAge - .22f) * 14) + .35f * Mathf.Exp(-flashAge * 1.6f));
        }

        void Drift(float dt, float w, float h)
        {
            for (int i = 0; i < embers.Length; i++)
            {
                ref var e = ref embers[i];
                e.age += dt;
                if (e.age >= e.life)
                {
                    e.age = 0;
                    e.life = Random.Range(3f, 8f);
                    e.at = new Vector2(Random.Range(-.1f, 1f) * w, h * Random.Range(.55f, 1.05f));
                    e.speed = new Vector2(Random.Range(15, 60), Random.Range(-90, -30));
                    e.size = Random.Range(1f, 3.2f);
                }
                e.at += (e.speed + new Vector2(Mathf.Sin(e.age * 2.4f + i) * 28, 0)) * dt;
            }
            embersBox.MarkDirtyRepaint();
        }

        void DrawEmbers(MeshGenerationContext context)
        {
            var mesh = context.Allocate(embers.Length * 4, embers.Length * 6);
            for (int i = 0; i < embers.Length; i++)
            {
                var e = embers[i];
                float fade = Mathf.Sin(Mathf.PI * Mathf.Clamp01(e.age / Mathf.Max(e.life, .01f))) * (.65f + .35f * Mathf.Sin(e.age * 11 + i));
                Color32 color = new Color(1, Mathf.Lerp(.35f, .75f, i % 7 / 6f), .16f, fade);
                foreach (var corner in new[] { new Vector2(0, -1), new Vector2(1, 0), new Vector2(0, 1), new Vector2(-1, 0) })
                    mesh.SetNextVertex(new Vertex { position = new Vector3(e.at.x + corner.x * e.size, e.at.y + corner.y * e.size, Vertex.nearZ), tint = color });
            }
            for (int i = 0; i < embers.Length; i++)
                foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) mesh.SetNextIndex((ushort)(i * 4 + k));
        }
    }
}
