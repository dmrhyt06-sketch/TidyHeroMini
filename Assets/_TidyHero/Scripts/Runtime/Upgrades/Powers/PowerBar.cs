using TidyHero.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// HUD power bar (bottom center): one comic badge per bought hero power with its icon, key and a cooldown
    /// sweep (Super Vision's X-ray drains as a pale pie while it is on); hidden outside gameplay. Built once;
    /// levels only toggle and re-space the badges, and the per-frame work is a fill amount and a few scales
    /// (no strings, no layout).
    /// </summary>
    public sealed class PowerBar
    {
        // Low and compact: the carry prompt (HudController, bottom center while holding) sits right above it.
        const float Size = 100f * Hud.Scale;     // badge diameter (64 px at 1080p)
        const float Gap = 30f * Hud.Scale;
        const float Bottom = 16f;
        const float KeyH = 24f, KeyLift = 10f;   // key tab overlapping the badge's bottom edge

        sealed class Badge
        {
            public RectTransform Root, Body;
            public ComicShape Ring, Key;
            public TextMeshProUGUI KeyText;
            public string Fallback;
            public Image Sweep;
            public CanvasGroup Group;
            public bool Shown, WasReady = true, ShowingActive;
            public float DenyAt = -10f, ReadyAt = -10f;
        }

        readonly HeroPowers powers;
        readonly RectTransform root;
        readonly CanvasGroup group;
        readonly Badge[] badges = new Badge[Ids.Length];
        bool visible = true;

        // Same order as PowerKind.
        static readonly UpgradeId[] Ids = { UpgradeId.VineLasso, UpgradeId.Lightning, UpgradeId.Vision };
        static readonly Color SweepCooldown = new(ComicTheme.Ink.r, ComicTheme.Ink.g, ComicTheme.Ink.b, 0.6f);
        static readonly Color SweepActive = new(1f, 1f, 1f, 0.55f); // an active effect drains as a pale pie

        public PowerBar(HeroPowers powers)
        {
            this.powers = powers;
            RectTransform canvas = UiKit.Canvas("Powers Canvas", powers.transform, 11);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            root = ComicKit.Rect("PowerBar", canvas, new Vector2(0.5f, 0f), new Vector2(0f, Bottom), new Vector2(600f, Size + 30f), new Vector2(0.5f, 0f));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            for (int i = 0; i < badges.Length; i++) badges[i] = Build(UpgradeCatalog.Get(Ids[i]));
        }

        Badge Build(UpgradeDef def)
        {
            var b = new Badge();
            b.Root = ComicKit.Rect(def.Id.ToString(), root, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Size, Size + KeyLift), new Vector2(0.5f, 0f));
            b.Group = b.Root.gameObject.AddComponent<CanvasGroup>();
            b.Body = ComicKit.Rect("Body", b.Root, new Vector2(0.5f, 1f), new Vector2(0f, -Size * 0.5f), new Vector2(Size, Size));

            // Hero-colored ring with halftone, white face, the shop icon shrunk onto it.
            b.Ring = ComicKit.Shape("Ring", b.Body, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Size, Size), def.Color, ComicShapeKind.Ellipse,
                                    Hud.Line, Hud.Drop);
            b.Ring.SetHalftone(ComicKit.Shade(def.Color), 7f, 0.04f, 0.4f, new Vector2(1f, -1f));
            float face = Size - 14f;
            ComicKit.Shape("Face", b.Body, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(face, face), ComicTheme.White, ComicShapeKind.Ellipse,
                           Hud.LineThin, Vector2.zero);
            RectTransform icon = ComicKit.Rect("Icon", b.Body, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));
            icon.localScale = Vector3.one * (face / 120f * 0.92f);
            (def.Icon ?? UpgradeIcons.Generic)(icon, def.Color);

            // Cooldown: a dark pie that unwinds clockwise.
            var sweepGo = new GameObject("Cooldown", typeof(RectTransform), typeof(CanvasRenderer));
            var sr = (RectTransform)sweepGo.transform;
            sr.SetParent(b.Body, false);
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f);
            sr.sizeDelta = new Vector2(face, face);
            b.Sweep = sweepGo.AddComponent<Image>();
            b.Sweep.sprite = RuntimeSprites.Circle();
            b.Sweep.type = Image.Type.Filled;
            b.Sweep.fillMethod = Image.FillMethod.Radial360;
            b.Sweep.fillOrigin = (int)Image.Origin360.Top;
            b.Sweep.fillClockwise = false;
            b.Sweep.color = SweepCooldown;
            b.Sweep.raycastTarget = false;
            b.Sweep.fillAmount = 0f;

            // Key tab under the badge: yellow sticker with the key in comic lettering.
            ComicShape key = ComicKit.Shape("Key", b.Root, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(34f, KeyH), ComicTheme.Yellow,
                                            ComicShapeKind.RoundRect, Hud.LineThin, Hud.DropThin, new Vector2(0.5f, 0f));
            key.Corner = 5f;
            TextMeshProUGUI kt = ComicKit.Text("Letter", key.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(34f, KeyH), 21f,
                                               TextAlignmentOptions.Center);
            kt.text = def.Key ?? "?";
            b.Key = key;
            b.KeyText = kt;
            b.Fallback = def.Key ?? "?";
            b.Root.gameObject.SetActive(false);
            return b;
        }

        /// <summary>Shows the bought powers side by side, centered.</summary>
        public void Rebuild()
        {
            int count = 0;
            for (int i = 0; i < badges.Length; i++) if (powers.Level((PowerKind)i) > 0) count++;
            float x = -(count - 1) * (Size + Gap) * 0.5f;
            for (int i = 0; i < badges.Length; i++)
            {
                Badge b = badges[i];
                bool show = powers.Level((PowerKind)i) > 0;
                if (show && !b.Shown) { b.WasReady = true; powers.StartCoroutine(UiAnim.PopIn(b.Root, b.Group, 0.3f, 0.4f)); }
                b.Shown = show;
                b.Root.gameObject.SetActive(show);
                if (!show) continue;
                b.Root.anchoredPosition = new Vector2(x, 0f);
                x += Size + Gap;
            }
        }

        int keysVersion;
        static readonly string[] ActionNames = { "VineLasso", "Lightning", "SuperVision" }; // same order as Ids

        /// <summary>Key stickers follow the device in use and the player's bindings (keyboard letter or pad glyph).</summary>
        void RefreshKeys()
        {
            keysVersion = TidyHero.Player.GameInput.Version;
            var controls = TidyHero.Player.PlayerControls.Active;
            for (int i = 0; i < badges.Length; i++)
            {
                Badge b = badges[i];
                if (!b.KeyText) continue;
                string text = TidyHero.Player.GameInput.Sticker(controls?.Find(ActionNames[i]), b.Fallback);
                if (b.KeyText.text == text) continue;
                b.KeyText.text = text;
                // A long key name ("SPACE") widens the sticker; letters and glyphs keep the small square one.
                float w = Mathf.Max(34f, Mathf.Ceil(b.KeyText.GetPreferredValues(text, 400f, 0f).x) + 14f);
                b.Key.rectTransform.sizeDelta = new Vector2(w, KeyH);
                b.KeyText.rectTransform.sizeDelta = new Vector2(w, KeyH);
            }
        }

        /// <summary>A recharging power was pressed: the badge shakes.</summary>
        public void Deny(PowerKind kind) => badges[(int)kind].DenyAt = Time.unscaledTime;

        public void Tick(bool show)
        {
            if (show != visible)
            {
                visible = show;
                group.alpha = show ? 1f : 0f;
            }
            if (!visible) return;
            if (keysVersion != TidyHero.Player.GameInput.Version) RefreshKeys();
            float now = Time.unscaledTime;

            for (int i = 0; i < badges.Length; i++)
            {
                Badge b = badges[i];
                if (!b.Shown) continue;
                var kind = (PowerKind)i;
                float act = powers.Active01(kind);
                bool activeNow = act > 0f;
                float cd = activeNow ? act : powers.Cooldown01(kind);
                bool ready = powers.IsReady(kind) && !activeNow;
                if (b.ShowingActive != activeNow)
                {
                    b.ShowingActive = activeNow;
                    b.Sweep.color = activeNow ? SweepActive : SweepCooldown;
                }
                if (!Mathf.Approximately(b.Sweep.fillAmount, cd)) b.Sweep.fillAmount = cd;

                // Ready again: a little pop. Not ready: dimmed ring. Active (X-ray on): a gentle throb.
                if (ready && !b.WasReady) b.ReadyAt = now;
                b.WasReady = ready;
                float pop = now - b.ReadyAt;
                float scale = pop < 0.3f ? 1f + 0.22f * Mathf.Sin(pop / 0.3f * Mathf.PI)
                            : activeNow ? 1.06f + 0.04f * Mathf.Sin(now * 6f) : 1f;
                float deny = now - b.DenyAt;
                float shakeX = deny < 0.28f ? Mathf.Sin(deny * 70f) * 6f * (1f - deny / 0.28f) : 0f;
                if (b.Body.localScale.x != scale) b.Body.localScale = new Vector3(scale, scale, 1f);
                if (b.Body.anchoredPosition.x != shakeX) b.Body.anchoredPosition = new Vector2(shakeX, -Size * 0.5f);
                float alpha = ready || activeNow ? 1f : 0.82f;
                if (b.Group.alpha != alpha && pop > 0.3f) b.Group.alpha = alpha;
            }
        }
    }
}
