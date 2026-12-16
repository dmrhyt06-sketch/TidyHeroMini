using System.Collections;
using TidyHero.Player;
using TidyHero.Tidy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TidyHero.UI
{
    /// <summary>
    /// The gameplay HUD, built in code with the comic kit: room and floor progress panels, crosshair,
    /// interaction prompt, speech-bubble messages, the big starburst banner and a screen fade.
    /// Texts and layouts only change when their values change (no per-frame string building).
    /// </summary>
    public class HudController : MonoBehaviour
    {
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] FirstPersonController player;
        [SerializeField] TidyProgressTracker tracker;
        [SerializeField] bool startFaded = true;
        [Tooltip("Comic display font (Bangers, SIL OFL): world pop-ups and the whole comic UI.")]
        [SerializeField] Font comicFont;
        [SerializeField] Shader popShader, popTextShader; // always-on-top shaders for the world pop-ups
        [Tooltip("Marker on where the held item belongs. Off: it will be an upgrade the player buys.")]
        [SerializeField] bool showTargetMarker;

        public enum MessageStyle { Speech, Thought, Caption }

        public bool ShowTargetMarker { get => showTargetMarker; set => showTargetMarker = value; }
        public Font ComicFont => comicFont;
        /// <summary>Prompt of something that isn't an item (Freckles); with an item in the hands only his gift sets it. Keep it a cached string.</summary>
        public string ExternalPrompt { get; set; }

        CanvasGroup gameplayGroup;
        Image fade;
        ComicPopFx comic;
        ComicShape escChip;
        TextMeshProUGUI escText;
        Coroutine fadeCo, bannerCo;
        bool gameplayVisible = true;

        // Progress panels
        RoomCards roomCards;
        TextMeshProUGUI totalCount;
        ComicBar totalBar;
        int shownCard = -1;
        int shownRoomFilled = -1, shownTotalFilled = -1, shownTotal = -1;
        bool shownRoomDone;

        // Reticle + prompt
        RectTransform reticle;
        RectTransform crosshair; // dot + hover burst; scaled / hidden by the CROSSHAIR comfort setting
        int crosshairVersion = -1;
        ComicShape dot, hoverBurst;
        ComicShape promptBox;
        TextMeshProUGUI promptText;
        int promptKey = int.MinValue;
        int reticleMode = -1;
        ComicShape carryChip;
        TextMeshProUGUI carryText;
        int shownCarry = -1;
        ComboMeter combo; // Hero Combo: chain meter, ROW! ribbon, TEAM-UP! stage
        // Interaction prompt at Hud.MessageScale (was 28 / 34 px, 92 px under the crosshair).
        const float PromptFont = 23f;
        const int PromptBigFont = 27;
        const float PromptY = -76f;
        // Holding prompt (one line of key hints) at ~78 % (owner: "too big"): Bangers only, so no 22 px floor.
        const float HoldFont = 18f;
        const float HoldPad = 0.75f;

        // Messages
        ComicBubble bubble;
        RectTransform bannerRoot, bannerTilt;
        CanvasGroup bannerGroup;
        ComicShape bannerBurst;
        TextMeshProUGUI bannerTitle, bannerSub;
        ComicShape bannerSubBox;

        // Finder marker (future upgrade)
        RectTransform markerRoot;
        TextMeshProUGUI markerText;
        ComicShape markerIcon;

        void Awake()
        {
            ComicTheme.SetDisplaySource(comicFont);
            Build();
            SetFade(startFaded ? 1f : 0f);
        }

        // ---------- Public API ----------

        public void SetGameplayHudVisible(bool visible)
        {
            gameplayVisible = visible;
            gameplayGroup.alpha = visible ? 1f : 0f;
        }

        public void SetFade(float alpha) => fade.color = new Color(0f, 0f, 0f, alpha);

        public Coroutine FadeTo(float alpha, float duration)
        {
            if (fadeCo != null) StopCoroutine(fadeCo);
            fadeCo = StartCoroutine(FadeRoutine(alpha, duration));
            return fadeCo;
        }

        /// <summary>A short message in a speech bubble (top center, clear of the crosshair).</summary>
        public void Toast(string message, float duration = 2.6f, MessageStyle style = MessageStyle.Speech)
        {
            ComicBubble.Style s = style switch
            {
                MessageStyle.Thought => ComicBubble.Style.Thought,
                MessageStyle.Caption => ComicBubble.Style.Caption,
                _ => ComicBubble.Style.Speech,
            };
            if (bannerCo != null || combo.TeamStageOn) return; // the banner (or the TEAM-UP! stage) owns the top of the screen for its few seconds
            bubble.Show(message, s, duration);
        }

        /// <summary>A toast / caption is on screen right now (the guided start waits for the intro captions).</summary>
        public bool MessageVisible => bubble && bubble.Visible;

        /// <summary>Comic-book word burst over a world position.</summary>
        public void ComicPop(Vector3 world, bool dogBadge = false)
        {
            if (comic && player) comic.Pop(world, player.CameraTransform.GetComponent<Camera>(), dogBadge: dogBadge);
        }

        /// <summary>Word burst with our own word and style (<see cref="ComicPopFx"/> Style* constants): hero powers.</summary>
        public void ComicPop(Vector3 world, string word, int style, float lift = 0.2f)
        {
            if (comic && player) comic.Pop(world, player.CameraTransform.GetComponent<Camera>(), style, word, lift);
        }

        /// <summary>A banner or the TEAM-UP! stage holds the top of the screen right now (the feedback card waits for it).</summary>
        public bool BannerShowing => bannerCo != null || combo.TeamStageOn;

        /// <summary>Counts banners: the TEAM-UP! stage steps aside for one that came after it started.</summary>
        public int BannerSerial { get; private set; }

        /// <summary>Big starburst headline (set / room / floor complete) with a caption under it.</summary>
        public void Banner(string title, string subtitle, float duration = 3.5f)
        {
            bubble.Hide();
            BannerSerial++;
            bannerTitle.text = title;
            bannerSub.text = subtitle;
            float w = Mathf.Ceil(bannerSub.GetPreferredValues(subtitle, 1400f, 0f).x);
            bannerSubBox.rectTransform.sizeDelta = new Vector2(w + 56f, 58f);
            bannerSub.rectTransform.sizeDelta = new Vector2(w + 8f, 50f);
            bannerBurst.SetBurst(22, 0.8f, Random.Range(1, 99999), 0.14f);
            if (bannerCo != null) StopCoroutine(bannerCo);
            bannerCo = StartCoroutine(BannerRoutine(duration));
        }

        /// <summary>Hero Combo: the Family Chain is now this long (the meter shows from 2 in a row, punches on every step).</summary>
        public void SetChain(int count, string familyName, bool paid, HeroId hero = HeroId.Team) => combo.SetChain(count, familyName, hero, paid);

        /// <summary>Hero Combo: 0 = plenty of time, 1 = about to step down (every frame; nothing is rebuilt).</summary>
        public void SetComboUrgency(float urgency, bool frozen) => combo.SetUrgency(urgency, frozen);

        /// <summary>Hero Combo: the time was up, one tier down.</summary>
        public void ComboDown(int count) => combo.Down(count);

        /// <summary>Hero Combo: a chain closed. Long ones show their total for a moment, then the meter pops out.</summary>
        public void EndChain(int count, string familyName, int bonus) => combo.EndChain(count, familyName, bonus);

        /// <summary>Hero Combo ROW!: the ribbon sweeps in (rows close together add up on one ribbon).</summary>
        public void ShowRow(HeroId hero, int credits) => combo.Row(hero, credits);

        /// <summary>Hero Combo TEAM-UP!: the five emblems slam in, then the banner.</summary>
        public void ShowTeamUp(string subtitle, int credits)
        {
            bubble.Hide();
            combo.TeamUp(subtitle, credits);
        }

        /// <summary>Tests.</summary>
        public ComboMeter Combo => combo;
        /// <summary>The interaction prompt as shown right now, "" when hidden (tests: PlacementSweep).</summary>
        public string PromptShown => promptBox && promptBox.gameObject.activeInHierarchy ? promptText.text : "";
        // ---------- Update ----------

        void Update()
        {
            if (!gameplayVisible) return;
            UpdatePrompt();
            UpdateProgress();
            UpdateTargetMarker();
        }

        void UpdatePrompt()
        {
            bool control = player && player.HasControl;
            reticle.gameObject.SetActive(control);
            if (crosshairVersion != Player.Comfort.Version)
            {
                crosshairVersion = Player.Comfort.Version;
                crosshair.localScale = Vector3.one * Player.Comfort.CrosshairScale;
                crosshair.gameObject.SetActive(!Player.Comfort.CrosshairHidden);
            }
            if (escChip.gameObject.activeSelf != control) escChip.gameObject.SetActive(control);
            if (glyphVersion != Player.GameInput.Version)
            {
                // Keyboard <-> gamepad or a rebinding: every key hint is rebuilt once.
                glyphVersion = Player.GameInput.Version;
                ComicKit.SetChip(escChip, escText, $"{ComicKit.Key("ESC")} MENU");
                shownCarry = -1;
                promptKey = int.MinValue;
            }
            UpdateCarryChip(control);
            int key;
            if (!control || !interactor) key = 0;
            else if (interactor.Held)
            {
                TidySpot pending = interactor.PendingSpot;
                int spot = pending ? (pending.Fixture ? 1000 + pending.Fixture.ReservedCount * 3 + 1 + interactor.StackPlaceCount * 100000 : 2) : interactor.HoveredDoor ? 6 : interactor.HoveredDrawer ? (interactor.HoveredDrawer.IsOpen ? 3 : 4) : interactor.RowFullAimed ? 7 : 5;
                key = Hash(21, spot, pending && pending.Fixture ? pending.Fixture.SlotCount : 0);
                // Another item under the crosshair (Super Strength), Freckles' gift.
                key = Hash(key, interactor.CanCarryMore ? 1 : 0, interactor.Hovered ? interactor.Hovered.GetHashCode() : 0);
                if (ExternalPrompt != null) key = Hash(ExternalPrompt.GetHashCode(), 13, 0);
            }
            else if (ExternalPrompt != null) key = Hash(ExternalPrompt.GetHashCode(), 11, 0);
            else if (interactor.Hovered) key = Hash(interactor.Hovered.GetHashCode(), 7, 0);
            else if (interactor.HoveredDoor) key = 12;
            else if (interactor.HoveredDrawer) key = interactor.HoveredDrawer.IsOpen ? 8 : 9;
            else key = 10;
            if (key == promptKey) return;
            promptKey = key;
            BuildPrompt(control);
        }

        static int Hash(int a, int b, int c) => unchecked((a * 397 ^ b) * 397 ^ c);

        int glyphVersion;

        /// <summary>Super Strength: a small "x3 [R]" chip beside the hands while more than one item is carried.</summary>
        void UpdateCarryChip(bool control)
        {
            int count = control && interactor ? interactor.CarriedCount : 0;
            if (count == shownCarry) return;
            bool grew = count > shownCarry;
            shownCarry = count;
            bool show = count > 1;
            carryChip.gameObject.SetActive(show);
            if (!show) return;
            ComicKit.SetChip(carryChip, carryText, $"<size=+6>x{count}</size>  {ComicKit.Key("R")}");
            if (grew) StartCoroutine(UiAnim.PopIn(carryChip.transform, null, 0.18f, 0.6f));
        }

        void BuildPrompt(bool control)
        {
            string text = "";
            int mode = 0; // 0 dot, 1 item, 2 drawer, 3 holding
            if (control && interactor)
            {
                if (interactor.Held && ExternalPrompt == null)
                {
                    mode = 3;
                    TidySpot pending = interactor.PendingSpot;
                    TidyItem other = interactor.Hovered && interactor.CanCarryMore ? interactor.Hovered : null;
                    string action = pending
                        ? pending.Fixture
                            ? interactor.StackPlaceCount > 1 // stack place: the carried items that fit go along
                                ? $"{ComicKit.Key("LMB")} PLACE ON DISPLAY x{interactor.StackPlaceCount}  {pending.Fixture.ReservedCount}/{pending.Fixture.SlotCount}"
                                : $"{ComicKit.Key("LMB")} PLACE ON DISPLAY  {pending.Fixture.ReservedCount}/{pending.Fixture.SlotCount}"
                            : $"{ComicKit.Key("LMB")} PUT IN PLACE"
                        : interactor.HoveredDoor
                        ? $"{ComicKit.Key("LMB")} OPEN DOOR     {ComicKit.Key("G")} DROP"
                        : interactor.HoveredDrawer
                            ? $"{ComicKit.Key("LMB")} {(interactor.HoveredDrawer.IsOpen ? "CLOSE" : "OPEN")} DRAWER"
                            : other
                                ? $"{ComicKit.Key("LMB")} GRAB {other.Definition.displayName} TOO     {ComicKit.Key("G")} DROP"
                                : interactor.RowFullAimed
                                    ? $"ROW FULL     {ComicKit.Key("LMB")} DROP" // its own rack, but that variant's row is taken
                                    : $"{ComicKit.Key("LMB")} DROP";
                    text = $"{action}     {ComicKit.Key("RMB")} ROTATE     {ComicKit.Key("WHEEL")} DISTANCE";
                }
                else if (ExternalPrompt != null)
                {
                    mode = 1;
                    text = ExternalPrompt;
                }
                else if (interactor.Hovered)
                {
                    mode = 1;
                    TidyItemDefinition def = interactor.Hovered.Definition;
                    text = $"{ComicKit.Key("LMB")} GRAB   <size={PromptBigFont}>{def.displayName}</size>  <color=#6B6158>· {def.OwnerName}</color>";
                }
                else if (interactor.HoveredDoor)
                {
                    mode = 2;
                    text = $"{ComicKit.Key("LMB")} OPEN DOOR";
                }
                else if (interactor.HoveredDrawer)
                {
                    mode = 2;
                    text = $"{ComicKit.Key("LMB")} {(interactor.HoveredDrawer.IsOpen ? "CLOSE" : "OPEN")} DRAWER";
                }
            }

            promptBox.gameObject.SetActive(text.Length > 0);
            if (text.Length > 0)
            {
                promptText.fontSize = mode == 3 ? HoldFont : PromptFont;
                promptText.text = text;
                Vector2 t = promptText.GetPreferredValues(text, 1300f, 0f);
                t = new Vector2(Mathf.Ceil(t.x) + 4f, Mathf.Ceil(t.y));
                promptText.rectTransform.sizeDelta = t;
                promptBox.rectTransform.sizeDelta = t + new Vector2(52f, 26f) * (Hud.MessageScale * (mode == 3 ? HoldPad : 1f))
                                                    + Vector2.one * promptBox.Line * 2f;
                // While carrying, the item rides in the lower-right: the hint moves down and a bit left, clear of
                // the crosshair (the placement target) and of the hands.
                promptBox.rectTransform.anchoredPosition = mode == 3 ? new Vector2(-180f, -330f) : new Vector2(0f, PromptY);
            }

            if (mode == reticleMode) return;
            reticleMode = mode;
            bool burst = mode == 1 || mode == 2;
            dot.gameObject.SetActive(!burst);
            dot.rectTransform.localScale = Vector3.one * (mode == 3 ? 0.7f : 1f);
            hoverBurst.gameObject.SetActive(burst);
            if (burst)
            {
                hoverBurst.Fill = mode == 1 ? ComicTheme.Yellow : ComicTheme.BlueLight;
                StartCoroutine(UiAnim.PopIn(hoverBurst.transform, null, 0.16f, 0.4f));
            }
        }

        /// <summary>A marker on the held item's home: on screen when visible, pinned to the edge otherwise.</summary>
        void UpdateTargetMarker()
        {
            // Locked for now: this becomes a purchasable "finder" upgrade later.
            TidySpot target = showTargetMarker && interactor && interactor.Held ? interactor.Target : TidySpot.None;
            Camera cam = player ? player.CameraTransform.GetComponent<Camera>() : null;
            bool show = target && cam && player.HasControl;
            if (markerRoot.gameObject.activeSelf != show) markerRoot.gameObject.SetActive(show);
            if (!show) return;

            Vector3 world = target.Fixture ? target.Fixture.AreaCenter : target.Center;
            Vector3 sp = cam.WorldToScreenPoint(world);
            bool behind = sp.z < 0f;
            if (behind) sp = new Vector3(Screen.width - sp.x, Screen.height - sp.y, 0f);
            Vector2 canvasSize = ((RectTransform)markerRoot.parent).rect.size;
            Vector2 p = new(sp.x / Screen.width * canvasSize.x, sp.y / Screen.height * canvasSize.y);
            Vector2 half = canvasSize * 0.5f;
            Vector2 local = p - half;
            Vector2 margin = half - new Vector2(70f, 70f);
            bool offScreen = behind || Mathf.Abs(local.x) > margin.x || Mathf.Abs(local.y) > margin.y;
            if (offScreen)
            {
                if (behind && Mathf.Abs(local.y) < 1f) local.y = -1f;
                float k = Mathf.Min(margin.x / Mathf.Max(Mathf.Abs(local.x), 0.001f), margin.y / Mathf.Max(Mathf.Abs(local.y), 0.001f));
                if (behind || k < 1f) local *= k;
                // Pinned to the edge: stay clear of the room card (top-left) and the floor/credit panels (top-right).
                local.y = Mathf.Clamp(local.y, -half.y + 260f, half.y - 190f); // ...and above the carry prompt (bottom)
            }
            markerRoot.anchoredPosition = local;
            markerIcon.rectTransform.localScale = Vector3.one * (offScreen ? 0.8f : 1f);

            float dist = Vector3.Distance(cam.transform.position, world);
            string where = target.Room ? target.Room.DisplayName : "";
            Drawer container = target.Slot ? target.Slot.Container : null;
            string drawer = container && !container.IsOpen ? "  ·  in a drawer" : "";
            string label = dist < 2.5f && !offScreen ? "" : $"{where}  {dist:0} m{drawer}";
            if (markerText.text != label) markerText.text = label;
        }

        RoomZone cardRoom;
        float cardSwapTime = -10f;
        const float CardMinHold = 0.4f;
        /// <summary>Below this speed (m/s) there is no look-ahead: shuffling in a doorway must not flip the card.</summary>
        const float CardLookAheadMinSpeed = 1.4f;

        /// <summary>Seconds of walking the room card looks ahead: the card turns as the player steps through the doorway,
        /// not once the new room is already all around them (it was ~1 m late at sprint/Super Speed, plus the swap).</summary>
        const float CardLookAhead = 0.22f;

        /// <summary>
        /// Where the room card asks for the room: the player plus a short look-ahead along the walking direction,
        /// only when nothing solid is in the way (walking into a wall never shows the room behind it).
        /// </summary>
        Vector3 CardProbe()
        {
            Vector3 p = player.transform.position;
            CharacterController cc = player.Character;
            if (!cc || !cc.enabled) return p;
            Vector3 v = cc.velocity;
            v.y = 0f;
            float speed = v.magnitude;
            if (speed < CardLookAheadMinSpeed) return p;
            float len = Mathf.Min(speed * CardLookAhead, 1.2f);
            Vector3 dir = v.normalized;
            const int solid = ~((1 << 8) | (1 << 9) | (1 << 2)); // not items, the player, Ignore Raycast
            if (Physics.Raycast(p + Vector3.up * 1f, dir, len + 0.3f, solid, QueryTriggerInteraction.Ignore)) return p;
            return p + dir * len;
        }

        void UpdateProgress()
        {
            if (!tracker) return;
            bool totalChanged = tracker.FilledSlots != shownTotalFilled || tracker.TotalSlots != shownTotal;
            if (totalChanged)
            {
                shownTotalFilled = tracker.FilledSlots;
                shownTotal = tracker.TotalSlots;
                totalCount.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:N0} <size=19>/ {1:N0}</size>", shownTotalFilled, shownTotal);
                totalBar.Set(shownTotal > 0 ? shownTotalFilled / (float)shownTotal : 0f);
            }

            // Room card (top-left): each room has its own card; closed rooms and corridors have none.
            RoomZone room = player ? tracker.PlayerRoom(CardProbe(), cardRoom) : null;
            // No ping-pong in a doorway: right after a swap the card only goes back once the player is really back.
            if (room != cardRoom && cardRoom && Time.unscaledTime - cardSwapTime < CardMinHold &&
                tracker.PlayerRoom(player.transform.position, cardRoom) == cardRoom) room = cardRoom;
            if (room != cardRoom) cardSwapTime = Time.unscaledTime;
            cardRoom = room;
            int card = room ? RoomCards.IndexOf(room.RoomId) : -1;
            if (card >= 0 && roomCards.HasProgress(card) && room.Total == 0) card = -1;
            bool cardChanged = card != shownCard;
            if (cardChanged)
            {
                shownCard = card;
                shownRoomFilled = -1;
                roomCards.Show(card, card >= 0 ? room.DisplayName : null);
            }
            if (card < 0) return;

            if (roomCards.HasProgress(card))
            {
                if (room.FilledCount == shownRoomFilled && room.IsComplete == shownRoomDone) return;
                shownRoomFilled = room.FilledCount;
                shownRoomDone = room.IsComplete;
                roomCards.SetProgress(card, room.FilledCount, room.Total, room.IsComplete, room.Progress);
            }
            else if (cardChanged || totalChanged)
            {
                // The Great Hall counts what is still on the floor; other caption cards keep their fixed line.
                if (room.RoomId == "hall")
                    roomCards.SetCaption(card, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:N0} ITEMS TO TIDY", Mathf.Max(0, shownTotal - shownTotalFilled)));
            }
        }

        // ---------- Coroutines ----------

        IEnumerator FadeRoutine(float target, float duration)
        {
            float start = fade.color.a;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration)));
                yield return null;
            }
            SetFade(target);
        }

        IEnumerator BannerRoutine(float duration)
        {
            bannerRoot.gameObject.SetActive(true);
            yield return UiAnim.PopIn(bannerRoot, bannerGroup, 0.3f, 0.35f);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                // A slow wobble keeps it alive without moving much.
                bannerTilt.localRotation = Quaternion.Euler(0f, 0f, -3f + Mathf.Sin(t * 3f) * 0.8f);
                yield return null;
            }
            yield return UiAnim.PopOut(bannerRoot, bannerGroup, 0.2f);
            bannerRoot.gameObject.SetActive(false);
            bannerCo = null;
        }

        // ---------- Construction ----------

        void Build()
        {
            RectTransform root = UiKit.Canvas("HUD Canvas", transform, 10);
            root.GetComponent<GraphicRaycaster>().enabled = false; // the HUD never takes clicks

            // Gameplay elements (hidden during the intro).
            RectTransform gameplay = ComicKit.Stretch("Gameplay", root);
            gameplayGroup = gameplay.gameObject.AddComponent<CanvasGroup>();
            gameplayGroup.blocksRaycasts = false;
            gameplayGroup.interactable = false;

            BuildProgress(gameplay);
            BuildReticle(gameplay);
            BuildMarker(gameplay);

            (escChip, escText) = ComicKit.HudChip("MenuHint", gameplay, new Vector2(1f, 0f), new Vector2(-Hud.Margin, Hud.Margin), new Vector2(1f, 0f));
            ComicKit.SetChip(escChip, escText, $"{ComicKit.Key("ESC")} MENU");
            // Beside the hands (right edge, level with the item in the hands).
            (carryChip, carryText) = ComicKit.HudChip("CarryCount", gameplay, new Vector2(1f, 0.5f), new Vector2(-Hud.Margin, -184f), new Vector2(1f, 0.5f));
            carryChip.gameObject.SetActive(false);

            // Comic "BANG!" pop-ups when an item snaps into place (world space).
            comic = gameObject.AddComponent<ComicPopFx>();
            comic.Init(null, comicFont, popShader, popTextShader);

            // Messages (visible any time, also during the intro).
            bubble = ComicKit.Bubble("Message", root, new Vector2(0.5f, 1f), new Vector2(0f, -Mathf.Round(150f * Hud.MessageScale)),
                                     Mathf.Round(820f * Hud.MessageScale), Hud.MessageScale);
            BuildBanner(root);
            combo = ComboMeter.Create(this, gameplay, root, bannerRoot.GetSiblingIndex());

            fade = new GameObject("Fade", typeof(RectTransform)).AddComponent<Image>();
            fade.rectTransform.SetParent(root, false);
            fade.rectTransform.anchorMin = Vector2.zero;
            fade.rectTransform.anchorMax = Vector2.one;
            fade.rectTransform.offsetMin = fade.rectTransform.offsetMax = Vector2.zero;
            fade.color = Color.black;
            fade.raycastTarget = false;
        }

        void BuildProgress(RectTransform parent)
        {
            // Room card (top-left): one per room, its own look (RoomCards.Styles).
            roomCards = new RoomCards(parent, this);

            // Whole floor (top-right, always). Sized by the Hud metrics; the credits counter hangs under it.
            const float w = Hud.FloorCardWidth, h = Hud.CardHeight, pad = 18f;
            ComicShape total = ComicKit.Panel("TotalPanel", parent, new Vector2(1f, 1f), new Vector2(-Hud.Margin, -Hud.CardTop), new Vector2(w, h), pivot: new Vector2(1f, 1f));
            total.Line = Hud.Line;
            total.Drop = Hud.Drop;
            total.Corner = 7f;
            total.SetHalftone(ComicTheme.PaperDot, 10f, 0.02f, 0.36f, new Vector2(1f, -0.8f));
            ComicKit.Tab(total.rectTransform, "FLOOR", ComicTheme.Blue, x: 16f, fontSize: Hud.TabFont, height: Hud.TabHeight);
            ComicKit.Text("Label", total.rectTransform, new Vector2(0f, 1f), new Vector2(pad, -15f), new Vector2(120f, 30f), Hud.CardFont,
                          TextAlignmentOptions.Left, pivot: new Vector2(0f, 1f)).text = "TIDIED";
            totalCount = ComicKit.Text("Count", total.rectTransform, new Vector2(1f, 1f), new Vector2(-pad, -15f), new Vector2(w - 120f, 30f), Hud.CardFont,
                                       TextAlignmentOptions.Right, pivot: new Vector2(1f, 1f));
            totalBar = ComicKit.Bar("Bar", total.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 13f), new Vector2(w - 2f * pad + 4f, Hud.BarHeight), ComicTheme.Yellow,
                                    new Vector2(0.5f, 0f), Hud.Line, Hud.DropThin);
        }

        void BuildReticle(RectTransform parent)
        {
            // Own canvas: the reticle and prompt change often; keep their rebuilds away from the panels.
            reticle = ComicKit.Stretch("Reticle", parent);
            reticle.gameObject.AddComponent<Canvas>();

            crosshair = ComicKit.Rect("Crosshair", reticle, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
            dot = ComicKit.Shape("Dot", crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(15f, 15f), ComicTheme.White,
                                 ComicShapeKind.Ellipse, 3f, new Vector2(2f, -2f));
            hoverBurst = ComicKit.Shape("Burst", crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f), ComicTheme.Yellow,
                                        ComicShapeKind.Burst, 3f, new Vector2(3f, -3f));
            hoverBurst.SetBurst(10, 0.5f, 4, 0.1f);
            hoverBurst.gameObject.SetActive(false);

            promptBox = ComicKit.Shape("Prompt", reticle, new Vector2(0.5f, 0.5f), new Vector2(0f, PromptY), new Vector2(400f, 60f), ComicTheme.White,
                                       ComicShapeKind.RoundRect, 3f, Hud.DropThin, new Vector2(0.5f, 1f));
            promptBox.Corner = 6f;
            promptText = ComicKit.Text("Text", promptBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(1300f, 60f), PromptFont,
                                       TextAlignmentOptions.Center);
            promptText.lineSpacing = -6f;
            promptBox.gameObject.SetActive(false);
        }

        void BuildMarker(RectTransform parent)
        {
            markerRoot = ComicKit.Rect("TargetMarker", parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            markerIcon = ComicKit.Shape("Icon", markerRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f), ComicTheme.Blue,
                                        ComicShapeKind.Ellipse, 3f, ComicTheme.DropSmall);
            markerText = ComicKit.Text("Label", markerRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(500f, 30f), 24f,
                                       TextAlignmentOptions.Top, ComicTheme.White);
            markerText.fontSharedMaterial = ComicTheme.StickerMaterial;
            markerRoot.gameObject.SetActive(false);
        }

        void BuildBanner(RectTransform root)
        {
            bannerRoot = ComicKit.Rect("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(1000f, 330f));
            bannerGroup = bannerRoot.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            bannerTilt = ComicKit.Stretch("Tilt", bannerRoot);
            bannerTilt.localRotation = Quaternion.Euler(0f, 0f, -3f);

            bannerBurst = ComicKit.StretchShape("Burst", bannerTilt, ComicTheme.Yellow, 0f, ComicShapeKind.Burst, ComicTheme.Line, new Vector2(9f, -9f));
            bannerBurst.SetBurst(22, 0.8f, 7, 0.14f);
            bannerBurst.SetHalftone(ComicTheme.YellowDot, 13f, 0.03f, 0.42f, new Vector2(1f, -1f));

            bannerTitle = ComicKit.Title("Title", bannerTilt, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(720f, 130f), 104f, ComicTheme.White);
            bannerTitle.enableAutoSizing = true;
            bannerTitle.fontSizeMin = 60f;
            bannerTitle.fontSizeMax = 104f;

            bannerSubBox = ComicKit.Shape("SubBox", bannerTilt, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(600f, 58f), ComicTheme.White,
                                          ComicShapeKind.RoundRect, ComicTheme.LineSmall, ComicTheme.DropSmall);
            bannerSubBox.Corner = 6f;
            bannerSub = ComicKit.Text("Sub", bannerSubBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(600f, 50f), 32f,
                                      TextAlignmentOptions.Center);
            bannerSub.textWrappingMode = TextWrappingModes.NoWrap;
            bannerRoot.gameObject.SetActive(false);
        }
    }
}
