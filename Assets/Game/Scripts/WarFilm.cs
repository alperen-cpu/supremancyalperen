using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The film of a finished match, opened from its result: the whole war in under a minute, with its great battles from close up.</summary>
    public class WarFilm
    {
        class Portrait
        {
            public Film.Star star;
            public GeneralFace face;
        }

        const float K = FacePaint.K, FaceSeconds = 2.4f;
        const int StripHeight = 96, StripWidth = 160, LineHeight = 3;

        readonly VisualElement root, box, safe, under, over, close, view, day, falls, strip, stripFill, stripMark, veil, end, faces, numbers, endFlag, mineFlag, foeFlag;
        readonly Label dayText, place, verdict, mine, theirs, endTitle;
        readonly VisualElement endButtons, skip, score, headBar;
        readonly GameSession session;
        readonly MapView map;
        readonly GameArt art;
        readonly Camera gameCamera;
        readonly FilmMap wide;
        readonly FilmBattle battle;
        readonly List<Portrait> portraits = new();
        readonly List<(VisualElement flag, float at)> fallen = new();
        readonly List<(Label label, int value, float at)> counters = new();
        readonly List<(VisualElement face, float at)> heroes = new();
        Film film;
        Scene shown;
        Texture2D power;
        float time;
        bool ended;

        public bool Running { get; private set; }
        public event Action Closed;

        public WarFilm(VisualElement root, GameSession session, MapView map, GameArt art, GameAudio sound, Shader mapShader, Camera gameCamera)
        {
            (this.root, this.session, this.map, this.art, this.gameCamera) = (root, session, map, art, gameCamera);
            wide = new FilmMap(map.Data, map, art, mapShader);
            battle = new FilmBattle(art, sound);
            box = UiParts.Box(root, "film");
            box.pickingMode = PickingMode.Position;
            safe = root.Q("menuSafe");

            under = UiParts.Box(box, "film-layer");
            day = UiParts.Box(under, "film-day");
            dayText = UiParts.Text(day, "", "film-day-text");
            falls = UiParts.Box(under, "film-falls");
            strip = UiParts.Box(under, "film-strip");
            stripFill = UiParts.Box(UiParts.Box(strip, "film-strip-clip"), "film-strip-fill");
            stripMark = UiParts.Box(strip, "film-strip-mark");
            faces = UiParts.Box(box, "film-layer");

            close = UiParts.Box(box, "film-close");
            view = UiParts.Box(close, "film-view");
            verdict = UiParts.Text(close, "", "film-verdict");
            headBar = UiParts.Box(close, "film-bar");
            place = UiParts.Text(headBar, "", "film-place");
            score = UiParts.Box(close, "film-bar");
            score.AddToClassList("film-bar--low");
            mineFlag = UiParts.Box(score, "film-side-flag");
            mine = UiParts.Text(score, "", "film-side");
            UiParts.Picture(score, art.Of(Icon.War), "film-versus");
            theirs = UiParts.Text(score, "", "film-side");
            foeFlag = UiParts.Box(score, "film-side-flag");

            veil = UiParts.Box(box, "film-veil");
            UiParts.Text(veil, "Savaşın filmi", "film-title");
            end = UiParts.Box(box, "film-end");
            endFlag = UiParts.Box(end, "film-end-flag");
            endTitle = UiParts.Text(end, "", "film-end-title");
            numbers = UiParts.Box(end, "film-numbers");
            endButtons = UiParts.Box(end, "film-buttons");
            var again = new Button(Restart) { text = "BAŞTAN" };
            var done = new Button(Stop) { text = "KAPAT" };
            again.AddToClassList("menu-item");
            done.AddToClassList("menu-item");
            done.AddToClassList("menu-item--main");
            endButtons.Add(again);
            endButtons.Add(done);
            skip = new Button(Stop) { text = "Geç" };
            skip.AddToClassList("film-skip");
            over = UiParts.Box(box, "film-layer");
            over.Add(skip);
            UiParts.Show(box, false);
        }

        public void Play()
        {
            var data = map.Data;
            film = new Film(session.World, session.Player, c => session.World.Plan?.Active[c] ?? data.countries[c].playable);
            Running = true;
            map.AlwaysDay = true;
            gameCamera.enabled = false;
            wide.Open(film);
            DrawPower();
            BuildEnd();
            falls.Clear();
            fallen.Clear();
            foreach (var (at, country) in film.Falls)
            {
                var flag = UiParts.Picture(falls, art.Flag(country), "film-fallen");
                UiParts.Box(flag, "film-strike");
                fallen.Add((flag, (float)at));
            }
            faces.Clear();
            portraits.Clear();
            foreach (var star in film.Stars)
            {
                if (star.Honour.Province < 0) continue;
                var p = new Portrait { star = star, face = new GeneralFace(art) { StarSize = 13 * K } };
                p.face.AddToClassList("dock-ghost");
                faces.Add(p.face);
                portraits.Add(p);
            }
            UiParts.Show(box, true);
            Restart();
        }

        void Restart()
        {
            time = 0;
            ended = false;
            shown = null;
            battle.Close();
            wide.Rewind();
            endButtons.SetEnabled(false);
            Tick(0);
        }

        public void Stop()
        {
            if (!Running) return;
            Running = false;
            UiParts.Show(box, false);
            battle.Close();
            wide.Close();
            map.AlwaysDay = false;
            view.style.backgroundImage = StyleKeyword.None;
            if (power) UnityEngine.Object.Destroy(power);
            Closed?.Invoke();
        }

        static float Smooth(float v) => Mathf.SmoothStep(0, 1, v);

        /// <summary>Shows the film as it is this much later.</summary>
        public void Tick(float dt)
        {
            if (!Running) return;
            Inset(under);
            Inset(over);
            time = Mathf.Min(time + dt, (float)film.Length + 1);
            float second = (float)film.WarAt(time, out var scene, out double inside), now = (float)inside;
            float last = time - (float)(film.Length - Film.Outro), ending = Smooth(last / 1.6f);
            float near = scene == null ? 0 : Smooth(now / .8f) * (1 - Smooth((now - 4.7f) / .7f));
            // Behind the end card the last wave runs out.
            wide.Draw(time, second + Mathf.Max(0, last), scene, near, ending);
            Close(scene, now);
            Bars(second, Smooth((time - 1.3f) / .6f) * (1 - ending) * (1 - Smooth(near * 2.5f)));
            Faces(second, Mathf.Max(near, ending));
            veil.style.opacity = Smooth(time / .4f) * (1 - Smooth((time - 1.5f) / .6f));
            UiParts.Show(veil, time < 2.2f);
            End(last, ending);
        }

        /// <summary>Clear of notches and round corners, like the menu.</summary>
        void Inset(VisualElement layer)
        {
            layer.style.left = safe.style.marginLeft.value;
            layer.style.top = safe.style.marginTop.value;
            layer.style.right = safe.style.marginRight.value;
            layer.style.bottom = safe.style.marginBottom.value;
        }

        // ---- Close up ----

        void Close(Scene scene, float now)
        {
            float alpha = scene == null ? 0 : Smooth((now - .35f) / .45f) * (1 - Smooth((now - 4.75f) / .45f));
            UiParts.Show(close, alpha > 0);
            if (scene == null)
            {
                if (shown != null) battle.Close();
                shown = null;
                return;
            }
            if (scene != shown)
            {
                shown = scene;
                bool tall = Screen.height > Screen.width;
                int height = tall ? Mathf.RoundToInt(Screen.width * 1.2f) : Screen.height;
                battle.Open(scene, film.Player, Screen.width, height, wide.TintOf(scene.Good ? scene.Foe : film.Player));
                view.style.backgroundImage = Background.FromRenderTexture(battle.Picture);
                view.EnableInClassList("film-view--tall", tall);
                place.text = map.Data.provinces[scene.Province].name;
                UiParts.SetPicture(mineFlag, art.Flag(film.Player));
                UiParts.SetPicture(foeFlag, art.Flag(scene.Foe));
                verdict.text = scene.Ending switch { Ending.Conquered => "FETHEDİLDİ", Ending.Defended => "PÜSKÜRTÜLDÜ", Ending.Won => "KAZANILDI", Ending.Lost => "KAYBEDİLDİ", _ => "SALDIRI KIRILDI" };
                verdict.EnableInClassList("film-verdict--bad", !scene.Good);
            }
            battle.Draw(now);
            close.style.opacity = alpha;
            Set(mine, battle.Mine);
            Set(theirs, battle.Theirs);
            float w = Smooth((now - 3.75f) / .35f) * (1 - Smooth((now - 4.8f) / .35f));
            verdict.style.opacity = w;
            verdict.style.scale = new Scale(Vector2.one * (1.25f - .25f * w));

            static void Set(Label label, int count)
            {
                string text = count.ToString();
                if (label.text == text) return;
                label.text = text;
                label.EnableInClassList("film-side--none", count == 0);
            }
        }

        // ---- Around the map ----

        void Bars(float second, float alpha)
        {
            day.style.opacity = strip.style.opacity = falls.style.opacity = alpha;
            string text = session.DayText(film.TimeAt(second));
            if (dayText.text != text) dayText.text = text;
            float share = second / (float)film.WarLength * 100;
            stripFill.parent.style.width = Length.Percent(share);
            stripMark.style.left = Length.Percent(share);
            stripFill.style.width = strip.contentRect.width;
            foreach (var (flag, at) in fallen)
            {
                float q = Smooth((second - at) / .45f);
                flag.style.opacity = q;
                flag.style.scale = new Scale(Vector2.one * (2 - q));
            }
        }

        void Faces(float second, float near)
        {
            foreach (var p in portraits)
            {
                float q = second - (float)p.star.At;
                bool on = q >= 0 && q <= FaceSeconds && near < .05f;
                UiParts.Show(p.face, on);
                if (!on) continue;
                Vector2 at = wide.PointOf(p.star.Honour.Province);
                var screen = wide.Camera.WorldToViewportPoint(new Vector3(at.x, at.y, 0));
                float width = root.layout.width, height = root.layout.height;
                p.face.Set(p.star.Honour.Kind, new Look(Mood.Happy), 46 * K * (1 + .35f * (1 - Smooth(q / .3f))), p.star.Honour.Rank);
                p.face.style.opacity = Smooth(q / .25f) * (1 - Smooth((q - 2) / .4f));
                p.face.style.left = Mathf.Clamp(screen.x * width, 100, width - 100);
                p.face.style.top = Mathf.Clamp((1 - screen.y) * height - 78, 120, height - 230);
            }
        }

        /// <summary>The share of every country in the land of the great ones, day by day. The player's is the bright one.</summary>
        void DrawPower()
        {
            var countries = map.Data.countries;
            var pixels = new Color32[StripWidth * StripHeight];
            for (int x = 0; x < StripWidth; x++)
            {
                var count = new int[countries.Length];
                int sum = 0;
                foreach (int o in film.OwnersAt((x + .5f) / StripWidth * film.WarLength))
                {
                    if (!countries[o].playable) continue;
                    count[o]++;
                    sum++;
                }
                float y = 0;
                for (int c = 0; c < countries.Length; c++)
                {
                    // The player lies at the bottom, whatever the order of the countries.
                    int who = c == 0 ? film.Player : c <= film.Player ? c - 1 : c;
                    if (count[who] == 0) continue;
                    // The golden line above the player takes a little room of its own.
                    float to = y + (float)count[who] / sum * (StripHeight - LineHeight);
                    var tint = wide.TintOf(who);
                    if (who != film.Player) tint = Color.Lerp(new Color(.06f, .07f, .08f), tint, .45f);
                    for (int v = Mathf.RoundToInt(y); v < Mathf.RoundToInt(to); v++) pixels[v * StripWidth + x] = tint;
                    if (who == film.Player) for (int v = Mathf.RoundToInt(to); v < Mathf.RoundToInt(to) + LineHeight; v++) pixels[v * StripWidth + x] = new Color32(255, 214, 104, 255);
                    y = who == film.Player ? to + LineHeight : to;
                }
            }
            power = new Texture2D(StripWidth, StripHeight, TextureFormat.RGBA32, false) { name = "Güç şeridi", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            power.SetPixels32(pixels);
            power.Apply(false, true);
            stripFill.style.backgroundImage = new StyleBackground(power);
        }

        // ---- The end ----

        void BuildEnd()
        {
            int who = film.Winner >= 0 ? film.Winner : film.Player;
            UiParts.SetPicture(endFlag, art.Flag(who));
            endTitle.text = film.Winner >= 0 ? GameText.Upper(map.Data.countries[who].name) + " KAZANDI" : "ELENDİN";
            numbers.Clear();
            counters.Clear();
            heroes.Clear();
            int own = 0;
            foreach (int o in film.OwnersAt(film.WarLength + 1)) if (o == film.Player) own++;
            foreach (var (value, name) in new[] { (own, "eyalet"), (film.Battles, "savaş"), (session.DayOf(film.TimeAt(film.WarLength)), "gün") })
            {
                var cell = UiParts.Box(numbers, "film-number");
                counters.Add((UiParts.Text(cell, "0", "film-number-value"), value, 1.4f + counters.Count * .25f));
                UiParts.Text(cell, name, "film-number-name");
            }
            foreach (var g in session.World.GeneralsOf(film.Player))
            {
                var cell = UiParts.Box(numbers, "film-hero");
                var face = new GeneralFace(art) { StarSize = 14 * K };
                face.AddToClassList("film-hero-face");
                cell.Add(face);
                face.Set(g.Kind, new Look(film.Winner == film.Player ? Mood.Happy : Mood.Sad), 58 * K, g.Rank);
                heroes.Add((cell, 2.2f + heroes.Count * .25f));
            }
        }

        void End(float last, float shows)
        {
            UiParts.Show(end, shows > 0);
            UiParts.Show(skip, shows <= 0);
            if (shows <= 0) return;
            end.style.opacity = shows;
            endFlag.style.opacity = endTitle.style.opacity = Smooth((last - .9f) / .5f);
            foreach (var (label, value, at) in counters)
            {
                float q = Smooth((last - at) / .5f);
                label.parent.style.opacity = q;
                string text = Mathf.RoundToInt(value * q).ToString();
                if (label.text != text) label.text = text;
            }
            foreach (var (face, at) in heroes) face.style.opacity = Smooth((last - at) / .5f);
            float ready = Smooth((last - 3.2f) / .5f);
            endButtons.style.opacity = ready;
            if (ended || ready < .5f) return;
            ended = true;
            endButtons.SetEnabled(true);
        }
    }
}
