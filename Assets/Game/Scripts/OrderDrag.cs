using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Orders by dragging: pull an army, a fleet or the planes of a base onto a target and let go. Back on the start nothing happens.
    /// A tapped target is aimed at in the same way, but stays until the player confirms it.
    /// </summary>
    public class OrderDrag
    {
        /// <summary>Points around the start in which letting go means nothing.</summary>
        const float Home = 62;
        const float ThinkSeconds = .25f;

        readonly GameSession session;
        readonly MapView map;
        readonly OrderBox box;
        readonly List<Vector2> way = new();

        Army army;
        int from = -1, count;
        int[] send;
        bool moved;

        // What the finger points at, worked out again when that changes.
        OrderLook look;
        bool home, valid;
        /// <summary>Not an order yet, but nothing wrong either.</summary>
        bool quiet;
        int province;
        Army foe;
        Vector2 point;
        (int province, Army foe, bool home) thought;
        Vector2 thoughtAt;
        float nextThought;
        // A tapped target does not follow the finger.
        bool planned;
        Army goalArmy;
        int goalProvince;
        /// <summary>What the player chose on the card, and the province whose works are aimed at, or -1.</summary>
        bool? wantsWorks;
        int works = -1;

        /// <summary>The army or base in the player's hand is about to be ordered around; panels make room.</summary>
        public Action Taken;
        public Action<Army, int, int[]> March;
        public Action<Army, Vector2, int> Sail;
        public Action<int, Army, int> Strike;
        public Action<int, int, int> Wreck;
        public Action<int, int, int> Transfer;
        /// <summary>Let go where nothing can be done; the province there, or -1.</summary>
        public Action<int> Refused;

        public bool Active => army != null || from >= 0;
        /// <summary>The province the order goes to, or -1 at sea.</summary>
        public int Province => works >= 0 ? works : foe != null ? foe.OnRoad ? -1 : foe.From : province;

        /// <summary>An army and works in the same city, between which the player may choose; the army is null when there is no choice.</summary>
        public (Army army, int province, bool works) Choice { get; private set; }

        /// <summary>Aims a plan at the works of the city, or at its army.</summary>
        public bool Prefer(bool atWorks, float zoom)
        {
            var before = wantsWorks;
            wantsWorks = atWorks;
            nextThought = 0;
            Look(thoughtAt, zoom);
            if (valid) return true;
            wantsWorks = before;
            nextThought = 0;
            Look(thoughtAt, zoom);
            return false;
        }

        public OrderDrag(GameSession session, MapView map, OrderBox box)
        {
            this.session = session;
            this.map = map;
            this.box = box;
        }

        World World => session.World;
        Vector2 Start => army != null ? map.HandleOf(army) : map.PlanesOf(from) ?? map.PointOf(from);

        /// <summary>Whether something that takes orders is at this point; it is in hand from now on.</summary>
        /// <param name="chosen">Units the open army card would send, or null for all.</param>
        /// <param name="planes">Planes the open card of a base would send.</param>
        public bool Take(Vector2 at, float zoom, Func<Army, int[]> chosen, Func<int, int> planes)
        {
            if (!session.Playing || World.Winner >= 0) return false;
            // The sign of a city is for opening it.
            if (map.CityAt(at) >= 0) return false;
            var hit = map.ArmyAt(at);
            if (hit != null && hit.Owner != session.Player) return false;
            int hangar = hit == null ? map.PlanesAt(at, zoom * .07f) : map.PlanesAt(at);
            // The planes stand next to the army: what lies right under the finger counts.
            if (hit != null && hangar >= 0 && Vector2.Distance(at, map.PlanesOf(hangar) ?? at) < Vector2.Distance(at, map.HandleOf(hit)) && World.PlanesReady(hangar) > 0) hit = null; else if (hit != null) hangar = -1;
            if (hit == null && (hangar < 0 || World.OwnerOf(hangar) != session.Player || World.PlanesReady(hangar) == 0)) return false;
            army = hit;
            from = hangar;
            send = hit != null ? chosen(hit) : null;
            count = hit != null ? send?[(int)Unit.Warship] ?? 0 : planes(hangar);
            moved = false;
            nextThought = 0;
            wantsWorks = null;
            map.Held = army;
            Taken?.Invoke();
            if (from >= 0) map.ShowRange(from);
            return true;
        }

        /// <summary>Aims at a tapped target. False when no order can be given there.</summary>
        /// <param name="a">The army that goes, or null for planes of the base.</param>
        /// <param name="hit">The army that was tapped, or null for the place itself.</param>
        public bool Plan(Army a, int hangar, int[] units, int planes, Vector2 at, Army hit, float zoom)
        {
            Cancel();
            if (!session.Playing || World.Winner >= 0) return false;
            (army, from, send, count, moved, planned) = (a, hangar, units, a != null ? units[(int)Unit.Warship] : planes, true, true);
            (goalArmy, goalProvince, thoughtAt) = (hit, map.ProvinceAt(at), at);
            // A finger right on the refinery means it, not the army beside it.
            int under = a == null ? map.WorksAt(at) : -1;
            wantsWorks = under >= 0 ? true : null;
            if (under >= 0) (goalArmy, goalProvince, hit) = (null, under, null);
            // The arrow of planes ends where they go, not where the finger was.
            if (a == null) thoughtAt = hit != null ? map.HandleOf(hit) : goalProvince >= 0 ? map.PointOf(goalProvince) : at;
            nextThought = 0;
            Look(thoughtAt, zoom);
            if (valid) return true;
            Cancel();
            return false;
        }

        /// <summary>Keeps the plan up to date; false when it can no longer be carried out.</summary>
        public bool TickPlan(float zoom)
        {
            if (army != null && !army.Alive || goalArmy is { Alive: false } || from >= 0 && (World.OwnerOf(from) != session.Player || World.PlanesReady(from) == 0)) return false;
            if (from >= 0) count = Mathf.Min(count, World.PlanesReady(from));
            Look(thoughtAt, zoom);
            if (!valid) return false;
            if (way.Count > 0) way[0] = Start;
            if (from >= 0 && foe != null) way[^1] = map.HandleOf(foe);
            else if (works >= 0) way[^1] = map.WorksOf(works);
            map.Arrow.Point(way, look);
            map.Arrow.Aim(province, from >= 0 && foe != null ? map.HandleOf(foe) : null, look);
            return true;
        }

        /// <summary>The player agrees to the plan.</summary>
        public void Confirm(float zoom)
        {
            if (!Active) return;
            nextThought = 0;
            Look(thoughtAt, zoom);
            Finish(valid, true);
        }

        public void Cancel()
        {
            if (!Active) return;
            map.Arrow.Leave(false);
            End();
        }

        void End()
        {
            map.Held = null;
            map.Moods.Aimed = null;
            if (from >= 0) map.ShowRange(-1);
            army = null;
            from = -1;
            planned = false;
            goalArmy = null;
            works = -1;
            Choice = default;
            box.Hide();
        }

        public void Tick(Vector2 finger, Vector2 at, float zoom)
        {
            if (!Active) return;
            // The army may fall, or the base with it, while the player still aims.
            if (army != null && !army.Alive || from >= 0 && (World.OwnerOf(from) != session.Player || World.PlanesReady(from) == 0))
            {
                Cancel();
                return;
            }
            if (from >= 0) count = Mathf.Min(count, World.PlanesReady(from));
            Look(at, zoom);
            Vector2 start = Start;
            if (way.Count > 0) way[0] = start;
            if (way.Count > 1) way[^1] = at;
            if (home && !moved) map.Arrow.Hide();
            else if (home) { map.Arrow.Hide(); box.Say("Vazgeç"); }
            else map.Arrow.Point(way, look);
            map.Arrow.Aim(home ? -1 : province, from >= 0 && foe != null && valid ? map.HandleOf(foe) : null, look);
            if (!home || moved) box.Place(finger); else box.Hide();
        }

        public void Drop(Vector2 at, float zoom, bool overUI)
        {
            if (!Active) return;
            nextThought = 0;
            Look(at, zoom);
            Finish(valid && !home && !overUI, home || overUI || quiet);
        }

        void Finish(bool give, bool stay)
        {
            var (a, b, units, planes, target, enemy, goal, site) = (army, from, send, count, province, foe, point, works);
            if (give && enemy != null && b >= 0) way[^1] = map.HandleOf(enemy);
            else if (give && site >= 0) way[^1] = map.WorksOf(site);
            else if (give && target >= 0 && way.Count > 1) way[^1] = map.PointOf(target);
            if (give) map.Arrow.Point(way, look);
            if (home) map.Arrow.Hide(); else map.Arrow.Leave(give);
            End();
            if (!give)
            {
                if (!stay) Refused?.Invoke(target);
                return;
            }
            if (a != null && a.IsFleet) Sail(a, goal, planes);
            else if (a != null) March(a, target, units);
            else if (site >= 0) Wreck(b, site, planes);
            else if (enemy != null) Strike(b, enemy, planes);
            else Transfer(b, target, planes);
        }

        void Look(Vector2 at, float zoom)
        {
            home = !planned && Vector2.Distance(at, Start) < Home * zoom / 450;
            moved |= !home;
            var hit = planned ? goalArmy : map.ArmyAt(at);
            if (hit == army) hit = null;
            int under = planned ? goalProvince : map.ProvinceAt(at);
            bool sea = army != null && army.IsFleet;
            var aim = (under, hit, home);
            if (aim == thought && Time.unscaledTime < nextThought && !(sea && Vector2.Distance(at, thoughtAt) > zoom * .01f)) return;
            thought = aim;
            thoughtAt = at;
            nextThought = Time.unscaledTime + ThinkSeconds;
            look = OrderLook.None;
            map.Moods.Aimed = null;
            valid = quiet = false;
            foe = null;
            works = -1;
            Choice = default;
            point = at;
            province = under;
            way.Clear();
            way.Add(Start);
            if (home) return;
            if (sea) AimFleet(at, hit); else if (army != null) AimArmy(at, hit); else AimPlanes(at, hit);
        }

        void Wrong(string text, Vector2 at)
        {
            way.Add(at);
            box.Say(text);
        }

        void AimArmy(Vector2 at, Army hit)
        {
            if (hit != null && !hit.IsFleet) province = hit.OnRoad ? hit.To : hit.From;
            if (province < 0) { Wrong("Karaya bırak", at); return; }
            var result = World.Foresee(session.Player, army, province, send, out var f, true);
            if (result != CommandResult.Ok)
            {
                way.Add(at);
                if (result == CommandResult.AtPeace) box.Peace();
                else if (result == CommandResult.AlreadySo)
                {
                    // Still in its own province: neither wrong nor an order yet.
                    province = -1;
                    quiet = true;
                    box.Hide();
                    return;
                }
                else box.Say(result == CommandResult.NoPath ? "Oraya yol yok" : result == CommandResult.Busy ? "Yolda ya da savaşta bölünmez" : "Gidecek birlik seç");
                return;
            }
            valid = true;
            look = f.Outlook switch { Outlook.Win => OrderLook.Win, Outlook.Risky => OrderLook.Risky, Outlook.Lose => OrderLook.Lose, _ => OrderLook.Go };
            map.AddWay(way, army, f.Route);
            if (f.Foes.Count > 0)
                box.Tell(look, look == OrderLook.Win ? "Kazanırsın" : look == OrderLook.Risky ? "Riskli" : "Kaybedersin", session.Player, $"{f.Sent} → ", OrderBox.Range(f.Best, f.Worst), f.Enemy, OrderBox.Sum(f.Foes), f.Seconds);
            else if (look == OrderLook.Lose) box.Tell(look, "Çekilirken yok olur", session.Player, $"{f.Sent} → ", "0", -1, "", f.Seconds);
            else if (f.Joins != null) box.Tell(look, "Birleş", session.Player, $"{f.Sent} + {f.Joins.Size} = {f.Sent + f.Joins.Size}", "", -1, "", f.Seconds);
            else box.Tell(look, World.AtWar(session.Player, World.OwnerOf(province)) ? "Ele geçir" : "Git", session.Player, f.Sent.ToString(), "", -1, "", f.Seconds);
            Burn(f.Fuel);
            if (f.Late > 0 && f.LateOutlook > f.Outlook && f.LateOutlook >= Outlook.Risky) box.Warn(f.Late, f.LateOutlook == Outlook.Lose);
            if (f.General != null) Ask(f.General, f);
        }

        void Burn(double oil) => box.Burn(oil, World.StockOf(session.Player, Resource.Oil) >= oil);

        /// <summary>The general looks as the battle would end, and is named where the forecast owes something to them.</summary>
        void Ask(General g, Forecast f)
        {
            if (look == OrderLook.Win || look == OrderLook.Lose) map.Moods.Aimed = (army, look == OrderLook.Win ? Mood.Happy : Mood.Sad);
            bool sails = false;
            for (int i = 0, last = army.From; i < f.Route.Count; last = f.Route[i++]) sails |= World.LaneOf(last, f.Route[i]) != null;
            string what = g.Kind switch
            {
                GeneralKind.Celik when f.Foes.Count > 0 && army.CountOf(Unit.Tank) > 0 => "tank vuruşu",
                GeneralKind.Simsek => "hız",
                GeneralKind.Poyraz when sails => "ek deniz hasarı",
                _ => null
            };
            if (what != null) box.Aid(g, map.Moods.Of(g), GeneralText.Effect(g.Kind, g.Rank).value + " " + what);
        }

        void AimFleet(Vector2 at, Army hit)
        {
            bool enemy = hit != null && World.AtWar(session.Player, hit.Owner);
            if (hit != null) point = map.PointOf(hit);
            if (hit != null && hit.IsFleet) province = -1;
            else if (hit != null) province = hit.OnRoad ? hit.To : hit.From;
            if (province >= 0)
            {
                if (!World.HasHarbour(province)) { Wrong("Gemi karaya çıkamaz", at); return; }
                var (x, y) = World.HarbourOf(province);
                point = new Vector2((float)x, (float)y) / (float)GameSession.KilometresPerUnit;
            }
            var result = World.PlanSail(session.Player, army, point.x * GameSession.KilometresPerUnit, point.y * GameSession.KilometresPerUnit, count, out var course, out double seconds);
            if (result != CommandResult.Ok)
            {
                Wrong(result == CommandResult.NoPath ? "Oraya deniz yolu yok" : result == CommandResult.NoFuel ? "Petrol yok" : result == CommandResult.AlreadySo ? "Zaten orada" : result == CommandResult.Busy ? "Yolda bölünmez" : "Gidecek gemi seç", at);
                return;
            }
            valid = true;
            look = OrderLook.Go;
            for (int i = 2; i < course.Count; i += 2) way.Add(new Vector2((float)course[i], (float)course[i + 1]) / (float)GameSession.KilometresPerUnit);
            int ships = count > 0 ? count : army.Size;
            if (enemy) box.Tell(look, "Saldır", session.Player, ships.ToString(), "", hit.Owner, hit.Size.ToString(), seconds);
            else if (province >= 0 && World.AtWar(session.Player, World.OwnerOf(province))) box.Tell(look, "Limanı kapat", session.Player, ships.ToString(), "", World.OwnerOf(province), $"−%{(1 - Balance.BlockadeYield) * 100:0}", seconds);
            else box.Tell(look, province >= 0 ? "Limana git" : "Git", session.Player, ships.ToString(), "", -1, "", seconds);
            Burn(ships * Balance.FuelOf(Unit.Warship) * seconds / Game.Rules.World.Hour);
        }

        void AimPlanes(Vector2 at, Army hit)
        {
            way.Add(at);
            foe = hit != null && hit.Owner != session.Player ? hit : null;
            if (foe == null && province >= 0 && World.OwnerOf(province) != session.Player)
                foreach (var a in World.Armies)
                    if (!a.OnRoad && a.From == province && World.AtWar(session.Player, a.Owner) && (foe == null || a.Size > foe.Size)) foe = a;
            CommandResult result;
            int site = foe == null ? province : foe.OnRoad || foe.IsFleet ? -1 : foe.From;
            if (!planned && map.WorksAt(at) is >= 0 and var under) site = under;
            if (site >= 0 && World.IsTarget(site) && World.AtWar(session.Player, World.OwnerOf(site)))
            {
                bool wants = wantsWorks ?? (foe == null || !planned && map.WorksAt(at) == site);
                Choice = (foe, site, wants);
                if (wants)
                {
                    result = World.ForeseeWreck(session.Player, from, site, count, out var raid);
                    foe = null;
                    if (result == CommandResult.Ok)
                    {
                        valid = true;
                        look = OrderLook.Go;
                        province = works = site;
                        if (raid.Delay > 0) box.Tell(look, "Geciktir", session.Player, raid.Left < raid.Sent ? $"{raid.Sent} → " : "", raid.Left.ToString(), World.OwnerOf(site), $"+{GameText.Duration(raid.Delay)}", raid.Seconds);
                        else box.Tell(look, "Bombala", World.SpecialtyOf(site), raid.Before, raid.After, raid.Sent - raid.Left, raid.Seconds);
                        Burn(2 * count * Balance.FuelOf(Unit.Plane) * raid.Seconds / Game.Rules.World.Hour);
                        return;
                    }
                    Refuse(result);
                    return;
                }
            }
            if (foe != null)
            {
                province = -1;
                result = World.ForeseeRaid(session.Player, from, foe, count, out var strike);
                if (result == CommandResult.Ok)
                {
                    valid = true;
                    look = OrderLook.Go;
                    if (strike.Left < strike.Sent) box.Tell(look, "Bombala", session.Player, $"{strike.Sent} → ", strike.Left.ToString(), foe.Owner, $"{foe.Size} → {OrderBox.Range(strike.Best, strike.Worst)}", strike.Seconds);
                    else box.Tell(look, "Bombala", foe.Owner, $"{foe.Size} → ", OrderBox.Range(strike.Best, strike.Worst), -1, "", strike.Seconds);
                    // There and back.
                    Burn(2 * count * Balance.FuelOf(Unit.Plane) * strike.Seconds / Game.Rules.World.Hour);
                    return;
                }
            }
            else if (province >= 0 && province != from && World.OwnerOf(province) == session.Player)
            {
                result = World.ForeseeTransfer(session.Player, from, province, count, out double seconds);
                if (result == CommandResult.Ok)
                {
                    valid = true;
                    look = OrderLook.Go;
                    box.Tell(look, "Üsse taşı", session.Player, count.ToString(), "", -1, "", seconds);
                    Burn(count * Balance.FuelOf(Unit.Plane) * seconds / Game.Rules.World.Hour);
                    return;
                }
            }
            else
            {
                if (province >= 0 && World.OwnerOf(province) != session.Player && !World.AtWar(session.Player, World.OwnerOf(province))) box.Peace();
                else box.Say("Düşmanı göster");
                return;
            }
            Refuse(result);
        }

        void Refuse(CommandResult result)
        {
            if (result == CommandResult.AtPeace) box.Peace();
            else box.Say(result == CommandResult.NoFuel ? "Petrol yok" : result == CommandResult.TooFar ? "Menzil dışında" : result == CommandResult.NeedsBuilding ? "Orada hava üssü yok" : "Hazır uçak yok");
        }
    }
}
