using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>What friends say to each other: words, picture orders and places on the map. In the waiting room and in the match.</summary>
    public class ChatBox : VisualElement
    {
        static readonly (Sign sign, string text)[] Signs = { (Sign.Attack, "Saldır"), (Sign.Defend, "Savun"), (Sign.Help, "Yardım"), (Sign.Peace, "Barış") };

        MapData data;
        readonly GameArt art;
        readonly World world;
        readonly VisualElement tabs;
        readonly ScrollView list;
        readonly TextField input;
        string shown;
        /// <summary>The map places and colours are taken from; a waiting room may be for another one than the last.</summary>
        public MapData Data { set => data = value; }

        /// <summary>To whom: a country or one of the two of <see cref="Wire"/>.</summary>
        public int To { get; private set; } = Wire.Everybody;
        /// <summary>A place in a line has been tapped.</summary>
        public Action<int> Show;
        /// <summary>The player wants to point at a place.</summary>
        public Action Point;
        public Action Closed;
        /// <summary>A line could not be sent.</summary>
        public Action Failed;

        /// <param name="world">The match, or null in the waiting room.</param>
        /// <param name="words">Whether anything may be written; strangers only send pictures.</param>
        public ChatBox(MapData data, GameArt art, World world, bool words = true)
        {
            (this.data, this.art, this.world) = (data, art, world);
            AddToClassList("chat");
            if (world != null) tabs = UiParts.Box(this, "chat-tabs");
            list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("chat-list");
            Add(list);
            list.contentContainer.style.justifyContent = Justify.FlexEnd;
            // A few lines stand at the bottom, beside the buttons.
            list.contentViewport.RegisterCallback<GeometryChangedEvent>(e => list.contentContainer.style.minHeight = e.newRect.height);
            Button point = null;
            if (world != null)
            {
                point = new Button(() => Point?.Invoke()) { name = "chatPoint" };
                point.AddToClassList("chat-point");
                point.Add(new Glyph(Glyph.Kind.Target));
            }
            if (world != null || !words)
            {
                var row = UiParts.Box(this, "chat-signs");
                if (!words && point != null)
                {
                    point.AddToClassList("chat-point--tall");
                    row.Add(point);
                }
                foreach (var (sign, text) in Signs)
                {
                    var button = new Button(() => Send("", sign));
                    button.AddToClassList("chat-sign");
                    UiParts.Picture(button, art.Of(IconOf(sign)), "chat-sign-icon");
                    UiParts.Text(button, text, "chat-sign-text");
                    row.Add(button);
                }
            }
            if (!words) return;
            var write = UiParts.Box(this, "chat-write");
            if (point != null) write.Add(point);
            input = new TextField { maxLength = Wire.TextLength, name = "chatInput" };
            input.AddToClassList("field");
            input.textEdition.placeholder = "Yaz…";
            input.textEdition.hidePlaceholderOnFocus = false;
            input.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
                e.StopPropagation();
                Write();
            }, TrickleDown.TrickleDown);
            write.Add(input);
            var send = new Button(Write) { name = "chatSend" };
            send.AddToClassList("chat-send");
            send.Add(new Glyph(Glyph.Kind.Send));
            write.Add(send);
        }

        static Icon IconOf(Sign sign) => sign switch { Sign.Attack => Icon.War, Sign.Defend => Icon.Fort, Sign.Help => Icon.Truck, _ => Icon.Peace };
        int Me => Online.Match?.country ?? Array.Find(Online.Seats, s => s.id == Online.Id)?.country ?? -1;

        void Write()
        {
            string text = input.value.Trim();
            if (text.Length == 0) return;
            if (Send(text, Sign.None)) input.value = "";
        }

        bool Send(string text, Sign sign)
        {
            bool sent = Online.Say(To, text, sign);
            if (!sent) Failed?.Invoke();
            return sent;
        }

        public void SendPlace(int province)
        {
            if (!Online.Say(To, "", Sign.None, province)) Failed?.Invoke();
        }

        /// <summary>The channel in which a line stands: everybody, allies, or the other country of a private talk.</summary>
        int ChannelOf(LineData line) => line.to < 0 ? line.to : line.country == Me ? line.to : line.country;

        /// <summary>Turns to the channel of a line.</summary>
        public void Open(LineData line)
        {
            if (line != null && world != null) To = ChannelOf(line);
            Refresh();
        }

        public void Refresh()
        {
            bool allied = world != null && Array.Exists(Online.Seats, s => s.country != Me && s.country >= 0 && world.RelationOf(Me, s.country) == Relation.Alliance);
            if (To == Wire.Allies && !allied) To = Wire.Everybody;
            if (tabs != null) FillTabs(allied);
            // Every change of seats asks for a refresh; the lines are only made anew when there is something new in them.
            string now = $"{To} {Online.Lines.Count} {(Online.Lines.Count > 0 ? Online.Lines[^1].number : 0)} {Me}";
            if (now == shown) return;
            shown = now;
            list.Clear();
            foreach (var line in Online.Lines) if (ChannelOf(line) == To) list.Add(Bubble(line, false));
            if (list.childCount == 0) UiParts.Text(list.contentContainer, "Henüz mesaj yok", "chat-empty");
            // After the layout, or it would not know how long the list is.
            list.schedule.Execute(() => list.scrollOffset = new Vector2(0, float.MaxValue)).StartingIn(30);
        }

        void FillTabs(bool allied)
        {
            tabs.Clear();
            Tab(Wire.Everybody, "Herkes", null);
            if (allied) Tab(Wire.Allies, "İttifak", art.Of(Icon.Alliance));
            foreach (var s in Online.Seats) if (s.country != Me && s.country >= 0) Tab(s.country, Online.Seats.Length > 3 ? "" : s.name, art.Flag(s.country));
            UiParts.Box(tabs, "space");
            var close = UiParts.Cross(new Button(() => Closed?.Invoke()) { name = "chatClose" });
            close.AddToClassList("chat-close");
            tabs.Add(close);
        }

        void Tab(int to, string text, Sprite picture)
        {
            var tab = new Button(() =>
            {
                To = to;
                Refresh();
            });
            tab.AddToClassList("chat-tab");
            tab.EnableInClassList("chat-tab--on", To == to);
            if (picture) UiParts.Picture(tab, picture, to >= 0 ? "chat-tab-flag" : "chat-tab-icon");
            if (text.Length > 0) Plain(UiParts.Text(tab, text, "chat-tab-text"));
            tabs.Add(tab);
        }

        /// <summary>People write names and lines: what looks like markup is shown as it is.</summary>
        static Label Plain(Label label)
        {
            label.enableRichText = false;
            label.parseEscapeSequences = false;
            return label;
        }

        /// <param name="brief">Over the map instead of in the list: without the small map.</param>
        public VisualElement Bubble(LineData line, bool brief)
        {
            bool own = line.country == Me && line.name == Online.Name;
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("bubble-row");
            row.EnableInClassList("bubble-row--own", own && !brief);
            if (line.country >= 0) UiParts.Picture(row, art.Flag(line.country), "bubble-flag");
            var bubble = UiParts.Box(row, "bubble");
            bubble.EnableInClassList("bubble--own", own && !brief);
            var name = Plain(UiParts.Text(bubble, own ? "Sen" : line.name, "bubble-name"));
            if (line.country >= 0 && ColorUtility.TryParseHtmlString(data.countries[line.country].color, out var color)) name.style.color = Color.Lerp(color, Color.white, .45f);
            if (line.sign != 0) UiParts.Picture(bubble, art.Of(IconOf((Sign)line.sign)), brief ? "bubble-sign--small" : "bubble-sign");
            if (!string.IsNullOrEmpty(line.text)) Plain(UiParts.Text(bubble, line.text, "bubble-text"));
            if (line.province < 0) return row;
            var p = data.provinces[line.province];
            if (!brief && world != null)
            {
                var place = new Button(() => Show?.Invoke(line.province));
                place.AddToClassList("bubble-place");
                var small = new OwnerMap(data).Own(world.OwnerOf).Look(new Vector2(p.x, p.y), 6);
                small.Pin(UiParts.Box(null, "place-ring"), new Vector2(p.x, p.y));
                place.Add(small);
                bubble.Add(place);
            }
            UiParts.Text(bubble, brief ? $"{p.name} · yer gösterdi" : $"{p.name} · haritada göster", "bubble-where");
            return row;
        }
    }

    /// <summary>Small drawn signs for buttons.</summary>
    public class Glyph : VisualElement
    {
        public enum Kind { Send, Target, Chat, Tick, Plus, Back, Trash, Gear, Medal }
        readonly Kind kind;

        public Glyph(Kind kind)
        {
            this.kind = kind;
            pickingMode = PickingMode.Ignore;
            AddToClassList("glyph");
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            var r = contentRect;
            Vector2 At(float x, float y) => new Vector2(r.x + r.width * x, r.y + r.height * y);
            pen.fillColor = pen.strokeColor = resolvedStyle.color;
            pen.lineWidth = r.width * .11f;
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            void Line(params float[] xy)
            {
                pen.BeginPath();
                pen.MoveTo(At(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) pen.LineTo(At(xy[i], xy[i + 1]));
            }
            switch (kind)
            {
                case Kind.Send:
                    Line(.1f, .12f, .95f, .5f, .1f, .88f, .28f, .5f);
                    pen.ClosePath();
                    pen.Fill();
                    break;
                case Kind.Medal:
                    Line(.26f, .04f, .74f, .04f, .62f, .42f, .38f, .42f);
                    pen.ClosePath();
                    pen.Fill();
                    pen.BeginPath();
                    pen.Arc(At(.5f, .69f), r.width * .22f, 0, 360);
                    pen.ClosePath();
                    pen.Stroke();
                    break;
                case Kind.Gear:
                    pen.lineWidth = r.width * .2f;
                    pen.BeginPath();
                    pen.Arc(r.center, r.width * .27f, 0, 360);
                    pen.ClosePath();
                    pen.Stroke();
                    pen.lineCap = LineCap.Butt;
                    for (int i = 0; i < 8; i++)
                    {
                        var way = new Vector2(Mathf.Cos(i * Mathf.PI / 4), Mathf.Sin(i * Mathf.PI / 4)) * r.width;
                        pen.BeginPath();
                        pen.MoveTo(r.center + way * .34f);
                        pen.LineTo(r.center + way * .5f);
                        pen.Stroke();
                    }
                    break;
                case Kind.Target:
                    pen.BeginPath();
                    pen.Arc(r.center, r.width * .3f, 0, 360);
                    pen.ClosePath();
                    pen.Stroke();
                    foreach (var (x, y) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
                    {
                        Line(.5f + x * .2f, .5f + y * .2f, .5f + x * .46f, .5f + y * .46f);
                        pen.Stroke();
                    }
                    break;
                case Kind.Chat:
                    Line(.1f, .16f, .9f, .16f, .9f, .7f, .48f, .7f, .26f, .9f, .26f, .7f, .1f, .7f);
                    pen.ClosePath();
                    pen.Fill();
                    pen.strokeColor = new Color(.07f, .1f, .12f);
                    pen.lineWidth = r.width * .08f;
                    Line(.27f, .35f, .73f, .35f);
                    pen.Stroke();
                    Line(.27f, .52f, .55f, .52f);
                    pen.Stroke();
                    break;
                case Kind.Tick:
                    Line(.16f, .54f, .4f, .78f, .86f, .24f);
                    pen.Stroke();
                    break;
                case Kind.Plus:
                    Line(.5f, .15f, .5f, .85f);
                    pen.Stroke();
                    Line(.15f, .5f, .85f, .5f);
                    pen.Stroke();
                    break;
                case Kind.Trash:
                    pen.lineWidth = r.width * .08f;
                    Line(.14f, .26f, .86f, .26f);
                    pen.Stroke();
                    Line(.37f, .24f, .37f, .12f, .63f, .12f, .63f, .24f);
                    pen.Stroke();
                    Line(.23f, .28f, .3f, .9f, .7f, .9f, .77f, .28f);
                    pen.Stroke();
                    Line(.42f, .42f, .42f, .74f);
                    pen.Stroke();
                    Line(.58f, .42f, .58f, .74f);
                    pen.Stroke();
                    break;
                case Kind.Back:
                    Line(.64f, .16f, .32f, .5f, .64f, .84f);
                    pen.Stroke();
                    break;
            }
        }
    }
}
