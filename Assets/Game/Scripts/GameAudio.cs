using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Everything the player hears. Battles and marches grow louder the closer the map is to them.</summary>
    public class GameAudio : MonoBehaviour
    {
        const float LoopFade = 2.5f, RepeatSeconds = .12f;

        [SerializeField] GameSession session;
        [SerializeField] GameMenu menu;
        [SerializeField] MapView map;
        [SerializeField] Camera cam;
        [SerializeField] UIDocument document;
        [Header("Döngüler")]
        [SerializeField] AudioClip music;
        [SerializeField] AudioClip ambience, battle;
        [Header("Tek sesler")]
        [SerializeField] AudioClip click;
        [SerializeField] AudioClip panel, order, error, building, built, trained, war, peace, captured, horn, tankStart, airRaid;
        [SerializeField] AudioClip[] flights, explosions;
        [Header("Savaş")]
        [SerializeField] AudioClip[] tankShots, artillery, rifles;

        readonly Dictionary<AudioClip, float> last = new();
        AudioSource musicLoop, ambienceLoop, battleLoop, effects;
        readonly AudioSource[] shots = new AudioSource[8];
        float musicVolume, effectVolume, nextShot, nextFlight, nextNews, nextShell, nextStage;
        int shot;

        public float Music
        {
            get => musicVolume;
            set => PlayerPrefs.SetFloat("muzik", musicVolume = value);
        }

        public float Effects
        {
            get => effectVolume;
            set => PlayerPrefs.SetFloat("efekt", effectVolume = value);
        }

        void Awake()
        {
            musicVolume = PlayerPrefs.GetFloat("muzik", .7f);
            effectVolume = PlayerPrefs.GetFloat("efekt", .9f);
            musicLoop = Loop(music);
            ambienceLoop = Loop(ambience);
            battleLoop = Loop(battle);
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            for (int i = 0; i < shots.Length; i++)
            {
                shots[i] = gameObject.AddComponent<AudioSource>();
                shots[i].playOnAwake = false;
            }
        }

        void Start()
        {
            document.rootVisualElement.RegisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            var w = session.World;
            w.RelationChanged += (a, b, next) =>
            {
                if (a != session.Player && b != session.Player) return;
                Play(next == Relation.War ? war : peace, .9f);
            };
            map.Conquests.Taken += (from, to) => { if (to == session.Player || from == session.Player) Play(captured, .8f); };
            w.BuildingFinished += (p, _) => { if (w.OwnerOf(p) == session.Player) News(built, .6f); };
            w.UnitFinished += (p, _) => { if (w.OwnerOf(p) == session.Player) News(trained, .5f); };
            w.FlightStarted += f =>
            {
                if (!map.Sees(f) || Time.unscaledTime < nextFlight) return;
                nextFlight = Time.unscaledTime + 5;
                Vector2 at = map.PointOf(f.Base);
                Fire(Any(flights), at, f.Owner == session.Player ? .45f : 0, .75f);
            };
            w.AirStruck += (f, target, _) =>
            {
                // From close up the jets and their bombs are heard one by one.
                if (map.Sees(f) && !map.Raids.Shows(f)) Fire(airRaid, new Vector2((float)f.X, (float)f.Y) / 100, .25f, .95f);
            };
            w.WorksStruck += (f, p, _) => { if (map.Sees(f) && !map.Raids.Shows(f)) Fire(airRaid, map.PointOf(p), .25f, .95f); };
            w.Shelled += (guns, target) =>
            {
                if (Time.unscaledTime < nextShell || !map.Sees(guns, target) || map.Sea.Shows(guns) && map.Sea.Shows(target)) return;
                nextShell = Time.unscaledTime + .5f;
                Fire(Any(artillery), map.PointOf(guns), .1f, .85f);
            };
            map.Stages.Heard += OnStage;
            map.Sea.Heard += OnStage;
            map.Raids.Heard += OnStage;
            map.Cities.Heard += OnStage;
            void OnStage(BattleSound sound, Vector2 at)
            {
                if (menu.IsOpen || Time.unscaledTime < nextStage) return;
                nextStage = Time.unscaledTime + (sound == BattleSound.Rifle ? .25f : .12f);
                Fire(Any(Clips(sound)), MapTurn.Out(at), 0, sound == BattleSound.Blast ? 1 : sound == BattleSound.Rifle ? .45f : .75f);
            }
            w.BattleStarted += b => { if (Seen(b) && b.Armies.Count > 0) Fire(Any(artillery), map.PointOf(b.Armies[0]), .3f, .9f); };
        }

        void OnClick(ClickEvent e)
        {
            for (var v = e.target as VisualElement; v != null; v = v.parent)
                if (v is Button)
                {
                    Play(click, .6f);
                    return;
                }
        }

        public void PlayPanel() => Play(panel, .5f);
        public void PlayOrder() => Play(order, .6f);
        /// <summary>Tanks set off once; marches make no lasting noise.</summary>
        public void PlayTanks() => Play(tankStart, .55f);
        /// <summary>Troops board their ships.</summary>
        public void PlayHorn() => Play(horn, .6f);
        /// <summary>A general gets another star, or lies in hospital.</summary>
        public void PlayStar() => Play(captured, .55f);
        public void PlayWounded() => Play(war, .5f);
        public void PlayError() => Play(error, .6f);
        public void PlayBuilding() => Play(building, .7f);

        public void PlayResult(bool won) => Play(won ? captured : war, 1);

        /// <summary>Jets passing over the title screen.</summary>
        public void PlayFlight() => Play(Any(flights), .55f);
        /// <summary>Shelling behind the horizon.</summary>
        public void PlayFar(float volume) => Play(Any(explosions), volume);

        /// <summary>Weapons in the film of the match.</summary>
        /// <param name="side">-1 left to 1 right.</param>
        public void PlayBattle(BattleSound sound, float side)
        {
            if (Time.unscaledTime < nextStage) return;
            nextStage = Time.unscaledTime + (sound == BattleSound.Rifle ? .2f : .1f);
            var source = Sound(Any(Clips(sound)), (sound == BattleSound.Blast ? 1 : sound == BattleSound.Rifle ? .45f : .75f) * effectVolume);
            source.panStereo = side * .8f;
        }

        AudioClip[] Clips(BattleSound sound) => sound == BattleSound.Rifle ? rifles : sound == BattleSound.Tank ? tankShots : sound == BattleSound.Gun ? artillery : sound == BattleSound.Jet ? flights : explosions;

        static AudioClip Any(AudioClip[] clips) => clips[Random.Range(0, clips.Length)];

        /// <summary>Reports of finished work; at high speed they come by the dozen, so most stay silent.</summary>
        void News(AudioClip clip, float volume)
        {
            if (Time.unscaledTime < nextNews) return;
            nextNews = Time.unscaledTime + 6;
            Play(clip, volume);
        }

        /// <summary>A sound from a place on the map: from its side, and duller and quieter the farther it is.</summary>
        void Fire(AudioClip clip, Vector2 at, float least, float volume)
        {
            float near = Near(at);
            volume *= Mathf.Lerp(least, 1, near) * effectVolume;
            if (volume < .01f) return;
            Sound(clip, volume).panStereo = Mathf.Clamp(MapTurn.In(at - (Vector2)cam.transform.position).x / (cam.orthographicSize * cam.aspect), -1, 1) * .8f;
        }

        AudioSource Sound(AudioClip clip, float volume)
        {
            var source = shots[shot++ % shots.Length];
            source.Stop();
            source.clip = clip;
            source.pitch = Random.Range(.93f, 1.07f);
            source.volume = volume;
            source.Play();
            return source;
        }

        void Play(AudioClip clip, float volume)
        {
            // Several events of one kind in the same moment sound once.
            if (!clip || last.TryGetValue(clip, out float at) && Time.unscaledTime - at < RepeatSeconds) return;
            last[clip] = Time.unscaledTime;
            effects.PlayOneShot(clip, volume * effectVolume);
        }

        AudioSource Loop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0;
            return source;
        }

        bool Seen(Battle b)
        {
            foreach (var a in b.Armies) if (session.World.Sees(session.Player, a)) return true;
            return false;
        }

        void Update()
        {
            bool open = menu.IsOpen;
            float fight = 0;
            Battle loudest = null;
            if (!open && session.Speed > 0)
                foreach (var b in session.World.Battles)
                {
                    if (b.Armies.Count == 0 || !Seen(b)) continue;
                    float near = Near(map.PointOf(b.Armies[0]));
                    if (near <= fight) continue;
                    fight = near;
                    loudest = b;
                }
            Fade(musicLoop, (open ? .8f : .16f) * musicVolume);
            Fade(ambienceLoop, open ? 0 : .3f * effectVolume);
            Fade(battleLoop, fight * .45f * effectVolume);
            if (fight <= .05f || Time.unscaledTime < nextShot) return;
            nextShot = Time.unscaledTime + Random.Range(.7f, 2.6f);
            if (map.Stages.Shows(loudest)) return;
            bool tanks = false;
            foreach (var a in loudest.Armies) tanks |= a.CountOf(Unit.Tank) > 0;
            float dice = Random.value;
            var weapon = tanks && dice < .4f ? tankShots : dice < .62f ? rifles : dice < .85f ? artillery : explosions;
            Fire(Any(weapon), map.PointOf(loudest.Armies[0]), 0, Random.Range(.5f, .9f));
        }

        /// <summary>1 right under the camera and close up, 0 off screen; quiet when the whole continent is in view.</summary>
        float Near(Vector2 point)
        {
            float zoom = cam.orthographicSize, distance = Vector2.Distance(point, cam.transform.position) / (zoom * 1.4f);
            return Mathf.Clamp01(1.25f - distance) * Mathf.Lerp(1, .15f, Mathf.InverseLerp(4, 20, zoom));
        }

        static void Fade(AudioSource source, float target)
        {
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime / LoopFade);
            if (source.volume > 0 && !source.isPlaying) source.Play();
            else if (source.volume <= 0 && source.isPlaying) source.Pause();
        }
    }
}
