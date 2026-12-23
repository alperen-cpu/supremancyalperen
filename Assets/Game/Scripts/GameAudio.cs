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
        [SerializeField] AudioClip ambience, battle, march, tanks;
        [Header("Tek sesler")]
        [SerializeField] AudioClip click;
        [SerializeField] AudioClip panel, order, error, building, built, trained, war, peace, captured, flight, horn;
        [SerializeField] AudioClip[] explosions;

        readonly Dictionary<AudioClip, float> last = new();
        AudioSource musicLoop, ambienceLoop, battleLoop, marchLoop, tankLoop, effects;
        float musicVolume, effectVolume, nextExplosion;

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
            marchLoop = Loop(march);
            tankLoop = Loop(tanks);
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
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
            w.ProvinceCaptured += (_, from, to) => { if (to == session.Player || from == session.Player) Play(captured, .8f); };
            w.BuildingFinished += (p, _) => { if (w.OwnerOf(p) == session.Player) Play(built, .7f); };
            w.UnitFinished += (p, _) => { if (w.OwnerOf(p) == session.Player) Play(trained, .8f); };
            w.FlightStarted += f => { if (map.Sees(f)) Play(flight, .5f); };
            w.AirStruck += (f, target, _) =>
            {
                if (map.Sees(f)) Play(explosions[Random.Range(0, explosions.Length)], .35f + .65f * Near(new Vector2((float)f.X, (float)f.Y) / 100));
            };
            w.BattleStarted += b => { if (Seen(b)) Play(explosions[0], .9f); };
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
        /// <summary>Troops board their ships.</summary>
        public void PlayHorn() => Play(horn, .6f);
        public void PlayError() => Play(error, .6f);
        public void PlayBuilding() => Play(building, .7f);

        public void PlayResult(bool won) => Play(won ? captured : war, 1);

        /// <summary>Jets passing over the title screen.</summary>
        public void PlayFlight() => Play(flight, .55f);
        /// <summary>Shelling behind the horizon.</summary>
        public void PlayFar(float volume) => Play(explosions[Random.Range(0, explosions.Length)], volume);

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
            float fight = 0, feet = 0, tracks = 0;
            if (!open)
            {
                foreach (var b in session.World.Battles)
                    if (b.Armies.Count > 0 && Seen(b)) fight = Mathf.Max(fight, Near(map.PointOf(b.Armies[0])));
                if (session.Speed > 0)
                    foreach (var a in session.World.Armies)
                    {
                        if (!a.OnRoad || a.Battle != null || session.World.AtSea(a) || !session.World.Sees(session.Player, a)) continue;
                        float near = Near(map.PointOf(a));
                        if (a.CountOf(Unit.Tank) > 0) tracks = Mathf.Max(tracks, near); else feet = Mathf.Max(feet, near);
                    }
            }
            Fade(musicLoop, (open ? .8f : .16f) * musicVolume);
            Fade(ambienceLoop, open ? 0 : .45f * effectVolume);
            Fade(battleLoop, fight * .75f * effectVolume);
            Fade(marchLoop, feet * .5f * effectVolume);
            Fade(tankLoop, tracks * .4f * effectVolume);
            if (fight > .05f && Time.unscaledTime >= nextExplosion)
            {
                nextExplosion = Time.unscaledTime + Random.Range(1.6f, 5f);
                effects.PlayOneShot(explosions[Random.Range(0, explosions.Length)], fight * Random.Range(.35f, .8f) * effectVolume);
            }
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
