namespace TidyHero.Player
{
    /// <summary>
    /// Comfort options (Settings > COMFORT, stored by <c>GameSettings</c> in PlayerPrefs). Plain static values read where
    /// the effect happens, so a change applies on the next frame:
    /// <list type="bullet">
    /// <item>Camera shake: every shake goes through <see cref="FirstPersonController.SetCameraShake"/> (elevator ride,
    /// explosion tremble, power shakes), which scales it by <see cref="ShakeScale"/>; power FOV kicks use <see cref="FovKickScale"/>.</item>
    /// <item>Flashes: <see cref="ReducedFlashes"/> halves the big bright flashes (explosion core + its light, battle impact
    /// flashes, storm lightning = one soft flash instead of a double strobe, the X-ray scan ring, rack light-ups) and removes
    /// fast flicker (beam-clash pulsing, the Lightning bolt's 30 Hz zigzag). Nothing is removed.</item>
    /// <item>View bob and hand sway: the held item's sway / bob / breath and the orb's bob scale by <see cref="SwayScale"/>
    /// (there is no head bob or camera tilt in the game).</item>
    /// <item>Crosshair: size (<see cref="CrosshairScale"/>) or hidden; the HUD re-applies when <see cref="Version"/> changes.</item>
    /// </list>
    /// </summary>
    public static class Comfort
    {
        public static readonly string[] ShakeNames = { "ON", "REDUCED", "OFF" };
        public static readonly string[] FlashNames = { "NORMAL", "REDUCED" };
        public static readonly string[] MotionNames = { "ON", "REDUCED", "OFF" };
        public static readonly string[] CrosshairNames = { "SMALL", "NORMAL", "LARGE", "HIDDEN" };
        public const int CrosshairDefault = 1;

        public static int Shake, Flashes, Motion, Crosshair = CrosshairDefault;

        public static float ShakeScale = 1f, FovKickScale = 1f, SwayScale = 1f, CrosshairScale = 1f;
        public static bool ReducedFlashes, CrosshairHidden;
        /// <summary>Brightness factor for big flashes: 1 normal, 0.5 reduced.</summary>
        public static float FlashScale => ReducedFlashes ? 0.5f : 1f;
        /// <summary>Bumped on every <see cref="Set"/>: consumers that cache a look (the HUD crosshair) re-apply.</summary>
        public static int Version;

        public static void Set(int shake, int flashes, int motion, int crosshair)
        {
            Shake = Clamp(shake, 2);
            Flashes = Clamp(flashes, 1);
            Motion = Clamp(motion, 2);
            Crosshair = Clamp(crosshair, 3);
            ShakeScale = Shake == 0 ? 1f : Shake == 1 ? 0.35f : 0f;
            FovKickScale = Shake == 0 ? 1f : Shake == 1 ? 0.5f : 0f;
            ReducedFlashes = Flashes == 1;
            SwayScale = Motion == 0 ? 1f : Motion == 1 ? 0.4f : 0f;
            CrosshairHidden = Crosshair == 3;
            CrosshairScale = Crosshair == 0 ? 0.7f : Crosshair == 2 ? 1.45f : 1f;
            Version++;
        }

        public static readonly string[] ColorAidNames = { "OFF", "ON" };
        /// <summary>COLOUR-BLIND AID: a per-hero pattern on hero-coloured items and rack bands (<c>Tidy.ColorBlindAid</c>). Default off.</summary>
        public static bool ColorAid;

        public static void SetColorAid(bool on)
        {
            ColorAid = on;
            Version++;
        }

        static int Clamp(int v, int max) => v < 0 ? 0 : v > max ? max : v;
    }
}
