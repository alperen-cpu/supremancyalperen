using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>Smoke, flashes and sparks over every battle in sight.</summary>
    public class BattleSmoke
    {
        class Effect
        {
            public Transform root;
            public ParticleSystem[] systems;
        }

        readonly Transform parent;
        readonly Material material;
        readonly int order;
        readonly Dictionary<Battle, Effect> effects = new();
        readonly List<Battle> done = new();
        /// <summary>What stays where it is until it has blown away.</summary>
        readonly List<Transform> loose = new();

        public BattleSmoke(Transform parent, GameArt art, int order)
        {
            this.parent = parent;
            this.order = order;
            material = art.SpriteMaterial(Puff());
        }

        public void Tick(World world, Func<Battle, Vector2> where, Func<Battle, bool> seen, float scale)
        {
            foreach (var pair in effects)
            {
                bool running = false;
                foreach (var b in world.Battles) if (b == pair.Key) running = seen(b);
                if (!running) done.Add(pair.Key);
            }
            foreach (var b in done)
            {
                foreach (var s in effects[b].systems) s.Stop();
                loose.Add(effects[b].root);
                Object.Destroy(effects[b].root.gameObject, 3);
                effects.Remove(b);
            }
            done.Clear();
            foreach (var b in world.Battles)
            {
                if (!seen(b)) continue;
                if (!effects.TryGetValue(b, out var e)) effects[b] = e = Make();
                e.root.localPosition = where(b) + new Vector2(0, (MapArmies.Bottom + 2.5f) * scale);
                e.root.localScale = Vector3.one * scale;
            }
        }

        /// <summary>One short explosion.</summary>
        public void Burst(Vector2 at, float scale)
        {
            var e = Make();
            e.root.localPosition = at + new Vector2(0, (MapArmies.Bottom + 2.5f) * scale);
            e.root.localScale = Vector3.one * (scale * 1.25f);
            foreach (var s in e.systems) s.Stop();
            loose.Add(e.root);
            Object.Destroy(e.root.gameObject, 3);
        }

        /// <summary>A fire that goes on until it is destroyed; its place and size are up to the caller.</summary>
        public Transform Burn()
        {
            var root = Make().root;
            root.name = "Yangın";
            return root;
        }

        /// <summary>The map has been turned.</summary>
        public void Turn(Spin spin)
        {
            loose.RemoveAll(x => !x);
            foreach (var x in loose) x.localPosition = spin.Of(x.localPosition);
        }

        Effect Make()
        {
            var root = new GameObject("Savaş").transform;
            root.SetParent(parent, false);
            var smoke = Add(root, "Duman", 13, new Vector2(1.8f, 3.2f), new Vector2(3.5f, 6.5f), new Vector2(2f, 4f), 7f, order);
            Fade(smoke, new Color(.16f, .15f, .14f), new Color(.36f, .34f, .32f), .85f);
            Grow(smoke, .5f, 1.5f);
            var flash = Add(root, "Parlama", 7, new Vector2(.1f, .22f), new Vector2(2.5f, 5f), Vector2.zero, 9f, order + 1);
            Fade(flash, new Color(1f, .86f, .45f), new Color(1f, .5f, .12f), .9f);
            Grow(flash, .6f, 1.2f);
            var sparks = Add(root, "Kıvılcım", 40, new Vector2(.3f, .7f), new Vector2(.45f, .9f), new Vector2(6f, 15f), 4f, order + 2);
            Fade(sparks, new Color(1f, .9f, .55f), new Color(1f, .4f, .08f), 1f);
            return new Effect { root = root, systems = new[] { smoke, flash, sparks } };
        }

        ParticleSystem Add(Transform root, string name, float rate, Vector2 life, Vector2 size, Vector2 speed, float width, int sorting)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop();
            var main = system.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.maxParticles = 80;
            main.prewarm = true;
            var emission = system.emission;
            emission.rateOverTime = rate;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90, 0, 0);
            shape.angle = 28;
            shape.radius = width / 2;
            shape.scale = new Vector3(1, .02f, 1);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = material;
            rend.sortingOrder = sorting;
            system.Play();
            return system;
        }

        static void Fade(ParticleSystem system, Color from, Color to, float alpha)
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(from, 0), new GradientColorKey(to, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(alpha, .12f), new GradientAlphaKey(alpha * .7f, .5f), new GradientAlphaKey(0, 1) });
            var color = system.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        static void Grow(ParticleSystem system, float from, float to)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, from, 1, to));
        }

        /// <summary>A soft round cloud.</summary>
        static Texture2D Puff()
        {
            const int n = 64;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Duman", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var d = new Vector2(x + .5f, y + .5f) / n * 2 - Vector2.one;
                    float a = Mathf.SmoothStep(1, 0, d.magnitude) * Mathf.Lerp(.7f, 1.15f, Mathf.PerlinNoise(x * .13f, y * .13f));
                    pixels[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(a));
                }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
