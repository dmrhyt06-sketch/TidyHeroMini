using System.Collections;
using TMPro;
using UnityEngine;

namespace TidyHero.UI
{
    /// <summary>
    /// The top-left room card of the HUD: one comic card per room, each with its own palette, outline shape
    /// and drawn motif (all <see cref="ComicShape"/> vectors). Cards are built once from the
    /// <see cref="Styles"/> table; entering a room pops its card in, leaving pops it out (unscaled time),
    /// and a quick room change pops the old one out before the new one comes in.
    /// Rooms with displays show progress (count + bar); the others show a caption line.
    /// </summary>
    public class RoomCards
    {
        public enum Outline { Plate, Slant, Soft, Pill }
        public enum Motif { Shield, Dumbbell, Flask, Team, Dome }

        public readonly struct Style
        {
            public readonly string roomId, tab;
            public readonly Outline outline;
            public readonly Motif motif;
            public readonly Color fill, dots, tabFill, tabText, text, bar, badge;
            public readonly bool progress;
            public readonly float tilt;

            public Style(string roomId, string tab, Outline outline, Motif motif, Color fill, Color dots, Color tabFill, Color tabText,
                         Color text, Color bar, Color badge, bool progress, float tilt = 0f)
            {
                this.roomId = roomId; this.tab = tab; this.outline = outline; this.motif = motif;
                this.fill = fill; this.dots = dots; this.tabFill = tabFill; this.tabText = tabText;
                this.text = text; this.bar = bar; this.badge = badge; this.progress = progress; this.tilt = tilt;
            }
        }

        static Color C(float r, float g, float b) => new(r, g, b);

        /// <summary>One row per room id. Closed rooms (briefing, lounge, wc) have no card.</summary>
        public static readonly Style[] Styles =
        {
            // Armor Gallery: brushed steel plate with rivets, red shield badge.
            new("armory", "ARMORY", Outline.Plate, Motif.Shield, C(0.76f, 0.8f, 0.86f), C(0.56f, 0.61f, 0.7f),
                ComicTheme.Red, ComicTheme.White, ComicTheme.Ink, ComicTheme.Red, ComicTheme.Red, true),
            // Training Hall: hot orange, slanted, hazard stripes and a dumbbell on a starburst.
            new("training", "WORKOUT", Outline.Slant, Motif.Dumbbell, C(1f, 0.63f, 0.16f), C(0.92f, 0.42f, 0.04f),
                ComicTheme.Ink, ComicTheme.Yellow, ComicTheme.Ink, C(0.96f, 0.28f, 0.14f), ComicTheme.Yellow, true, -1.5f),
            // Laboratory: pale cyan, soft corners, floating hex cells, a flask on a green hexagon.
            new("lab", "SCIENCE", Outline.Soft, Motif.Flask, C(0.8f, 0.96f, 0.95f), C(0.47f, 0.84f, 0.82f),
                C(0.08f, 0.6f, 0.6f), ComicTheme.White, ComicTheme.Ink, C(0.2f, 0.78f, 0.86f), C(0.4f, 0.84f, 0.42f), true),
            // Reception: warm cream-gold pill, walnut tab, the team emblem.
            new("reception", "WELCOME", Outline.Pill, Motif.Team, C(1f, 0.93f, 0.77f), C(0.9f, 0.75f, 0.42f),
                C(0.42f, 0.25f, 0.15f), ComicTheme.White, ComicTheme.Ink, ComicTheme.Yellow, C(0.98f, 0.76f, 0.2f), false),
            // Great Hall: royal purple on a yellow shout-burst, the hall's dome on a red badge.
            new("hall", "THE MESS", Outline.Plate, Motif.Dome, C(0.43f, 0.3f, 0.73f), C(0.31f, 0.2f, 0.57f),
                ComicTheme.Yellow, ComicTheme.Ink, ComicTheme.White, ComicTheme.Yellow, ComicTheme.Red, false, 1f),
        };

        static readonly Color ReceptionCaption = C(0.42f, 0.25f, 0.15f);
        const string ReceptionLine = "TOP FLOOR  ·  HERO HQ";

        class Card
        {
            public Style style;
            public RectTransform root;
            public CanvasGroup group;
            public TextMeshProUGUI name, count, caption;
            public ComicBar bar;
            public Coroutine anim;
        }

        readonly MonoBehaviour host;
        readonly Card[] cards;
        int current = -1;

        public RoomCards(RectTransform parent, MonoBehaviour host)
        {
            this.host = host;
            cards = new Card[Styles.Length];
            for (int i = 0; i < Styles.Length; i++) cards[i] = Build(parent, Styles[i]);
        }

        public static int IndexOf(string roomId)
        {
            for (int i = 0; i < Styles.Length; i++) if (Styles[i].roomId == roomId) return i;
            return -1;
        }

        public bool HasProgress(int index) => index >= 0 && Styles[index].progress;

        /// <summary>Shows card <paramref name="index"/> (-1 = none). Call only when the room changes.</summary>
        public void Show(int index, string displayName)
        {
            if (index == current) return;
            bool overlap = false;
            if (current >= 0)
            {
                Card old = cards[current];
                Restart(old, PopOut(old));
                overlap = true;
            }
            current = index;
            if (index < 0) return;
            Card c = cards[index];
            if (c.name.text != displayName) c.name.text = displayName;
            // Only a hair of overlap: the new name must be readable as the player steps through the doorway.
            Restart(c, PopIn(c, overlap ? 0.04f : 0f));
        }

        public void SetProgress(int index, int filled, int total, bool done, float progress)
        {
            if (index < 0 || !Styles[index].progress) return;
            Card c = cards[index];
            c.count.text = done ? "<color=#2E9E44>ALL DONE!</color>" : $"{filled} <size=19>/ {total}</size>";
            Color b = done ? ComicTheme.Green : c.style.bar;
            c.bar.SetColor(b, ComicKit.Shade(b, 0.8f));
            c.bar.Set(progress);
        }

        public void SetCaption(int index, string text)
        {
            if (index < 0 || Styles[index].progress) return;
            TextMeshProUGUI t = cards[index].caption;
            if (t.text != text) t.text = text;
        }

        // ---------------------------------------------------------------- animation

        void Restart(Card c, IEnumerator routine)
        {
            if (c.anim != null) host.StopCoroutine(c.anim);
            c.anim = host.StartCoroutine(routine);
        }

        IEnumerator PopIn(Card c, float delay)
        {
            RectTransform t = c.root;
            bool wasVisible = t.gameObject.activeSelf && t.localScale.x > 0.05f;
            t.gameObject.SetActive(true);
            if (!wasVisible)
            {
                t.localScale = Vector3.zero;
                c.group.alpha = 0f;
                if (delay > 0f) yield return UiAnim.Wait(delay);
            }
            float from = wasVisible ? t.localScale.x : 0.3f;
            float a0 = c.group.alpha;
            const float duration = 0.22f;
            for (float e = 0f; e < duration; e += Time.unscaledDeltaTime)
            {
                float k = e / duration;
                t.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, UiAnim.EaseOutBack(k));
                t.localRotation = Quaternion.Euler(0f, 0f, c.style.tilt + (1f - k) * (1f - k) * -7f);
                c.group.alpha = Mathf.Max(a0, Mathf.Clamp01(k * 4f));
                yield return null;
            }
            t.localScale = Vector3.one;
            t.localRotation = Quaternion.Euler(0f, 0f, c.style.tilt);
            c.group.alpha = 1f;
            c.anim = null;
        }

        IEnumerator PopOut(Card c)
        {
            RectTransform t = c.root;
            if (!t.gameObject.activeSelf) { c.anim = null; yield break; }
            const float duration = 0.16f;
            float tilt0 = t.localEulerAngles.z;
            if (tilt0 > 180f) tilt0 -= 360f;
            IEnumerator shrink = UiAnim.PopOutBack(t, c.group, duration);
            for (float e = 0f; shrink.MoveNext(); e += Time.unscaledDeltaTime)
            {
                t.localRotation = Quaternion.Euler(0f, 0f, tilt0 + Mathf.Clamp01(e / duration) * 6f);
                yield return null;
            }
            t.gameObject.SetActive(false);
            t.localScale = Vector3.one;
            t.localRotation = Quaternion.Euler(0f, 0f, c.style.tilt);
            c.anim = null;
        }

        // ---------------------------------------------------------------- construction

        // Sizes on the 1920×1080 HUD (Hud metrics; the old card was 520×122 / 470×100).
        const float ProgressW = 340f, CaptionW = 310f, CaptionH = 74f;

        static Card Build(RectTransform parent, Style s)
        {
            float w = s.progress ? ProgressW : CaptionW, h = s.progress ? Hud.CardHeight : CaptionH;
            var c = new Card { style = s };
            // Pivot in the middle so it pops from its center; top-left corner at the HUD margin.
            c.root = ComicKit.Rect("RoomCard_" + s.roomId, parent, new Vector2(0f, 1f), new Vector2(Hud.Margin + w * 0.5f, -Hud.CardTop - h * 0.5f), new Vector2(w, h));
            c.group = c.root.gameObject.AddComponent<CanvasGroup>();
            c.group.blocksRaycasts = false;
            c.group.interactable = false;

            BuildBackDecor(c.root, s, w, h);

            ComicShape body = ComicKit.StretchShape("Body", c.root, s.fill, 0f, ComicShapeKind.RoundRect, Hud.Line, Hud.Drop);
            body.Corner = 7f;
            body.SetHalftone(s.dots, 10f, 0.02f, 0.38f, new Vector2(1f, -0.8f));
            float tabX = 16f;
            switch (s.outline)
            {
                case Outline.Plate:
                {
                    float cx = 12f / (w * 0.5f), cy = 12f / (h * 0.5f);
                    body.Kind = ComicShapeKind.Polygon;
                    body.SetPolygon(new[]
                    {
                        new Vector2(-1f + cx, 1f), new Vector2(1f - cx, 1f), new Vector2(1f, 1f - cy), new Vector2(1f, -1f + cy),
                        new Vector2(1f - cx, -1f), new Vector2(-1f + cx, -1f), new Vector2(-1f, -1f + cy), new Vector2(-1f, 1f - cy),
                    });
                    tabX = 20f;
                    break;
                }
                case Outline.Slant:
                {
                    float k = 2f * 12f / w;
                    body.Kind = ComicShapeKind.Polygon;
                    body.SetPolygon(new[] { new Vector2(-1f + k, 1f), new Vector2(1f, 1f), new Vector2(1f - k, -1f), new Vector2(-1f, -1f) });
                    tabX = 22f;
                    break;
                }
                case Outline.Soft:
                    body.Corner = 17f;
                    tabX = 20f;
                    break;
                case Outline.Pill:
                    body.Corner = h * 0.5f;
                    tabX = 30f;
                    break;
            }

            BuildFrontDecor(body.rectTransform, s, w, h);
            ComicKit.Tab(body.rectTransform, s.tab, s.tabFill, s.tabText, tabX, Hud.TabFont, Hud.TabHeight);

            bool light = s.text.grayscale > 0.6f;
            if (s.progress)
            {
                c.name = ComicKit.Text("Name", body.transform, new Vector2(0f, 1f), new Vector2(18f, -15f), new Vector2(w - 150f, 30f), Hud.CardFont,
                                       TextAlignmentOptions.Left, s.text, pivot: new Vector2(0f, 1f));
                c.count = ComicKit.Text("Count", body.transform, new Vector2(1f, 1f), new Vector2(-20f, -15f), new Vector2(120f, 30f), Hud.CardFont,
                                        TextAlignmentOptions.Right, s.text, pivot: new Vector2(1f, 1f));
                c.bar = ComicKit.Bar("Bar", body.transform, new Vector2(0.5f, 0f), new Vector2(s.outline == Outline.Slant ? -3f : 0f, 13f),
                                     new Vector2(w - 38f, Hud.BarHeight), s.bar, new Vector2(0.5f, 0f), Hud.Line, Hud.DropThin);
            }
            else
            {
                float left = s.outline == Outline.Pill ? 28f : 19f;
                c.name = ComicKit.Text("Name", body.transform, new Vector2(0f, 1f), new Vector2(left, -14f), new Vector2(w - left - 56f, 32f), Hud.CardFont + 3f,
                                       TextAlignmentOptions.Left, s.text, pivot: new Vector2(0f, 1f));
                c.caption = ComicKit.Text("Caption", body.transform, new Vector2(0f, 1f), new Vector2(left + 1f, -45f), new Vector2(w - left - 56f, 24f), 20f,
                                          TextAlignmentOptions.Left, s.roomId == "reception" ? ReceptionCaption : ComicTheme.YellowLight, pivot: new Vector2(0f, 1f));
                c.caption.textWrappingMode = TextWrappingModes.NoWrap;
                c.caption.text = s.roomId == "reception" ? ReceptionLine : "";
                if (s.roomId != "reception") c.caption.fontSharedMaterial = ComicTheme.StickerMaterial;
            }
            c.name.textWrappingMode = TextWrappingModes.NoWrap;
            c.name.overflowMode = TextOverflowModes.Ellipsis;
            if (light) c.name.fontSharedMaterial = ComicTheme.StickerMaterial;
            if (light && c.count) c.count.fontSharedMaterial = ComicTheme.StickerMaterial;

            BuildBadge(c.root, s, w, h);

            c.root.localRotation = Quaternion.Euler(0f, 0f, s.tilt);
            c.root.gameObject.SetActive(false);
            return c;
        }

        /// <summary>Pieces behind the card body (the hall's shout-burst, the training hall's hazard tape).</summary>
        static void BuildBackDecor(RectTransform root, Style s, float w, float h)
        {
            if (s.roomId == "hall")
            {
                ComicShape burst = ComicKit.Shape("Burst", root, new Vector2(0.5f, 0.5f), new Vector2(Hud.S(6f), 0f), new Vector2(w + Hud.S(54f), h + Hud.S(64f)),
                                                  ComicTheme.Yellow, ComicShapeKind.Burst, Hud.Line, Hud.Drop);
                burst.SetBurst(30, 0.86f, 5, 0.1f);
                burst.SetHalftone(ComicTheme.YellowDot, 8f, 0.04f, 0.4f, new Vector2(1f, -1f));
            }
            else if (s.motif == Motif.Dumbbell)
            {
                // Black-and-yellow tape peeking out under the bottom-right of the card.
                float tw = w * 0.62f, th = Hud.S(28f);
                ComicShape tape = ComicKit.Shape("Tape", root, new Vector2(1f, 0f), new Vector2(-tw * 0.5f + 4f, -4f), new Vector2(tw, th),
                                                 ComicTheme.Yellow, ComicShapeKind.RoundRect, Hud.LineThin, Hud.DropThin);
                tape.Corner = 2f;
                tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3f);
                float inner = th - 2f * Hud.LineThin;
                Vector2[] stripe = { new(-0.1f, 1f), new(1f, 1f), new(0.1f, -1f), new(-1f, -1f) };
                for (float x = Hud.S(16f); x < tw - Hud.S(16f); x += Hud.S(30f))
                {
                    ComicShape st = ComicKit.Shape("Stripe", tape.transform, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(Hud.S(22f), inner),
                                                   ComicTheme.Ink, ComicShapeKind.Polygon, 0f, Vector2.zero);
                    st.SetPolygon(stripe);
                }
            }
        }

        /// <summary>Small motif pieces drawn on the body (rivets on the armor plate, hex cells in the lab).</summary>
        static void BuildFrontDecor(RectTransform body, Style s, float w, float h)
        {
            if (s.motif == Motif.Shield)
            {
                float e = 9f; // rivets sit in the plate's cut corners
                Vector2[] at = { new(e, -e), new(w - e, -e), new(e, -h + e), new(w - e, -h + e) };
                foreach (Vector2 p in at)
                {
                    ComicShape rivet = ComicKit.Shape("Rivet", body, new Vector2(0f, 1f), p, new Vector2(8f, 8f), C(0.93f, 0.95f, 0.97f),
                                                      ComicShapeKind.Ellipse, 2f, new Vector2(1f, -1f));
                    rivet.raycastTarget = false;
                }
            }
            else if (s.motif == Motif.Flask)
            {
                Vector2[] cells = { new(w - 112f, 3f), new(w - 96f, 11f), new(w - 80f, 3f) };
                for (int i = 0; i < cells.Length; i++)
                {
                    ComicShape hex = ComicKit.Shape("Cell", body, new Vector2(0f, 1f), cells[i], new Vector2(16f, 16f),
                                                    i == 1 ? s.badge : s.bar, ComicShapeKind.Polygon, 2f, Hud.DropThin * 0.7f);
                    hex.SetPolygon(Hexagon);
                }
            }
        }

        static readonly Vector2[] Hexagon = MakeHexagon();

        static Vector2[] MakeHexagon()
        {
            var p = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = (90f + 60f * i) * Mathf.Deg2Rad;
                p[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return p;
        }

        /// <summary>
        /// The room's emblem, hanging over the card's right edge. It is a small drawing of many parts, so it is
        /// drawn at its original 84-unit size and shrunk with <see cref="Hud.Scale"/> as one piece (vector shapes:
        /// stays sharp; its outlines thin out with it, which suits an emblem).
        /// </summary>
        static void BuildBadge(RectTransform root, Style s, float w, float h)
        {
            RectTransform badge = ComicKit.Rect("Badge", root, new Vector2(1f, 0.5f), new Vector2(Hud.S(18f), 1f), new Vector2(84f, 84f));
            badge.localScale = Vector3.one * Hud.Scale;
            Vector2 mid = new(0.5f, 0.5f);
            ComicShape S(string n, Vector2 pos, Vector2 size, Color fill, ComicShapeKind kind, float line = ComicTheme.LineSmall, Vector2? drop = null) =>
                ComicKit.Shape(n, badge, mid, pos, size, fill, kind, line, drop ?? ComicTheme.DropSmall);

            switch (s.motif)
            {
                case Motif.Shield:
                {
                    Vector2[] shield =
                    {
                        new(-0.92f, 0.95f), new(0.92f, 0.95f), new(0.92f, 0.12f), new(0.62f, -0.5f),
                        new(0f, -0.98f), new(-0.62f, -0.5f), new(-0.92f, 0.12f),
                    };
                    ComicShape outer = S("Shield", Vector2.zero, new Vector2(70f, 82f), s.badge, ComicShapeKind.Polygon, ComicTheme.Line, ComicTheme.Drop);
                    outer.SetPolygon(shield, new Vector2(0f, 0.2f));
                    outer.SetHalftone(ComicTheme.RedDot, 9f, 0.04f, 0.4f, new Vector2(1f, -1f));
                    ComicShape inner = S("Plate", new Vector2(0f, 4f), new Vector2(36f, 44f), s.fill, ComicShapeKind.Polygon, 3f, Vector2.zero);
                    inner.SetPolygon(shield, new Vector2(0f, 0.2f));
                    break;
                }
                case Motif.Dumbbell:
                {
                    ComicShape burst = S("Burst", Vector2.zero, new Vector2(90f, 90f), s.badge, ComicShapeKind.Burst, ComicTheme.LineSmall, ComicTheme.Drop);
                    burst.SetBurst(12, 0.66f, 9, 0.12f);
                    S("Handle", Vector2.zero, new Vector2(46f, 9f), ComicTheme.Grey, ComicShapeKind.RoundRect, 2.5f, Vector2.zero).Corner = 3f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        S("Plate", new Vector2(side * 15f, 0f), new Vector2(13f, 40f), ComicTheme.Ink, ComicShapeKind.RoundRect, 2.5f, Vector2.zero).Corner = 4f;
                        S("Cap", new Vector2(side * 25f, 0f), new Vector2(9f, 26f), C(0.3f, 0.3f, 0.34f), ComicShapeKind.RoundRect, 2.5f, Vector2.zero).Corner = 3f;
                    }
                    break;
                }
                case Motif.Flask:
                {
                    ComicShape hex = S("Hex", Vector2.zero, new Vector2(84f, 84f), s.badge, ComicShapeKind.Polygon, ComicTheme.Line, ComicTheme.Drop);
                    hex.SetPolygon(Hexagon);
                    hex.SetHalftone(ComicKit.Shade(s.badge, 0.8f), 9f, 0.04f, 0.4f, new Vector2(1f, -1f));
                    S("Neck", new Vector2(0f, 12f), new Vector2(16f, 26f), ComicTheme.White, ComicShapeKind.RoundRect, 3f, Vector2.zero).Corner = 3f;
                    S("Bulb", new Vector2(0f, -8f), new Vector2(40f, 34f), C(0.55f, 0.93f, 1f), ComicShapeKind.Ellipse, 3f, Vector2.zero);
                    S("Lip", new Vector2(0f, 25f), new Vector2(24f, 8f), ComicTheme.White, ComicShapeKind.RoundRect, 2.5f, Vector2.zero).Corner = 2f;
                    S("Bubble", new Vector2(-6f, -6f), new Vector2(9f, 9f), ComicTheme.White, ComicShapeKind.Ellipse, 2f, Vector2.zero);
                    S("Bubble", new Vector2(7f, -13f), new Vector2(6f, 6f), ComicTheme.White, ComicShapeKind.Ellipse, 2f, Vector2.zero);
                    break;
                }
                case Motif.Team:
                {
                    // The team emblem: a hexagon with an upward chevron.
                    ComicShape hex = S("Hex", Vector2.zero, new Vector2(80f, 80f), s.badge, ComicShapeKind.Polygon, ComicTheme.Line, ComicTheme.Drop);
                    hex.SetPolygon(Hexagon);
                    hex.SetHalftone(ComicTheme.YellowDot, 9f, 0.04f, 0.4f, new Vector2(1f, -1f));
                    ComicShape chevron = S("Chevron", new Vector2(0f, 2f), new Vector2(46f, 40f), ComicTheme.Ink, ComicShapeKind.Polygon, 0f, Vector2.zero);
                    chevron.SetPolygon(new[]
                    {
                        new Vector2(-0.8f, -0.5f), new Vector2(0f, 0.3f), new Vector2(0.8f, -0.5f),
                        new Vector2(0.8f, -0.05f), new Vector2(0f, 0.75f), new Vector2(-0.8f, -0.05f),
                    }, new Vector2(0f, 0.5f));
                    break;
                }
                case Motif.Dome:
                {
                    ComicShape disc = S("Disc", Vector2.zero, new Vector2(82f, 82f), s.badge, ComicShapeKind.Ellipse, ComicTheme.Line, ComicTheme.Drop);
                    disc.SetHalftone(ComicTheme.RedDot, 9f, 0.04f, 0.4f, new Vector2(1f, -1f));
                    var dome = new Vector2[13];
                    for (int i = 0; i <= 12; i++)
                    {
                        float a = i / 12f * Mathf.PI;
                        dome[i] = new Vector2(Mathf.Cos(a), -1f + 2f * Mathf.Sin(a));
                    }
                    // The hall's glass dome: glass cap with ribs on a stone ring.
                    ComicShape cap = S("Dome", new Vector2(0f, 5f), new Vector2(48f, 28f), ComicTheme.BlueLight, ComicShapeKind.Polygon, 3f, Vector2.zero);
                    cap.SetPolygon(dome, new Vector2(0f, -0.4f));
                    for (int i = -1; i <= 1; i++)
                    {
                        ComicShape rib = S("Rib", new Vector2(i * 9f, i == 0 ? 6f : 3f), new Vector2(3f, i == 0 ? 22f : 16f), ComicTheme.Ink, ComicShapeKind.RoundRect, 0f, Vector2.zero);
                        rib.Corner = 1f;
                        rib.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -i * 24f);
                    }
                    S("Ring", new Vector2(0f, -13f), new Vector2(56f, 12f), ComicTheme.Paper, ComicShapeKind.RoundRect, 3f, Vector2.zero).Corner = 2f;
                    break;
                }
            }
        }
    }
}
