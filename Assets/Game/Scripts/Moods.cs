using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Rows of Tools/Art/generals.py.</summary>
    public enum Mood { Calm, Happy, Sad, Angry }

    /// <summary>A face on its way from one mood to the next.</summary>
    public readonly struct Look
    {
        public readonly Mood From, To;
        /// <summary>0 shows the old face, 1 the new one.</summary>
        public readonly float Blend;

        public Look(Mood from, Mood to, float blend) => (From, To, Blend) = (from, to, blend);
        public Look(Mood mood) : this(mood, mood, 1) { }

        /// <summary>From 0 to 1 when the face is anything but calm.</summary>
        public float Stir => Mathf.Lerp(From != Mood.Calm ? 1 : 0, To != Mood.Calm ? 1 : 0, Blend);
        public bool Same(Look o) => From == o.From && To == o.To && Blend == o.Blend;
    }

    /// <summary>
    /// What the faces of the generals show: angry in battle, happy after a victory or a new star, sad when the army is
    /// lost. While an order is aimed they already know how it would end.
    /// </summary>
    public class Moods
    {
        const float FadeSeconds = .28f, JoySeconds = 5;

        class State
        {
            public Mood from, to;
            public float since = -9, joyUntil, newsUntil;
            public bool bad;
            public Battle battle;
        }

        readonly Dictionary<General, State> states = new();
        World world;

        /// <summary>The army of an order being aimed, and what its general thinks of it.</summary>
        public (Army army, Mood mood)? Aimed { get; set; }

        public void Bind(World match)
        {
            world = match;
            world.BattleEnded += (battle, winner) =>
            {
                if (winner < 0) return;
                foreach (var pair in states)
                    if (pair.Value.battle == battle && pair.Key.Army != null && !world.AtWar(pair.Key.Owner, winner)) pair.Value.joyUntil = Time.unscaledTime + JoySeconds;
            };
        }

        /// <summary>The player is told about this general: a new star, or wounds.</summary>
        public void Tell(General g, bool bad, float seconds)
        {
            var s = StateOf(g);
            s.newsUntil = Time.unscaledTime + seconds;
            s.bad = bad;
        }

        State StateOf(General g) => states.TryGetValue(g, out var s) ? s : states[g] = new State();

        public Look Of(General g)
        {
            var s = StateOf(g);
            return new Look(s.from, s.to, Mathf.SmoothStep(0, 1, (Time.unscaledTime - s.since) / FadeSeconds));
        }

        public void Tick()
        {
            foreach (var g in world.Generals)
            {
                var s = StateOf(g);
                s.battle = g.Army?.Battle;
                var mood = Now(g, s);
                if (mood == s.to) continue;
                s.from = s.to;
                s.to = mood;
                s.since = Time.unscaledTime;
            }
        }

        Mood Now(General g, State s)
        {
            float now = Time.unscaledTime;
            if (now < s.newsUntil) return s.bad ? Mood.Sad : Mood.Happy;
            if (world.StateOf(g) == GeneralState.Wounded) return Mood.Sad;
            if (s.battle != null) return Mood.Angry;
            if (now < s.joyUntil) return Mood.Happy;
            return Aimed is { } aim && aim.army == g.Army ? aim.mood : Mood.Calm;
        }
    }
}
