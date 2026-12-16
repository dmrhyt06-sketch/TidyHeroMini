using System.Collections;
using System.Text;
using UnityEngine;

namespace TidyMini
{
    /// <summary>
    /// Game flow (intro → playing ⇄ paused → won), the music layers, the ambience events and the
    /// on-screen UI (IMGUI). Music: a base loop plus one extra layer for every finished stand.
    /// Pause: music goes low-pass. All volumes go through the Audio Mixer (Music / SFX / Ambience).
    /// </summary>
    public class MiniGame : MonoBehaviour
    {
        public enum State { Intro, Playing, Paused, Won }

        public static MiniGame I { get; private set; }

        [Header("Scene")]
        public PlayerMotor player;
        public Interactor interactor;
        public HeroStand[] stands;
        public Transform[] windows;

        [Header("Audio")]
        public AudioSource[] musicLayers;   // [0] base, [1..4] one per finished stand
        public AudioSource victory;
        public float musicLayerVolume = 0.55f;

        public State Current { get; private set; } = State.Intro;
        public bool Playing => Current == State.Playing;

        int totalItems, placedItems, standsDone;
        float startTime, endTime, nextSiren, hintUntil;
        string hint = "";
        string[] standLines;
        string resultLine = "";
        AudioLowPassFilter[] musicFilters;
        float[] layerTargets;
        float musicVol, sfxVol, ambVol;

        void Awake()
        {
            I = this;
            Time.timeScale = 1f;
        }

        void Start()
        {
            totalItems = FindObjectsByType<TidyItem>().Length;
            standLines = new string[stands.Length];
            for (int i = 0; i < stands.Length; i++) RefreshStandLine(i);

            musicFilters = new AudioLowPassFilter[musicLayers.Length];
            layerTargets = new float[musicLayers.Length];
            double startAt = AudioSettings.dspTime + 0.2;
            for (int i = 0; i < musicLayers.Length; i++)
            {
                var s = musicLayers[i];
                if (s == null) continue;
                musicFilters[i] = s.GetComponent<AudioLowPassFilter>();
                s.loop = true;
                s.volume = i == 0 ? musicLayerVolume : 0f;
                layerTargets[i] = s.volume;
                s.PlayScheduled(startAt); // all layers start on the same sample: they stay in time
            }

            musicVol = PlayerPrefs.GetFloat("mini.music", 0.8f);
            sfxVol = PlayerPrefs.GetFloat("mini.sfx", 1f);
            ambVol = PlayerPrefs.GetFloat("mini.amb", 0.9f);
            ApplyVolumes();

            nextSiren = Time.time + Random.Range(20f, 40f);
            SetCursor(false);

            if (HasArg("-autotest")) StartCoroutine(AutoTest());
        }

        // ---------------------------------------------------------------- flow

        public void StartGame()
        {
            if (Current != State.Intro) return;
            Current = State.Playing;
            startTime = Time.time;
            SetCursor(true);
        }

        public void SetPaused(bool paused)
        {
            if (paused && Current == State.Playing)
            {
                Current = State.Paused;
                Time.timeScale = 0f;
                SetCursor(false);
                Ui("ui_pause_in");
            }
            else if (!paused && Current == State.Paused)
            {
                Current = State.Playing;
                Time.timeScale = 1f;
                SetCursor(true);
                Ui("ui_pause_out");
                PlayerPrefs.Save();
            }
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex);
        }

        public void OnItemPlaced(TidyItem item)
        {
            placedItems++;
            for (int i = 0; i < stands.Length; i++)
                if (stands[i].hero == item.hero) RefreshStandLine(i);
        }

        public void OnStandComplete(HeroStand stand)
        {
            standsDone++;
            int layer = Mathf.Min(standsDone, musicLayers.Length - 1);
            layerTargets[layer] = musicLayerVolume;
            ShowHint(stand.hero + "'s stand is complete!");
            if (standsDone >= stands.Length) StartCoroutine(Win());
        }

        IEnumerator Win()
        {
            yield return new WaitForSeconds(1.2f);
            Current = State.Won;
            endTime = Time.time;
            int secs = Mathf.RoundToInt(endTime - startTime);
            resultLine = "You tidied " + placedItems + " items in " + (secs / 60) + ":" + (secs % 60).ToString("00") + ".";
            for (int i = 0; i < layerTargets.Length; i++) layerTargets[i] *= 0.3f;
            if (victory != null) victory.Play();
            SoundLibrary.I?.Count("victory");
            SetCursor(false);
        }

        public void ShowHint(string text)
        {
            hint = text;
            hintUntil = Time.unscaledTime + 3f;
        }

        void RefreshStandLine(int i)
        {
            var s = stands[i];
            standLines[i] = s.hero.ToString().ToUpperInvariant() + "  " + s.Filled + " / " + s.Capacity;
        }

        // ---------------------------------------------------------------- update

        void Update()
        {
            if (Current == State.Intro && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
            {
                Ui("ui_click");
                StartGame();
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (Current == State.Playing) SetPaused(true);
                else if (Current == State.Paused) SetPaused(false);
            }

            // Re-lock the cursor after the window regains focus.
            if (Current == State.Playing && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
                SetCursor(true);

            // Music layers fade toward their targets; pause closes the low-pass filter.
            float cutoff = Current == State.Paused ? 700f : 22000f;
            for (int i = 0; i < musicLayers.Length; i++)
            {
                var s = musicLayers[i];
                if (s == null) continue;
                s.volume = Mathf.MoveTowards(s.volume, layerTargets[i], Time.unscaledDeltaTime * 0.25f);
                var f = musicFilters[i];
                if (f != null)
                    f.cutoffFrequency = Mathf.Lerp(f.cutoffFrequency, cutoff, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            }

            // A siren or helicopter far outside one of the windows now and then.
            if (Current != State.Intro && Time.time >= nextSiren && windows != null && windows.Length > 0)
            {
                nextSiren = Time.time + Random.Range(35f, 80f);
                var w = windows[Random.Range(0, windows.Length)];
                var lib = SoundLibrary.I;
                string key = Random.value < 0.5f ? "amb_siren" : "amb_chopper";
                Vector3 p = w.position + w.forward * 35f + w.right * Random.Range(-25f, 25f);
                if (lib != null) lib.PlayAt(key, p, lib.ambience, 0.8f, Random.Range(0.95f, 1.05f), 10f, 90f);
            }
        }

        void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Ui(string key)
        {
            var lib = SoundLibrary.I;
            if (lib != null) lib.Play2D(key, lib.sfx, 0.7f, 1f);
        }

        void ApplyVolumes()
        {
            var lib = SoundLibrary.I;
            if (lib == null || lib.mixer == null) return;
            lib.mixer.SetFloat("MusicVol", ToDb(musicVol));
            lib.mixer.SetFloat("SFXVol", ToDb(sfxVol));
            lib.mixer.SetFloat("AmbienceVol", ToDb(ambVol));
        }

        static float ToDb(float v)
        {
            return v <= 0.0001f ? -80f : 20f * Mathf.Log10(v);
        }

        // ---------------------------------------------------------------- UI

        GUIStyle title, body, small, button, hud, prompt;
        Texture2D panelTex;

        void BuildStyles()
        {
            panelTex = new Texture2D(1, 1);
            panelTex.SetPixel(0, 0, new Color(0.13f, 0.11f, 0.20f, 0.88f));
            panelTex.Apply();
            title = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(1f, 0.86f, 0.35f);
            body = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.UpperCenter, wordWrap = true };
            body.normal.textColor = new Color(0.95f, 0.93f, 0.98f);
            small = new GUIStyle(body) { fontSize = 16 };
            button = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
            hud = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            prompt = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            prompt.normal.textColor = Color.white;
        }

        void OnGUI()
        {
            if (title == null) BuildStyles();
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = 1080f;

            switch (Current)
            {
                case State.Intro: DrawIntro(w, h); break;
                case State.Playing: DrawHud(w, h); break;
                case State.Paused: DrawHud(w, h); DrawPause(w, h); break;
                case State.Won: DrawWin(w, h); break;
            }
        }

        Rect Panel(float w, float h, float pw, float ph)
        {
            var r = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
            GUI.DrawTexture(r, panelTex);
            return r;
        }

        bool Button(Rect r, string label)
        {
            if (!GUI.Button(r, label, button)) return false;
            Ui("ui_click");
            return true;
        }

        void DrawIntro(float w, float h)
        {
            var r = Panel(w, h, 820, 600);
            GUI.Label(new Rect(r.x, r.y + 30, r.width, 60), "TIDY HERO  ·  MINI", title);
            GUI.Label(new Rect(r.x + 50, r.y + 110, r.width - 100, 130),
                "Last night's victory party left the team's Great Hall in a mess.\n" +
                "Put every piece of gear back on its hero's stand:\n" +
                "red to EMBER, blue to TIDE, green to GROVE, yellow to SPARK.", body);
            GUI.Label(new Rect(r.x + 50, r.y + 260, r.width - 100, 190),
                "WASD walk  ·  Mouse look  ·  Shift run\n" +
                "E / Left click  pick up and place\n" +
                "Right mouse  rotate item  ·  Wheel  closer / further  ·  G  drop\n" +
                "Esc  pause\n\nHeadphones recommended: every stand hums in its hero's style.", small);
            if (Button(new Rect(r.x + (r.width - 260) * 0.5f, r.y + 490, 260, 64), "START")) StartGame();
        }

        void DrawHud(float w, float h)
        {
            // Crosshair
            GUI.Label(new Rect(w * 0.5f - 6, h * 0.5f - 14, 20, 30), "•", prompt);

            for (int i = 0; i < stands.Length; i++)
            {
                var c = HeroInfo.Color(stands[i].hero);
                hud.normal.textColor = stands[i].Full ? Color.white : c;
                GUI.Label(new Rect(28, 24 + i * 30, 300, 30), standLines[i], hud);
            }

            string p = interactor != null ? interactor.Prompt : "";
            if (!string.IsNullOrEmpty(p)) GUI.Label(new Rect(0, h * 0.5f + 60, w, 36), p, prompt);

            if (Time.unscaledTime < hintUntil)
                GUI.Label(new Rect(0, h - 140, w, 40), hint, prompt);
        }

        void DrawPause(float w, float h)
        {
            var r = Panel(w, h, 620, 560);
            GUI.Label(new Rect(r.x, r.y + 24, r.width, 60), "PAUSED", title);

            float y = r.y + 110;
            musicVol = Slider(r, ref y, "Music", musicVol);
            sfxVol = Slider(r, ref y, "Sound effects", sfxVol);
            ambVol = Slider(r, ref y, "Ambience", ambVol);

            if (Button(new Rect(r.x + 160, r.y + 300, 300, 56), "RESUME")) SetPaused(false);
            if (Button(new Rect(r.x + 160, r.y + 370, 300, 56), "RESTART")) Restart();
            if (Button(new Rect(r.x + 160, r.y + 440, 300, 56), "QUIT")) Application.Quit();
        }

        float Slider(Rect r, ref float y, string label, float v)
        {
            GUI.Label(new Rect(r.x + 60, y, 200, 30), label, hud);
            float nv = GUI.HorizontalSlider(new Rect(r.x + 260, y + 10, 290, 24), v, 0f, 1f);
            if (!Mathf.Approximately(nv, v))
            {
                PlayerPrefs.SetFloat(label == "Music" ? "mini.music" : label == "Ambience" ? "mini.amb" : "mini.sfx", nv);
                if (label == "Music") musicVol = nv; else if (label == "Ambience") ambVol = nv; else sfxVol = nv;
                ApplyVolumes();
            }
            y += 54;
            return nv;
        }

        void DrawWin(float w, float h)
        {
            var r = Panel(w, h, 760, 420);
            GUI.Label(new Rect(r.x, r.y + 40, r.width, 60), "THE HALL IS CLEAN!", title);
            GUI.Label(new Rect(r.x + 40, r.y + 130, r.width - 80, 90),
                "Ember, Tide, Grove and Spark thank you.\n" + resultLine, body);
            if (Button(new Rect(r.x + 110, r.y + 290, 250, 64), "PLAY AGAIN")) Restart();
            if (Button(new Rect(r.x + 400, r.y + 290, 250, 64), "QUIT")) Application.Quit();
        }

        // ---------------------------------------------------------------- autotest

        static bool HasArg(string a)
        {
            foreach (var s in System.Environment.GetCommandLineArgs())
                if (s == a) return true;
            return false;
        }

        static string ArgValue(string a)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == a) return args[i + 1];
            return null;
        }

        void Shot(string name)
        {
            string dir = ArgValue("-shots");
            if (string.IsNullOrEmpty(dir)) return;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
        }

        /// <summary>
        /// Plays the whole game by itself: walks, runs, drops an item, tries a wrong stand, pauses,
        /// places all items and waits for the win. Logs every sound key that played, then quits.
        /// Run a player build with: -autotest [-shots folder]
        /// </summary>
        IEnumerator AutoTest()
        {
            Debug.Log("[AUTOTEST] start, items " + totalItems + ", stands " + stands.Length);
            yield return new WaitForSecondsRealtime(2f);
            Shot("01_intro");
            yield return new WaitForSecondsRealtime(0.5f);
            Ui("ui_click");
            StartGame();

            player.testMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.5f);
            player.testRun = true;
            yield return new WaitForSeconds(1.2f);
            player.testRun = false;
            player.testMove = Vector2.zero;
            yield return new WaitForSeconds(0.5f);
            Shot("02_hall");
            Debug.Log("[AUTOTEST] walked, pos " + player.transform.position);

            var items = FindObjectsByType<TidyItem>();

            // Drop test (impact sound) and wrong-stand test (bonk)
            interactor.PickUp(items[0]);
            yield return new WaitForSeconds(0.4f);
            interactor.Drop();
            Debug.Log("[AUTOTEST] dropped");
            yield return new WaitForSeconds(1.5f);
            interactor.PickUp(items[0]);
            HeroStand wrong = null;
            foreach (var st in stands) if (st.hero != items[0].hero) { wrong = st; break; }
            bool wrongPlaced = interactor.TryPlace(wrong);
            yield return new WaitForSeconds(0.4f);
            interactor.Drop();
            Debug.Log("[AUTOTEST] wrong stand ok, timeScale " + Time.timeScale);
            yield return new WaitForSeconds(1f);

            SetPaused(true);
            yield return new WaitForSecondsRealtime(1f);
            Shot("03_pause");
            Debug.Log("[AUTOTEST] paused ok");
            SetPaused(false);

            tvForce();
            Debug.Log("[AUTOTEST] placing all");
            int ok = 0, n = 0;
            foreach (var it in items)
            {
                HeroStand target = null;
                foreach (var st in stands) if (st.hero == it.hero) target = st;
                interactor.PickUp(it);
                yield return new WaitForSeconds(0.12f);
                if (interactor.TryPlace(target)) ok++;
                n++;
                if (n == 22) Shot("04_half");
                yield return new WaitForSeconds(0.15f);
            }
            yield return new WaitForSeconds(3f);
            Shot("05_win");
            yield return new WaitForSeconds(1f);

            var sb = new StringBuilder();
            sb.Append("[AUTOTEST] placed ").Append(ok).Append('/').Append(items.Length)
              .Append(", wrongStandAccepted=").Append(wrongPlaced)
              .Append(", stands done ").Append(standsDone)
              .Append(", state ").Append(Current).Append('\n');
            foreach (var kv in SoundLibrary.I.PlayCounts) sb.Append("  sound ").Append(kv.Key).Append(" x").Append(kv.Value).Append('\n');
            var lib = SoundLibrary.I;
            foreach (var p in new[] { "MusicVol", "SFXVol", "AmbienceVol" })
                sb.Append("  mixer ").Append(p).Append(' ').Append(lib.mixer != null && lib.mixer.GetFloat(p, out float db) ? db.ToString("0.0") + " dB" : "MISSING").Append('\n');
            sb.Append("  groups music=").Append(lib.music ? lib.music.name : "null")
              .Append(" sfx=").Append(lib.sfx ? lib.sfx.name : "null")
              .Append(" ambience=").Append(lib.ambience ? lib.ambience.name : "null");
            Debug.Log(sb.ToString());
            Application.Quit();
        }

        void tvForce()
        {
            var tv = FindAnyObjectByType<TvNews>();
            if (tv != null) tv.PlayNow();
            nextSiren = Time.time; // one outside event now
        }
    }
}
