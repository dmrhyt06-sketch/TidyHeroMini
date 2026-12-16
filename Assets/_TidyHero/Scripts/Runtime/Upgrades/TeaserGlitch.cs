using System.Collections.Generic;
using System.Text;
using TidyHero.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// Locked teaser cards in the upgrade shop (owner: "make the locked powers' names and texts look broken, pixel-glitched,
    /// so the player gets curious; the icons too, without breaking them much"). A "classified signal" look in the comic style:
    /// <list type="bullet">
    /// <item>Name, tagline and level lines show scrambled copies of their text: some letters swapped for symbols / block glyphs
    /// (only glyphs the font really has), short ink-plum redaction bars (TMP &lt;mark&gt;), a few cyan / magenta letters, a
    /// letter nudged off the line. Every variant is built ONCE when the card is built; at runtime the component only swaps
    /// prebuilt strings at a calm rate (a line changes every 0.9-2.6 s; no per-frame strings or layout).</item>
    /// <item>Glitch hits every 1.8-4.2 s for ~0.1 s: the name and tagline jump to a heavier variant, the name gets a cyan /
    /// magenta RGB split (two ghost copies behind it) and a few px of sideways jitter, the icon's slices shift and it drops to a
    /// coarse pixel grid (<c>Resources/Shaders/UIGlitch.shader</c>, shader floats only). No brightness flashes (no strobe).</item>
    /// <item>Recommended and done: the real NAME resolves for 0.7 s every 6-10 s (between two hits), so a patient player can read
    /// what is coming (wishlist hook) while the card still reads "classified"; the tagline only ever comes back ~85 % whole,
    /// the level lines ~70 %.</item>
    /// </list>
    /// Untouched (must stay readable): the red FULL GAME / COMING SOON ribbon, the padlocks, the button and the
    /// "Available in the full game!" note; the card stays selectable. Unscaled time; paused while the card is on another page
    /// or the shop is closed (the window is inactive then).
    /// </summary>
    public class TeaserGlitch : MonoBehaviour
    {
        // ---- test hooks
        public static int Hits, Reveals, TextSets;
        /// <summary>Test hook (screenshots): when &gt; 0, every timer runs this much faster.</summary>
        public static float SpeedForTest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Hits = Reveals = TextSets = 0; SpeedForTest = 0f; pools = null; }

        /// <summary>Set by the shop: only the cards of the page in view animate.</summary>
        public bool OnPage { get; set; } = true;

        sealed class Line
        {
            public TMP_Text Text;
            public string Truth, Near;
            public string[] Calm, Heavy;
            public string Shown;
            public float Next;       // next calm change
            public float NearUntil;  // showing the near-truth until
            public float NearNext;   // next near-truth
        }

        Line nameLine, tagLine;
        readonly List<Line> rows = new();
        RectTransform nameRt;
        Vector2 nameHome;
        CanvasGroup ghosts;
        TMP_Text ghostA, ghostB;
        Material iconMat;
        System.Random rng;
        float nextHit, hitEnd = -1f, revealNext, revealEnd = -1f, clock;
        bool revealPending, iconHit;

        static readonly int GlitchId = Shader.PropertyToID("_Glitch"), SeedId = Shader.PropertyToID("_Seed");

        // Ink-plum redaction bar and the two "signal" tints (muted cyan / magenta, readable on the white card).
        const string BarHex = "#3A3346", Cyan = "#2E9FB0", Magenta = "#B23F7C";
        // No backslash: TMP reads "\n" / "\t" in a string as control characters (a scrambled "\" + "n" broke a line).
        const string Candidates = "█▓▒░▚▞■▪#%&@$*?!/=+~^";

        public static TeaserGlitch Attach(GameObject card, int seed)
        {
            var g = card.AddComponent<TeaserGlitch>();
            g.rng = new System.Random(seed);
            g.nextHit = 1f + (float)g.rng.NextDouble() * 2f;
            g.revealNext = 4f + (float)g.rng.NextDouble() * 4f;
            return g;
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---------------- setup (once, when the card is built) ----------------

        /// <summary>The card's name (Bangers title): scrambled, resolves now and then; RGB ghosts for the hits.</summary>
        public void SetName(TextMeshProUGUI text, string truth)
        {
            nameLine = Build(text, truth, new[] { 0.5f, 0.55f, 0.45f, 0.6f }, new[] { 0.15f, 0.22f }, 1f);
            FitOneLine(text, nameLine);
            nameRt = text.rectTransform;
            nameHome = nameRt.anchoredPosition;

            // Two flat copies behind the name (cyan left, magenta right), only seen during a hit.
            var holder = new GameObject("GlitchGhosts", typeof(RectTransform));
            var hr = (RectTransform)holder.transform;
            hr.SetParent(nameRt.parent, false);
            hr.SetSiblingIndex(nameRt.GetSiblingIndex());
            hr.anchorMin = nameRt.anchorMin; hr.anchorMax = nameRt.anchorMax; hr.pivot = nameRt.pivot;
            hr.sizeDelta = nameRt.sizeDelta; hr.anchoredPosition = nameRt.anchoredPosition;
            ghosts = holder.AddComponent<CanvasGroup>();
            ghosts.alpha = 0f;
            ghosts.blocksRaycasts = false;
            ghosts.interactable = false;
            ghostA = Ghost(hr, text, new Color(0.18f, 0.66f, 0.74f, 0.75f), new Vector2(-5f, 1.5f));
            ghostB = Ghost(hr, text, new Color(0.74f, 0.25f, 0.5f, 0.75f), new Vector2(5f, -1.5f));
            Show(nameLine, nameLine.Calm[0]);
        }

        public void SetTagline(TextMeshProUGUI text, string truth)
        {
            tagLine = Build(text, truth, new[] { 0.55f, 0.5f, 0.6f, 0.52f }, new[] { 0.22f, 0.3f }, 0.85f);
            FitOneLine(text, tagLine);
            tagLine.NearNext = Rand(7f, 12f);
            Show(tagLine, tagLine.Calm[0]);
        }

        public void AddRow(TextMeshProUGUI text, string truth)
        {
            Line l = Build(text, truth, new[] { 0.4f, 0.35f, 0.45f }, new[] { 0.2f }, 0.7f);
            // one line, one size for every variant (wrapped, a wider variant left a lone letter on a second line)
            text.textWrappingMode = TextWrappingModes.NoWrap;
            FitOneLine(text, l);
            l.Next = Rand(0.8f, 3f);
            l.NearNext = Rand(6f, 16f);
            rows.Add(l);
            Show(l, l.Calm[0]);
        }

        /// <summary>The icon art (RawImages under <paramref name="icon"/>) goes through the UIGlitch shader.</summary>
        public void SetIcon(RectTransform icon)
        {
            Shader sh = Resources.Load<Shader>("Shaders/UIGlitch");
            if (!sh) { Debug.LogWarning("[TidyHero] TeaserGlitch: Shaders/UIGlitch not found, icon stays plain."); return; }
            iconMat = new Material(sh) { name = "Teaser Icon Glitch", hideFlags = HideFlags.DontSave };
            iconMat.SetFloat(SeedId, Rand(0f, 100f));
            foreach (RawImage image in icon.GetComponentsInChildren<RawImage>(true)) image.material = iconMat;
        }

        static TMP_Text Ghost(RectTransform parent, TextMeshProUGUI src, Color color, Vector2 offset)
        {
            var go = new GameObject("Ghost", typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            r.pivot = src.rectTransform.pivot;
            r.anchoredPosition = offset;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = src.font;
            t.fontSize = src.fontSize;
            t.enableAutoSizing = false;
            t.alignment = src.alignment;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.margin = Vector4.zero;
            t.richText = true;
            t.parseCtrlCharacters = false;
            t.raycastTarget = false;
            t.color = color;
            t.fontSharedMaterial = src.font.material; // flat colour, no outline / shadow
            return t;
        }

        /// <summary>Auto-sizing would jump between variants: one size that fits the truth and every variant.</summary>
        static void FitOneLine(TextMeshProUGUI t, Line l)
        {
            float max = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
            float min = t.enableAutoSizing ? t.fontSizeMin : t.fontSize * 0.8f;
            t.enableAutoSizing = false;
            t.fontSize = max;
            float width = t.rectTransform.rect.width > 1f ? t.rectTransform.rect.width : t.rectTransform.sizeDelta.x;
            float widest = Width(t, l.Truth);
            if (l.Near != null) widest = Mathf.Max(widest, Width(t, l.Near));
            foreach (string s in l.Calm) widest = Mathf.Max(widest, Width(t, s));
            foreach (string s in l.Heavy) widest = Mathf.Max(widest, Width(t, s));
            if (widest > width && widest > 0f) t.fontSize = Mathf.Max(min, Mathf.Floor(max * width / widest));
        }

        static float Width(TMP_Text t, string s) => t.GetPreferredValues(s, 99999f, 0f).x;

        Line Build(TMP_Text text, string truth, float[] calmKeep, float[] heavyKeep, float nearKeep)
        {
            char[] pool = Pool(text.font);
            bool caps = truth.ToUpperInvariant() == truth;
            text.parseCtrlCharacters = false; // belt and braces for the same reason
            var l = new Line { Text = text, Truth = truth, Calm = new string[calmKeep.Length], Heavy = new string[heavyKeep.Length] };
            for (int i = 0; i < calmKeep.Length; i++) l.Calm[i] = Scramble(truth, calmKeep[i], pool, caps, true);
            for (int i = 0; i < heavyKeep.Length; i++) l.Heavy[i] = Scramble(truth, heavyKeep[i], pool, caps, true);
            l.Near = nearKeep < 1f ? Scramble(truth, nearKeep, pool, caps, false) : truth;
            l.Next = Rand(0.9f, 2.6f);
            return l;
        }

        // Glyph pool per font: block / symbol glyphs the font (or its fallbacks) really has, so nothing turns into a box.
        static Dictionary<TMP_FontAsset, char[]> pools;

        static char[] Pool(TMP_FontAsset font)
        {
            pools ??= new Dictionary<TMP_FontAsset, char[]>();
            if (font && pools.TryGetValue(font, out char[] p)) return p;
            var list = new List<char>();
            foreach (char c in Candidates)
            {
                bool has = font && font.HasCharacter(c, true, true);
                if (!has && TMP_Settings.fallbackFontAssets != null)
                    foreach (TMP_FontAsset f in TMP_Settings.fallbackFontAssets)
                        if (f && f.HasCharacter(c, true, true)) { has = true; break; }
                if (has) list.Add(c);
            }
            if (list.Count == 0) list.AddRange("#%&*?!");
            p = list.ToArray();
            if (font) pools[font] = p;
            return p;
        }

        const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ0123456789";

        /// <summary>One corrupted copy: per letter keep it (share <paramref name="keep"/>), swap it for a symbol / block glyph or
        /// a random letter, or start a 2-4 letter redaction bar; a few kept letters in the signal tints or nudged off the line.</summary>
        string Scramble(string truth, float keep, char[] pool, bool caps, bool bars)
        {
            var sb = new StringBuilder(truth.Length * 6);
            bool nudged = false;
            for (int i = 0; i < truth.Length; i++)
            {
                char c = truth[i];
                if (char.IsWhiteSpace(c)) { sb.Append(c); continue; }
                if (c == '<')
                {
                    // the truth's own rich-text tags (<b>…</b> in the level lines) stay as they are
                    int close = truth.IndexOf('>', i);
                    if (close > i) { sb.Append(truth, i, close - i + 1); i = close; continue; }
                }
                double x = rng.NextDouble();
                if (x < keep)
                {
                    double y = rng.NextDouble();
                    if (y < 0.07) sb.Append("<color=").Append(rng.NextDouble() < 0.5 ? Cyan : Magenta).Append('>').Append(Safe(c)).Append("</color>");
                    else if (!nudged && y < 0.12) { sb.Append("<voffset=0.09em>").Append(Safe(c)).Append("</voffset>"); nudged = true; }
                    else sb.Append(Safe(c));
                    continue;
                }
                double z = rng.NextDouble();
                if (bars && z < 0.22)
                {
                    // A redaction bar over this and the next few letters (stops at a space).
                    int n = 2 + rng.Next(3);
                    sb.Append("<mark=").Append(BarHex).Append("FF><color=").Append(BarHex).Append('>');
                    int k = 0;
                    for (; k < n && i + k < truth.Length && !char.IsWhiteSpace(truth[i + k]) && truth[i + k] != '<'; k++)
                        sb.Append(Safe(pool[rng.Next(pool.Length)]));
                    sb.Append("</color></mark>");
                    i += Mathf.Max(0, k - 1);
                    continue;
                }
                if (z < 0.62) { sb.Append(Safe(pool[rng.Next(pool.Length)])); continue; }
                char r = Letters[rng.Next(Letters.Length)];
                if (!caps && char.IsLower(c) && char.IsLetter(r)) r = char.ToLowerInvariant(r);
                if (rng.NextDouble() < 0.3) sb.Append("<color=").Append(rng.NextDouble() < 0.5 ? Cyan : Magenta).Append('>').Append(r).Append("</color>");
                else sb.Append(r);
            }
            return sb.ToString();
        }

        static string Safe(char c) => c == '<' ? "<noparse><</noparse>" : c.ToString();

        // ---------------- runtime ----------------

        void Show(Line l, string s)
        {
            if (l == null || ReferenceEquals(l.Shown, s)) return;
            l.Shown = s;
            l.Text.SetText(s);
            TextSets++;
        }

        string RandomCalm(Line l)
        {
            if (l.Calm.Length == 1) return l.Calm[0];
            string s;
            do s = l.Calm[rng.Next(l.Calm.Length)]; while (ReferenceEquals(s, l.Shown));
            return s;
        }

        void Update()
        {
            if (!OnPage || nameLine == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f) * (SpeedForTest > 0f ? SpeedForTest : 1f);
            clock += dt;

            // Hit start / end.
            if (hitEnd < 0f && clock >= nextHit) BeginHit(Rand(0.08f, 0.14f));
            else if (hitEnd >= 0f && clock >= hitEnd) EndHit();

            if (hitEnd >= 0f) return; // the hit owns the name and tagline for its few frames

            // The real name: scheduled reveal (opened by a hit), held 0.7 s, closed by the next hit.
            if (revealEnd < 0f && !revealPending && clock >= revealNext) { revealPending = true; nextHit = clock; }
            if (revealEnd >= 0f && clock >= revealEnd) { revealEnd = -1f; revealNext = clock + Rand(6f, 10f); nextHit = clock; }

            if (revealEnd < 0f && clock >= nameLine.Next) { Show(nameLine, RandomCalm(nameLine)); nameLine.Next = clock + Rand(1.2f, 2.6f); }
            Tick(tagLine, 0.9f);
            foreach (Line r in rows) Tick(r, 0.7f);
        }

        void Tick(Line l, float nearHold)
        {
            if (l == null) return;
            if (l.NearUntil > 0f)
            {
                if (clock < l.NearUntil) return;
                l.NearUntil = 0f;
                Show(l, RandomCalm(l));
                l.Next = clock + Rand(1f, 2.6f);
                return;
            }
            if (clock >= l.NearNext)
            {
                Show(l, l.Near);
                l.NearUntil = clock + nearHold;
                l.NearNext = clock + Rand(9f, 16f);
                return;
            }
            if (clock >= l.Next) { Show(l, RandomCalm(l)); l.Next = clock + Rand(1.2f, 2.8f); }
        }

        void BeginHit(float seconds)
        {
            Hits++;
            hitEnd = clock + seconds;
            string heavy = nameLine.Heavy[rng.Next(nameLine.Heavy.Length)];
            Show(nameLine, heavy);
            ghostA.SetText(heavy);
            ghostB.SetText(heavy);
            ghosts.alpha = 1f;
            nameRt.anchoredPosition = nameHome + new Vector2(Rand(-5f, 5f), 0f);
            if (tagLine != null && tagLine.NearUntil <= 0f && rng.NextDouble() < 0.6) Show(tagLine, tagLine.Heavy[rng.Next(tagLine.Heavy.Length)]);
            iconHit = iconMat && (revealPending || rng.NextDouble() < 0.75);
            if (iconHit)
            {
                iconMat.SetFloat(SeedId, Rand(0f, 100f));
                iconMat.SetFloat(GlitchId, 1f);
            }
        }

        void EndHit()
        {
            hitEnd = -1f;
            nextHit = clock + Rand(1.8f, 4.2f);
            ghosts.alpha = 0f;
            nameRt.anchoredPosition = nameHome;
            if (iconHit) iconMat.SetFloat(GlitchId, 0f);
            iconHit = false;
            if (revealPending)
            {
                revealPending = false;
                revealEnd = clock + 0.7f;
                Reveals++;
                Show(nameLine, nameLine.Truth);
                nextHit = Mathf.Max(nextHit, revealEnd + 0.05f);
            }
            else
            {
                Show(nameLine, RandomCalm(nameLine));
                nameLine.Next = clock + Rand(1.2f, 2.6f);
            }
            if (tagLine != null && tagLine.NearUntil <= 0f) Show(tagLine, RandomCalm(tagLine));
        }

        /// <summary>Test hook (screenshots): a glitch hit now (the icon too), lasting <paramref name="seconds"/>.</summary>
        public void ForceHit(float seconds = 0.12f)
        {
            if (hitEnd >= 0f) EndHit();
            BeginHit(seconds);
            if (iconMat && !iconHit) { iconHit = true; iconMat.SetFloat(GlitchId, 1f); }
        }

        /// <summary>Test hook: the real name shows after the next (immediate) hit.</summary>
        public void ForceReveal()
        {
            revealPending = true;
            nextHit = clock;
        }

        void OnDisable()
        {
            // the window closed mid-hit: leave the card calm
            if (hitEnd >= 0f && nameLine != null)
            {
                hitEnd = -1f;
                nextHit = clock + Rand(0.8f, 2f);
                ghosts.alpha = 0f;
                nameRt.anchoredPosition = nameHome;
                if (iconMat) iconMat.SetFloat(GlitchId, 0f);
                iconHit = false;
            }
        }

        void OnDestroy()
        {
            if (iconMat) Destroy(iconMat);
        }
    }
}
