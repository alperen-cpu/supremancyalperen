using System;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>What the four scenarios are called, how they are won, and how the map looks in each of them.</summary>
    public static class ScenarioText
    {
        public class Card
        {
            public string Title, Goal, Time;
            public Icon Icon;
            public (Icon icon, string text)[] Rules;
            /// <summary>What a card and the waiting room show of the map: the middle and the width.</summary>
            public Vector3 Small, Large;
        }

        static readonly Card[] Cards =
        {
            null,
            new Card
            {
                Title = "İKİ BLOK", Goal = $"5’e 5 takım. {Balance.BlocGoal} eyalete ulaşan blok kazanır.", Time = "2 saat", Icon = Icon.Alliance,
                Rules = new[] { (Icon.Alliance, "Takımın sabit, birbirinize saldıramazsınız"), (Icon.Crown, $"{Balance.BlocGoal} eyalete ilk ulaşan blok kazanır"), (Icon.Manpower, "Boş ülkeleri botlar oynar") },
                Small = new Vector3(4, -6, 43), Large = new Vector3(5, -6, 60)
            },
            new Card
            {
                Title = "PETROL SAVAŞI", Goal = "7 petrol şehrinden 4’ünü bir gün elde tut.", Time = "1 saat", Icon = Icon.Oil,
                Rules = new[] { (Icon.Oil, "4 petrol şehrini 24 oyun saati tutan kazanır"), (Icon.Money, "Her petrol şehri ek para getirir"), (Icon.Fort, "Yalnız Ortadoğu, Avrupa kapalı") },
                Small = new Vector3(23, -17, 26), Large = new Vector3(21, -19, 40)
            },
            new Card
            {
                Title = "SON KALE", Goal = "Birlikte 6 bot ülkeye karşı 7 gün dayanın.", Time = "1 saat", Icon = Icon.Fort,
                Rules = new[] { (Icon.Alliance, "Dört oyuncu aynı taraftasınız"), (Icon.War, "Her gün daha büyük bir saldırı gelir"), (Icon.Fort, $"7. günde {Balance.StrongholdsNeeded} başkent ayaktaysa kazanırsınız") },
                Small = new Vector3(3, -11, 36), Large = new Vector3(4, -9, 54)
            },
            new Card
            {
                Title = "BÜYÜK SAVAŞ", Goal = "Tarafsız yok. Başkentin düşerse elenirsin.", Time = "1 saat", Icon = Icon.War,
                Rules = new[] { (Icon.War, "Bütün dünya paylaşılmış, savaş hemen başlar"), (Icon.Tank, "Herkes tank ve uçakla başlar"), (Icon.Capture, "Başkentini kaybeden elenir") },
                Small = new Vector3(8, -7, 42), Large = new Vector3(7, -7, 60)
            }
        };

        public const int First = (int)Scenario.Blocs, Last = (int)Scenario.GreatWar;

        public static Card Of(Scenario scenario) => Cards[(int)scenario];

        // ---- The map ----

        static readonly Color32 Blue = new Color32(62, 110, 158, 255), Red = new Color32(168, 62, 50, 255), Aside = new Color32(56, 59, 55, 255),
            Desert = new Color32(84, 80, 62, 255), Attackers = new Color32(104, 34, 30, 255), Calm = new Color32(52, 46, 43, 255);
        public static readonly Color32 Shut = new Color32(30, 33, 34, 255);

        static readonly (Vector2 from, Vector2 to)[] Attacks =
        {
            (new Vector2(-6, 1), new Vector2(-6.5f, -4.5f)), (new Vector2(-13, -2), new Vector2(-8.5f, -6.5f)), (new Vector2(10.5f, 5), new Vector2(7, 2)),
            (new Vector2(14, -2), new Vector2(12.5f, -6.5f)), (new Vector2(23, -12), new Vector2(17, -10.5f)), (new Vector2(19, -25), new Vector2(13.5f, -24))
        };

        /// <summary>Colours the map like the start of a scenario. Pins oil cities, so call it after clearing the pins.</summary>
        public static void Paint(OwnerMap map, MapData data, GameArt art, Plan plan, bool small)
        {
            map.Arrows = plan != null && plan.Waves ? Attacks : null;
            if (plan == null)
            {
                map.Shade = null;
                map.Own(p => data.provinces[p].country);
                return;
            }
            map.Shade = p =>
            {
                int owner = plan.Provinces[p].owner, team = plan.Team[owner];
                if (plan.Closed[p]) return Shut;
                if (plan.Oil.Length > 0) return plan.Seats[owner] ? null : (Color?)Desert;
                if (plan.Waves) return team == 0 ? null : (Color?)(team == 1 ? Attackers : Calm);
                if (plan.Goal > 0) return team == 0 ? Blue : team == 1 ? Red : Aside;
                return null;
            };
            map.Own(p => plan.Provinces[p].owner);
            foreach (int p in plan.Oil)
            {
                var ring = UiParts.Box(null, "oil-pin");
                ring.EnableInClassList("oil-pin--small", small);
                UiParts.Picture(ring, art.Of(Icon.Oil), "oil-pin-icon");
                map.Pin(ring, new Vector2(data.provinces[p].x, data.provinces[p].y));
            }
        }

        /// <summary>Shows the part of the map a scenario is about, in a picture that takes so much of the screen.</summary>
        public static void Look(OwnerMap map, Vector3 view, float width, float height) =>
            map.Look(view, view.z * Mathf.Min(width, height) * Mathf.Max(1 / width, .86f / height));

        // ---- During a match ----

        /// <summary>Countries that can still win, besides being on the map.</summary>
        static int Alive(World w)
        {
            int count = 0;
            for (int c = 0; c < w.CountryCount; c++) if (w.Plan.Active[c] && !w.HasFallen(c)) count++;
            return count;
        }

        public static Icon ScoreIcon(World w) => w.Scenario == Scenario.Oil ? Icon.Oil : w.Scenario == Scenario.LastStand ? Icon.Fort : Icon.Crown;

        /// <summary>What a country has towards victory. A match that has been won only goes on for land.</summary>
        public static int Points(World w, int country) => w.Endless ? w.CountProvinces(country) : w.PointsOf(country);
        public static string Unit(World w) => w.HasProjects && !w.Endless ? "puan" : "eyalet";

        /// <summary>The number at the top of the screen.</summary>
        /// <param name="pending">Provinces whose flag is still on its way up.</param>
        public static string Score(World w, int me, int pending) => w.Scenario switch
        {
            Scenario.Blocs => $"{w.CountTeam(me) - pending}/{Balance.BlocGoal}",
            Scenario.Oil => $"{w.OilOf(me)}/{Balance.OilGoal}",
            Scenario.LastStand => $"{w.CapitalsLeft}/4 başkent",
            Scenario.GreatWar => $"{Alive(w)} ülke kaldı",
            _ => $"{Points(w, me) - pending}/{(w.Endless ? w.ProvinceCount : Balance.VictoryProvinces)}"
        };

        /// <summary>How the match is won, for the ranking.</summary>
        public static string Aim(World w)
        {
            string left = GameText.Duration(w.MatchLeft);
            return w.Scenario switch
            {
                Scenario.Blocs => $"{Balance.BlocGoal} eyalet bloğa kazandırır · Bitişe {left}",
                Scenario.Oil => $"{Balance.OilGoal} petrol şehrini bir gün tutan kazanır · Bitişe {left}",
                Scenario.LastStand => $"{Balance.StrongholdsNeeded} başkent ayakta kalmalı · Bitişe {left}",
                Scenario.GreatWar => $"Başkenti düşen elenir · Bitişe {left}",
                _ => $"{Balance.VictoryProvinces} puan kazandırır: eyalet 1, büyük proje {Balance.ProjectPoints} · Bitişe {left}"
            };
        }

        public static string LastDay(Scenario scenario) => scenario switch
        {
            Scenario.Blocs => "Son gün, büyük blok kazanacak",
            Scenario.Oil => "Son gün, en çok petrol şehri olan kazanacak",
            Scenario.LastStand => $"Son gün, {Balance.StrongholdsNeeded} başkent ayakta kalmalı",
            Scenario.Free => "Son gün, en çok puanı olan kazanacak",
            _ => "Son gün, en büyük ülke kazanacak"
        };

        /// <summary>Why the match ended as it did.</summary>
        public static string Ending(World w, int me, Func<int, string> name)
        {
            int winner = w.Winner;
            switch (w.Scenario)
            {
                case Scenario.Blocs:
                    string bloc = w.HasWon(me) ? "Bloğun" : "Karşı blok";
                    return w.CountTeam(winner) >= Balance.BlocGoal ? $"{bloc} {Balance.BlocGoal} eyalete ulaştı" : $"{bloc} süre dolunca daha büyüktü";
                case Scenario.Oil:
                    return w.OilOf(winner) >= Balance.OilGoal ? $"{name(winner)} {w.OilOf(winner)} petrol şehrini elinde tuttu" : $"{name(winner)} süre dolunca en çok petrol şehrine sahipti";
                case Scenario.LastStand:
                    return w.CapitalsLeft > 0 ? $"{w.CapitalsLeft} başkent ayakta kaldı" : "Bütün başkentler düştü";
                case Scenario.GreatWar:
                    return Alive(w) == 1 ? $"{name(winner)} ayakta kalan tek ülke" : $"{name(winner)} süre dolunca en büyük ülkeydi";
                default:
                    return name(winner) + (w.PointsOf(winner) >= Balance.VictoryProvinces ? $" {Balance.VictoryProvinces} puana ulaştı" : " süre dolunca en çok puana sahipti");
            }
        }

        /// <summary>How full the bar of a country is in the ranking, and the number beside it.</summary>
        public static (float part, string text) Rank(World w, int country, int goal) => w.Scenario switch
        {
            Scenario.Oil => ((float)w.OilOf(country) / Balance.OilGoal, $"{w.OilOf(country)}/{Balance.OilGoal}"),
            Scenario.Free => ((float)Points(w, country) / goal, Points(w, country).ToString()),
            _ => (w.CountProvinces(country) / 50f, w.CountProvinces(country).ToString())
        };
    }
}
