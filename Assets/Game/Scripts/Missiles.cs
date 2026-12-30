using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>Guided missiles with their smoke: they climb for a moment and then turn after their goal.</summary>
    public class Missiles
    {
        class Missile
        {
            public Vector2 at;
            public float angle, speed, age, boost, turn, shot;
            public Func<Vector2?> goal;
            public Action<Vector2> hit, near;
            public Transform body;
        }

        const float K = BattleEffects.Point, Most = 640, LongestFlight = 3.6f;

        static Sprite picture;

        readonly List<Missile> flying = new();
        readonly GameArt art;
        readonly Transform root;
        readonly BattleEffects effects;
        readonly Night night;

        public Missiles(Transform root, GameArt art, BattleEffects effects, Night night)
        {
            this.root = root;
            this.art = art;
            this.effects = effects;
            this.night = night;
        }

        /// <param name="angle">Of the launch, in radians.</param>
        /// <param name="goal">Where the target is now; null when it is gone.</param>
        /// <param name="boost">Seconds it flies straight on.</param>
        /// <param name="turn">Radians per second it can turn.</param>
        /// <param name="shot">Points before its goal at which it is shot down; 0 when it gets there.</param>
        /// <param name="near">Told where it is while the enemy is firing at it.</param>
        public void Launch(Vector2 from, float angle, Func<Vector2?> goal, Action<Vector2> hit, float boost = .18f, float turn = 4.6f, float speed = 150, float shot = 0, Action<Vector2> near = null)
        {
            if (!picture) picture = Picture();
            var body = art.Place(picture, root, from, 30 * K, BattleEffects.Above + 20).transform;
            body.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg);
            flying.Add(new Missile { at = from, angle = angle, speed = speed, boost = boost, turn = turn, goal = goal, hit = hit, near = near, shot = shot, body = body });
            effects.Flash(from, 90, .12f);
            effects.Smoke(from, 5, false, 44, 26, 1.5f, .6f);
        }

        public void Tick(float dt)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var m = flying[i];
                m.age += dt;
                m.speed = Mathf.Min(Most, m.speed + 620 * dt);
                var goal = m.goal();
                if (goal != null && m.age > m.boost)
                {
                    var way = goal.Value - m.at;
                    float off = Mathf.DeltaAngle(m.angle * Mathf.Rad2Deg, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    // After a while it turns ever tighter, so that it never circles its goal for long.
                    float most = m.turn * (1 + Mathf.Max(0, m.age - 1) * 2) * dt;
                    m.angle += Mathf.Clamp(off, -most, most);
                }
                var ahead = new Vector2(Mathf.Cos(m.angle), Mathf.Sin(m.angle));
                m.at += ahead * (m.speed * K * dt);
                m.body.localPosition = m.at;
                m.body.localRotation = Quaternion.Euler(0, 0, m.angle * Mathf.Rad2Deg);
                effects.Thread(m.at - ahead * (12 * K), Random.Range(22, 34), Random.Range(.9f, 1.5f), .5f);
                effects.Glim(m.at - ahead * (15 * K), 34);
                if (Random.value < dt * 15) night.Shine(m.at, 150, .12f, .5f);
                float left = goal != null ? (goal.Value - m.at).magnitude / K : float.MaxValue;
                bool there = left < Mathf.Max(18, m.speed * dt * 1.6f, m.shot);
                if (m.shot > 0 && left < m.shot * 2.4f) m.near?.Invoke(m.at);
                if (!there && m.age < LongestFlight) continue;
                Object.Destroy(m.body.gameObject);
                flying.RemoveAt(i);
                m.hit(m.at);
            }
        }

        /// <summary>The map has been turned.</summary>
        public void Turn(Spin spin)
        {
            foreach (var m in flying) (m.at, m.angle) = (spin.Of(m.at), m.angle + spin.Angle);
        }

        public void Clear()
        {
            foreach (var m in flying) Object.Destroy(m.body.gameObject);
            flying.Clear();
        }

        /// <summary>White with a red nose at the right end and fins at the left.</summary>
        static Sprite Picture()
        {
            const int n = 64;
            var pixels = new Color[n * n];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = i % n + .5f, y = Mathf.Abs(i / n + .5f - n / 2f);
                float half = x > 52 ? (n - 1 - x) / 11 * 5.5f : 5.5f;
                bool fin = x < 14 && y < 5.5f + (14 - x) * .5f;
                var c = x > 48 ? new Color(.72f, .21f, .16f) : fin && (y > 5.5f || x < 4) ? new Color(.36f, .37f, .35f) : new Color(.91f, .9f, .87f) * (1 - y * .05f);
                c.a = Mathf.Clamp01(Mathf.Max(half, fin ? 5.5f + (14 - x) * .5f : 0) - y + .5f);
                pixels[i] = c;
            }
            return BattleEffects.Cut(BattleEffects.Make("Füze", n, pixels));
        }
    }
}
