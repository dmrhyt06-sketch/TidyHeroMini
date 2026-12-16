using System.IO;
using TidyHero.Tidy;
using UnityEditor;
using UnityEngine;

namespace TidyHero.EditorTools
{
    /// <summary>Generated screen images (no imported art): the hall's big HQ display.</summary>
    public static partial class BlockoutBuilder
    {
        const string ScreenTexturePath = GenDir + "/Textures/HQ_Screen.png";

        /// <summary>
        /// Big wall screen for the Great Hall in a thin dark frame: a generated HQ dashboard (team emblem, the four
        /// heroes' status bars, a signal trace), emissive 1.15 (under the bloom threshold). It used to be off (on = false: one flat navy
        /// panel, 6.4 x 3.3 m over the reception arch), which read as a hole in the wall on the title screen.
        /// </summary>
        static void HallScreen(Transform parent, Vector3 center, float width, float height, bool on = true)
        {
            Transform tv = Child(parent, "Büyük Ekran");
            Box("Çerçeve", tv, center + new Vector3(0, 0, 0.05f), new Vector3(width + 0.2f, height + 0.2f, 0.1f), M.gallery, collider: false);

            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "Ekran";
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.transform.SetParent(tv, false);
            screen.transform.SetPositionAndRotation(center + new Vector3(0, 0, 0.105f), Quaternion.Euler(0f, 180f, 0f));
            screen.transform.localScale = new Vector3(width, height, 1f);
            screen.GetComponent<MeshRenderer>().sharedMaterial = on ? ScreenMaterial() : LitMat("HQ_Screen_Off", Hex("232845"), 0.85f, 0.1f);
            NoShadows(screen);
            // (no thin LED strips along the frame: 2.5 cm emissive boxes break into blinking dashes from across the hall)
        }

        static Material ScreenMaterial()
        {
            Texture2D tex = ScreenTexture();
            Material mat = LitMat("HQ_Screen", Color.black, 0.6f);
            mat.SetTexture("_BaseMap", tex);
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", Color.white * 1.15f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return mat;
        }

        static Texture2D ScreenTexture()
        {
            const int W = 1024, H = 512;
            var px = new Color[W * H];
            Color cyan = new(0.35f, 0.9f, 1f);
            Color[] heroes = { HeroInfo.Color(HeroId.Ember), HeroInfo.Color(HeroId.Tide), HeroInfo.Color(HeroId.Grove), HeroInfo.Color(HeroId.Spark) };
            float[] levels = { 0.82f, 0.64f, 0.9f, 0.55f };

            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = y / (float)H; // 0 bottom .. 1 top
                Color c = Color.Lerp(new Color(0.01f, 0.03f, 0.07f), new Color(0.03f, 0.08f, 0.16f), v);
                // faint grid
                if (x % 32 == 0 || y % 32 == 0) c += cyan * 0.06f;

                // team emblem: glowing hexagon outline with an upward chevron
                var p = new Vector2(x - 250f, y - 270f);
                float hex = Mathf.Abs(HexSdf(p, 150f));
                c += cyan * Glow(hex, 7f, 22f);
                float chev = Mathf.Min(SegDist(p, new Vector2(-80, -40), new Vector2(0, 45)), SegDist(p, new Vector2(0, 45), new Vector2(80, -40)));
                c += cyan * Glow(chev, 11f, 26f);

                // title bar
                if (x > 470 && x < 980 && y > 410 && y < 446) c = Color.Lerp(c, cyan * 0.55f, 0.85f);
                // hero status rows: colored dot + level bar
                for (int i = 0; i < 4; i++)
                {
                    float cy = 350 - i * 64;
                    float dot = Vector2.Distance(new Vector2(x, y), new Vector2(505, cy));
                    c += heroes[i] * Glow(dot - 16f, 2f, 10f);
                    if (y > cy - 9 && y < cy + 9 && x > 545 && x < 975)
                    {
                        bool filled = x < 545 + 430 * levels[i];
                        c = Color.Lerp(c, heroes[i] * (filled ? 0.95f : 0.18f), 0.9f);
                    }
                }
                // signal trace along the bottom
                float wave = 70f + 18f * Mathf.Sin(x * 0.045f) + 9f * Mathf.Sin(x * 0.13f + 1.3f);
                c += cyan * Glow(Mathf.Abs(y - wave), 1.5f, 7f) * (x > 470 ? 1f : 0f);

                px[y * W + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(ScreenTexturePath));
            File.WriteAllBytes(ScreenTexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(ScreenTexturePath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ScreenTexturePath);
        }

        /// <summary>Solid core of width core, then a soft falloff over glow pixels.</summary>
        static float Glow(float dist, float core, float glow) =>
            dist <= core ? 1f : Mathf.Clamp01(1f - (dist - core) / glow) * 0.45f;

        static float HexSdf(Vector2 p, float r)
        {
            var k = new Vector3(-0.866025404f, 0.5f, 0.577350269f);
            p = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
            float d = Mathf.Min(k.x * p.x + k.y * p.y, 0f);
            p -= 2f * d * new Vector2(k.x, k.y);
            p -= new Vector2(Mathf.Clamp(p.x, -k.z * r, k.z * r), r);
            return p.magnitude * Mathf.Sign(p.y);
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
            return (pa - ba * h).magnitude;
        }
    }
}
