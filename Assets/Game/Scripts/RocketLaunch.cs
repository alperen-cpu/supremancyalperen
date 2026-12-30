using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The satellite of the player goes up: the map grows dark and the rocket rises from its pad on fire and smoke.</summary>
    public class RocketLaunch
    {
        const float Ignition = 1.2f, LiftOff = 2.4f, TitleAt = 4.2f, ButtonAt = 5.2f;

        struct Cloud
        {
            public Vector2 at, speed;
            public float born, life, size;
        }

        readonly VisualElement box, stage, pad, rocket, back, front, words, flag;
        readonly Label text, gain;
        readonly Button end;
        readonly ResearchPen behind, before;
        readonly List<Cloud> clouds = new();
        readonly GameArt art;
        readonly VisualElement root;
        readonly GameAudio sound;
        Action done;
        float start, last, owed;
        bool lit;

        public bool Running { get; private set; }

        public RocketLaunch(VisualElement root, GameArt art, GameAudio sound)
        {
            (this.root, this.art, this.sound) = (root, art, sound);
            box = new VisualElement { name = "launch" };
            box.AddToClassList("launch");
            stage = UiParts.Box(box, "launch-stage");
            pad = UiParts.Picture(stage, art.City("proje-uzay2"), "launch-pad");
            back = UiParts.Box(stage, "launch-fill");
            rocket = UiParts.Picture(stage, art.City("roket"), "launch-rocket");
            front = UiParts.Box(stage, "launch-fill");
            behind = new ResearchPen(art, back);
            before = new ResearchPen(art, front);
            back.generateVisualContent += c =>
            {
                behind.Paint(c);
                Smoke(behind, false);
                Fire(behind);
            };
            front.generateVisualContent += c =>
            {
                before.Paint(c);
                Smoke(before, true);
            };
            words = UiParts.Box(box, "launch-words");
            UiParts.Text(words, "UYDU YÖRÜNGEDE", "launch-title");
            var row = UiParts.Box(words, "launch-row");
            flag = UiParts.Picture(row, art.Flag(0), "launch-flag");
            text = UiParts.Text(row, "", "launch-text");
            gain = UiParts.Text(words, "", "launch-gain");
            end = new Button(End) { text = "DEVAM", name = "launchEnd" };
            end.AddToClassList("project-go");
            end.AddToClassList("project-go--on");
            end.AddToClassList("launch-end");
            box.Add(end);
            root.Insert(root.IndexOf(root.Q("menu")), box);
            UiParts.Show(box, false);
        }

        public void Begin(int country, string name, int points, Action done)
        {
            this.done = done;
            UiParts.SetPicture(flag, art.Flag(country));
            text.text = $"{name} uzaya çıktı";
            gain.text = "Bütün ordular artık görünüyor" + (points > 0 ? $" · +{points} puan" : "");
            clouds.Clear();
            (start, last, owed, lit, Running) = (Time.unscaledTime, Time.unscaledTime, 0, false, true);
            UiParts.Show(box, true);
            Tick();
        }

        void End()
        {
            if (!Running) return;
            Running = false;
            UiParts.Show(box, false);
            done?.Invoke();
        }

        float Since => Time.unscaledTime - start;
        /// <summary>How far above the pad it is, in points of the stage.</summary>
        float Height => Since < LiftOff ? 0 : Mathf.Min(2600, 26 * Mathf.Pow(Since - LiftOff, 2.15f));

        // The stage is 1000 wide; the middle of the launch table on it.
        static readonly Vector2 Table = new(576, 0);
        const float RocketHigh = 452;

        public void Tick()
        {
            if (!Running) return;
            float t = Since, h = root.resolvedStyle.height, w = root.resolvedStyle.width, dt = Mathf.Min(.1f, Time.unscaledTime - last);
            last = Time.unscaledTime;
            if (!(w > 0)) return;
            box.style.backgroundColor = new Color(.01f, .02f, .03f, .7f * Mathf.Clamp01(t / .8f));
            float scale = w > h ? h / 1500 : h < 1.6f * w ? h / 1900 : 1;
            stage.style.scale = new Scale(new Vector3(scale, scale, 1));
            float ground = h * (w > h ? .8f : .76f) / scale;
            (stage.style.left, stage.style.top, stage.style.width, stage.style.height) = ((w - 1000 * scale) / 2, 0, 1000, h / scale);
            pad.style.opacity = Mathf.Clamp01(t / .5f);
            rocket.style.opacity = pad.style.opacity;
            pad.style.top = ground - 336;
            // It trembles while the engines come up.
            float shake = t > Ignition && t < LiftOff + 1 ? Mathf.Sin(t * 90) * 2 : 0;
            float foot = ground - 12 - Height;
            (rocket.style.left, rocket.style.top) = (Table.x - 60 + shake, foot - RocketHigh);
            nozzle = new Vector2(Table.x + shake, foot);
            floor = ground - 4;
            if (!lit && t > Ignition)
            {
                lit = true;
                sound.PlayFar(1);
                sound.PlayFlight();
            }
            if (t > Ignition)
            {
                owed += dt * (t < LiftOff + 2.5f ? 34 : 22);
                while (owed >= 1)
                {
                    owed--;
                    bool low = Height < 330;
                    float side = UnityEngine.Random.Range(-1f, 1f);
                    clouds.Add(low
                        ? new Cloud { at = new Vector2(Table.x + side * 40, floor - UnityEngine.Random.Range(0, 24f)), speed = new Vector2(side * UnityEngine.Random.Range(150, 330f), UnityEngine.Random.Range(-46f, -8f)), born = Time.unscaledTime, life = UnityEngine.Random.Range(4f, 7f), size = UnityEngine.Random.Range(90, 150f) }
                        : new Cloud { at = nozzle + new Vector2(side * 14, 150 + UnityEngine.Random.Range(0, 60f)), speed = new Vector2(side * 16, 24), born = Time.unscaledTime, life = UnityEngine.Random.Range(3.5f, 5.5f), size = UnityEngine.Random.Range(42, 66f) });
                }
            }
            clouds.RemoveAll(c => Time.unscaledTime - c.born > c.life);
            back.MarkDirtyRepaint();
            front.MarkDirtyRepaint();
            float said = Mathf.SmoothStep(0, 1, (t - TitleAt) / .6f);
            words.style.opacity = said;
            words.style.top = h * .13f;
            words.style.scale = new Scale(Vector3.one * (1.25f - .25f * said));
            end.style.bottom = Screen.safeArea.yMin * w / Screen.width + 40;
            UiParts.Show(end, t > ButtonAt);
        }

        Vector2 nozzle;
        float floor;

        /// <summary>The thick smoke on the ground hides the table, the trail stays behind the rocket.</summary>
        void Smoke(ResearchPen pen, bool ground)
        {
            foreach (var c in clouds)
            {
                bool low = c.size >= 90;
                if (low != ground) continue;
                float age = Time.unscaledTime - c.born, k = age / c.life;
                // It slows down as it spreads.
                var at = c.at + c.speed * (1 - Mathf.Exp(-1.1f * age)) / 1.1f;
                float size = c.size * (.55f + .95f * Mathf.Sqrt(k)), grey = (low ? .72f : .8f) + .2f * Mathf.Repeat(c.born * 7.31f, 1) - .12f * k;
                pen.Puff(at.x, at.y, size, (low ? .42f : .5f) * Mathf.Clamp01(age * 5) * (1 - k * k), new Color(grey, grey, grey * .985f));
            }
        }

        void Fire(ResearchPen pen)
        {
            if (Since < Ignition) return;
            float up = Mathf.Clamp01((Since - Ignition) / .5f), flicker = 1 + .09f * Mathf.Sin(Time.unscaledTime * 47) + .06f * Mathf.Sin(Time.unscaledTime * 71);
            float length = Mathf.Lerp(70, 250, Mathf.Clamp01(Height / 160)) * up * flicker;
            pen.Glow(nozzle.x, nozzle.y + length * .35f, length * 1.25f, .5f, new Color(1, .5f, .12f));
            const int parts = 26;
            for (int i = 0; i < parts; i++)
            {
                float k = 1 - i / (parts - 1f), wide = Mathf.Lerp(40, 9, k * k) * (1 + .25f * Mathf.Sin(k * Mathf.PI));
                pen.Puff(nozzle.x, nozzle.y - 4 + length * k, wide * 1.5f, .5f * (1 - .6f * k), Color.Lerp(new Color(1, .9f, .55f), new Color(1, .36f, .06f), k));
            }
        }
    }
}
