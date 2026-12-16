using System.Collections;
using System.Collections.Generic;
using TidyHero.Player;
using TidyHero.Tidy;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// The collection album (Tab): every catalog item, with a small 3D thumbnail once it has been
    /// tidied into place at least once, and a dark silhouette until then.
    /// </summary>
    public class CollectionAlbum : MonoBehaviour
    {
        [SerializeField] ItemCatalog catalog;
        [SerializeField] FirstPersonController player;

        const int Cols = 8, Rows = 3, PerPage = Cols * Rows;
        const int ThumbLayer = 31, ThumbSize = 160;
        static readonly string[] Tabs = { "ALL", "HERO GEAR", "EVERYDAY" };
        static readonly Color KnownBg = new(0.84f, 0.93f, 0.99f);
        static readonly Color UnknownBg = new(0.8f, 0.78f, 0.74f);

        public bool IsOpen { get; private set; }
        public event System.Action Closed;

        RectTransform root, window, panel;
        ComicShape hintChip;
        TextMeshProUGUI hintText, countText, percentText, pageText;
        ComicButton[] tabButtons;
        ComicButton prevButton, nextButton;
        readonly List<(RawImage img, TextMeshProUGUI name, TextMeshProUGUI owner, ComicShape card)> cells = new();
        List<TidyItemDefinition> sorted = new(), filtered = new();
        int page, tab, shownHint = -1;
        readonly Dictionary<(string, bool), Texture2D> thumbs = new();
        Camera thumbCam;
        RenderTexture thumbRt;
        Material silhouette;
        Coroutine renderCo, openCo;

        void Awake()
        {
            UiKit.EnsureEventSystem();
            if (catalog)
            {
                sorted = new List<TidyItemDefinition>(catalog.items);
                sorted.RemoveAll(d => !d);
                sorted.Sort((a, b) =>
                {
                    int c = string.CompareOrdinal(a.category, b.category);
                    return c != 0 ? c : string.CompareOrdinal(a.itemId, b.itemId);
                });
            }
            Build();
            window.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!player) return;
            bool playing = player.MovementEnabled;
            bool hint = playing && !IsOpen && player.HasControl;
            if (hintChip.gameObject.activeSelf != hint) hintChip.gameObject.SetActive(hint);
            if (hint)
            {
                int have = CollectionStore.CountIn(catalog);
                if (have != shownHint || hintVersion != GameInput.Version)
                {
                    shownHint = have;
                    hintVersion = GameInput.Version;
                    ComicKit.SetChip(hintChip, hintText, $"{ComicKit.Key("TAB")} COLLECTION  {have}<size=17>/{sorted.Count}</size>");
                }
            }

            if (player.Controls.Album.WasPressedThisFrame() && ((playing && player.HasControl) || IsOpen)) { if (IsOpen) Close(); else Open(); }
            if (!IsOpen) return;
            if (player.Controls.MenuBack.WasPressedThisFrame()) { Close(); return; } // Esc, pad B / START
            if (keysVersion != GameInput.Version) SetKeysText();

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.eKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Turn(1);
                if (kb.qKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Turn(-1);
            }
            // Gamepad: LB / RB or the left stick turn pages, LT / RT switch the tabs (D-pad right is the album key: it closes).
            int pageDir = GameInput.PadPageThisFrame(true, false, true);
            if (pageDir != 0) Turn(pageDir);
            int tabDir = GameInput.PadTriggerThisFrame();
            if (tabDir != 0) SetTab((tab + tabDir + Tabs.Length) % Tabs.Length);
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel < -0.1f) Turn(1); else if (wheel > 0.1f) Turn(-1);
            }
        }

        // ---------------- Open / close / paging ----------------

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (player) player.ExternalUiOpen = true;
            window.gameObject.SetActive(true);
            ComicKit.Focus(null);
            SetTab(tab);
            if (openCo != null) StopCoroutine(openCo);
            openCo = StartCoroutine(UiAnim.PopIn(panel, null, 0.22f, 0.9f));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            window.gameObject.SetActive(false);
            if (renderCo != null) StopCoroutine(renderCo);
            if (player && !RunSession.FinishScreenOpen) player.ExternalUiOpen = false;
            Closed?.Invoke();
        }

        void SetTab(int t)
        {
            tab = t;
            filtered = sorted.FindAll(d => t == 0 || (t == 1) == d.heroGear);
            for (int i = 0; i < tabButtons.Length; i++)
            {
                tabButtons[i].Active = i == t;
                tabButtons[i].BaseFill = i == t ? ComicTheme.Yellow : ComicTheme.White;
                tabButtons[i].Refresh();
            }
            page = 0;
            Refresh();
        }

        void Turn(int dir)
        {
            int pages = Mathf.Max(1, (filtered.Count + PerPage - 1) / PerPage);
            int next = Mathf.Clamp(page + dir, 0, pages - 1);
            if (next == page) return;
            page = next;
            UiSound.Hover();
            Refresh();
        }

        bool thumbsAid;

        void Refresh()
        {
            if (thumbsAid != TidyHero.Player.Comfort.ColorAid)
            {
                // Thumbnails were rendered with the other look: drop them (the visible page re-renders below).
                thumbsAid = TidyHero.Player.Comfort.ColorAid;
                if (renderCo != null) { StopCoroutine(renderCo); renderCo = null; }
                foreach (Texture2D t in thumbs.Values) if (t) Destroy(t);
                thumbs.Clear();
            }
            int have = 0;
            foreach (TidyItemDefinition d in filtered) if (CollectionStore.Has(d.itemId)) have++;
            int pages = Mathf.Max(1, (filtered.Count + PerPage - 1) / PerPage);
            countText.text = $"{have}<size=40> / {filtered.Count}</size>";
            percentText.text = $"{(filtered.Count == 0 ? 0 : have * 100 / filtered.Count)}%";
            pageText.text = $"PAGE {page + 1} / {pages}";
            prevButton.interactable = page > 0;
            nextButton.interactable = page < pages - 1;

            var todo = new List<(int cell, TidyItemDefinition def, bool known)>();
            for (int i = 0; i < PerPage; i++)
            {
                var (img, name, owner, card) = cells[i];
                int index = page * PerPage + i;
                bool exists = index < filtered.Count;
                card.gameObject.SetActive(exists);
                if (!exists) continue;
                TidyItemDefinition def = filtered[index];
                bool known = CollectionStore.Has(def.itemId);
                name.text = known ? def.displayName : "???";
                owner.text = known
                    ? $"<color=#{ColorUtility.ToHtmlStringRGB(Darken(HeroInfo.Color(def.owner)))}>●</color> {def.OwnerName.ToUpperInvariant()} · {def.category}"
                    : def.category;
                card.Fill = known ? ComicTheme.White : ComicTheme.Grey;
                if (thumbs.TryGetValue((def.itemId, known), out Texture2D tex)) { img.texture = tex; img.color = Color.white; }
                else { img.texture = null; img.color = known ? KnownBg : UnknownBg; todo.Add((i, def, known)); }
            }
            if (renderCo != null) StopCoroutine(renderCo);
            if (todo.Count > 0) renderCo = StartCoroutine(RenderThumbs(todo, page));
        }

        static Color Darken(Color c) => Color.Lerp(c, Color.black, 0.15f);

        // ---------------- Thumbnails ----------------

        IEnumerator RenderThumbs(List<(int cell, TidyItemDefinition def, bool known)> todo, int forPage)
        {
            EnsureThumbCamera();
            int perFrame = 0;
            foreach (var (cell, def, known) in todo)
            {
                Texture2D tex = RenderThumb(def, known);
                thumbs[(def.itemId, known)] = tex;
                if (page == forPage && IsOpen) { cells[cell].img.texture = tex; cells[cell].img.color = Color.white; }
                if (++perFrame >= 4) { perFrame = 0; yield return null; }
            }
            renderCo = null;
        }

        void EnsureThumbCamera()
        {
            if (thumbCam) return;
            var go = new GameObject("Album Thumbnail Camera");
            go.transform.SetParent(transform, false);
            thumbCam = go.AddComponent<Camera>();
            thumbCam.enabled = false;
            thumbCam.orthographic = true;
            thumbCam.cullingMask = 1 << ThumbLayer;
            thumbCam.clearFlags = CameraClearFlags.SolidColor;
            thumbCam.backgroundColor = KnownBg;
            thumbCam.nearClipPlane = 0.01f;
            thumbCam.farClipPlane = 10f;
            thumbRt = new RenderTexture(ThumbSize, ThumbSize, 24, RenderTextureFormat.ARGB32);
            thumbRt.antiAliasing = 4;
            thumbCam.targetTexture = thumbRt;
            silhouette = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            silhouette.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.17f));
        }

        Texture2D RenderThumb(TidyItemDefinition def, bool known)
        {
            Vector3 stage = new(0f, 2500f, 0f);
            GameObject vis = ItemFactory.CreateVisual(def, "Thumb", null, known ? null : silhouette);
            if (known) Tidy.GloopCritter.AddVisual(vis, def);   // the Gloop vial shows its critter
            if (known) Tidy.ColorBlindAid.ApplyTo(vis);         // hero patterns while the COLOUR-BLIND AID is on
            foreach (Transform t in vis.GetComponentsInChildren<Transform>()) t.gameObject.layer = ThumbLayer;
            float maxDim = Mathf.Max(def.bounds.size.x, def.bounds.size.y, def.bounds.size.z, 0.01f);
            vis.transform.localScale = Vector3.one / maxDim;
            vis.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            vis.transform.position = stage - vis.transform.rotation * def.bounds.center / maxDim;

            thumbCam.transform.rotation = Quaternion.Euler(28f, 0f, 0f);
            thumbCam.transform.position = stage - thumbCam.transform.forward * 4f;
            thumbCam.orthographicSize = 0.62f;
            thumbCam.backgroundColor = known ? KnownBg : UnknownBg;
            thumbCam.Render();

            var tex = new Texture2D(ThumbSize, ThumbSize, TextureFormat.RGB24, false);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = thumbRt;
            tex.ReadPixels(new Rect(0, 0, ThumbSize, ThumbSize), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            DestroyImmediate(vis); // several thumbnails render per frame: the stage must be empty for the next one
            return tex;
        }

        void OnDestroy()
        {
            foreach (Texture2D t in thumbs.Values) if (t) Destroy(t);
            if (thumbRt) thumbRt.Release();
        }

        // ---------------- Layout ----------------

        void Build()
        {
            root = UiKit.Canvas("Album Canvas", transform, 50); // above the end-of-run screen

            var (chip, chipText) = ComicKit.HudChip("Hint", root, new Vector2(0f, 0f), new Vector2(Hud.Margin, Hud.Margin), new Vector2(0f, 0f));
            hintChip = chip;
            hintText = chipText;

            window = ComicKit.Backdrop("Album", root);
            ComicShape p = ComicKit.Panel("Panel", window, new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(1660f, 950f));
            panel = p.rectTransform;
            ComicKit.Tab(panel, "COLLECTION", ComicTheme.Red, fontSize: 30f);

            // Header: count + percent sticker, filters, close.
            countText = ComicKit.Title("Count", panel, new Vector2(0f, 1f), new Vector2(46f, -92f), new Vector2(420f, 90f), 72f, ComicTheme.Yellow,
                                       TextAlignmentOptions.Left);
            countText.rectTransform.pivot = new Vector2(0f, 0.5f);
            ComicShape sticker = ComicKit.Shape("Percent", panel, new Vector2(0f, 1f), new Vector2(370f, -88f), new Vector2(130f, 110f), ComicTheme.Red,
                                                ComicShapeKind.Burst, ComicTheme.LineSmall, ComicTheme.DropSmall);
            sticker.SetBurst(14, 0.74f, 21, 0.1f);
            sticker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f);
            percentText = ComicKit.Text("Text", sticker.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(110f, 50f), 34f,
                                        TextAlignmentOptions.Center, ComicTheme.White);
            percentText.fontSharedMaterial = ComicTheme.StickerMaterial;

            tabButtons = new ComicButton[Tabs.Length];
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                ComicButton b = ComicKit.Button($"Tab{i}", panel, new Vector2(1f, 1f), new Vector2(-1030f + i * 290f, -88f), new Vector2(260f, 64f), Tabs[i],
                                                () => SetTab(index), ComicTheme.White, 32f, sparks: false, small: true);
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                tabButtons[i] = b;
            }
            ComicButton close = ComicKit.IconButton("Close", panel, new Vector2(1f, 1f), new Vector2(-60f, -88f), new Vector2(64f, 64f), ComicKit.Cross(), Close,
                                                    ComicTheme.Red);
            close.navigation = new Navigation { mode = Navigation.Mode.None };

            // Grid.
            const float cellW = 182f, cellH = 218f, gap = 18f, gridTop = 328f;
            float gridW = Cols * cellW + (Cols - 1) * gap;
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                var pos = new Vector2(-gridW * 0.5f + cellW * 0.5f + c * (cellW + gap), gridTop - cellH * 0.5f - r * (cellH + gap));
                ComicShape card = ComicKit.Shape($"Cell{r}_{c}", panel, new Vector2(0.5f, 0.5f), pos, new Vector2(cellW, cellH), ComicTheme.White,
                                                 ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall);
                card.Corner = 8f;
                RectTransform imgRt = ComicKit.Rect("Thumb", card.transform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(cellW - 32f, cellW - 52f),
                                                    new Vector2(0.5f, 1f));
                var img = imgRt.gameObject.AddComponent<RawImage>();
                img.raycastTarget = false;
                img.uvRect = new Rect(0f, 0.05f, 1f, 0.9f);
                // Text sizes for a Steam Deck read (round 34): name 20 -> 15, owner line 16 -> 12 (only the longest); the thumb gave up 10 px of height.
                TextMeshProUGUI name = ComicKit.Text("Name", card.transform, new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(cellW - 14f, 46f), 20f,
                                                     TextAlignmentOptions.Center, body: true);
                name.lineSpacing = -12f;
                name.overflowMode = TextOverflowModes.Truncate; // Liberation Sans has no ellipsis glyph
                name.enableAutoSizing = true; // long names shrink a little before anything is cut
                name.fontSizeMax = 20f;
                name.fontSizeMin = 15f;
                TextMeshProUGUI owner = ComicKit.Text("Owner", card.transform, new Vector2(0.5f, 0f), new Vector2(0f, 17f), new Vector2(cellW - 4f, 26f), 16f,
                                                      TextAlignmentOptions.Center, ComicTheme.GreyDark, body: true);
                owner.textWrappingMode = TextWrappingModes.NoWrap;
                owner.overflowMode = TextOverflowModes.Truncate;
                // "● EMBER · Blades & Spears" is wider than the card at 13: shrink to fit instead of cutting it off
                owner.enableAutoSizing = true;
                owner.fontSizeMax = 16f; // 16 for most lines; the longest ("● GROVE · Hazmat Canister") needs 12 to fit 178 px
                owner.fontSizeMin = 12f;
                cells.Add((img, name, owner, card));
            }

            // Footer.
            prevButton = ComicKit.IconButton("Prev", panel, new Vector2(0.5f, 0f), new Vector2(-210f, 58f), new Vector2(64f, 64f), ComicKit.ArrowLeft, () => Turn(-1),
                                             iconCenter: new Vector2(0.15f, 0f));
            nextButton = ComicKit.IconButton("Next", panel, new Vector2(0.5f, 0f), new Vector2(210f, 58f), new Vector2(64f, 64f), ComicKit.ArrowRight, () => Turn(1),
                                             iconCenter: new Vector2(-0.15f, 0f));
            pageText = ComicKit.Text("Page", panel, new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(300f, 60f), 36f, TextAlignmentOptions.Center);
            keysText = ComicKit.Text("Keys", panel, new Vector2(1f, 0f), new Vector2(-44f, 58f), new Vector2(560f, 40f), 24f, TextAlignmentOptions.Right, ComicTheme.GreyDark,
                                     pivot: new Vector2(1f, 0.5f));
            SetKeysText();
        }

        TextMeshProUGUI keysText;
        int keysVersion = -1, hintVersion = -1;

        /// <summary>The footer's key hints for the device in use (Q / E here are the album's own page keys, not Lightning / grab).</summary>
        void SetKeysText()
        {
            keysVersion = GameInput.Version;
            if (!keysText) return;
            keysText.text = GameInput.UsingGamepad
                ? $"{GameInput.PadText("LB")}{GameInput.PadText("RB")} TURN PAGE   {GameInput.PadText("LT")}{GameInput.PadText("RT")} TAB   {GameInput.PadText("B")} CLOSE"
                : $"<color={ComicTheme.RedHex}>[Q]</color> <color={ComicTheme.RedHex}>[E]</color> TURN PAGE     {ComicKit.Key("TAB")} CLOSE";
        }
    }
}
