// Title logo (UI): the artwork unchanged, with the same comic treatment as the models on top: an ink outline round the
// silhouette, thin ink lines round the letter faces, and tinted diagonal hatching (one direction only) on the shaded sides:
// the extrusions and cast shadows lower right of every letter, the art's own dark parts, the plate's lower right rim. The
// faces themselves stay clean (hatching inside the letter strokes broke into dashes that read as stitches). Everything is anchored to the logo's own pixels, so nothing crawls while it moves or pops in, and every
// lookup reads the mip that matches the screen size (needs mipmaps), so nothing turns jagged when it is drawn small.
// Art (TidyHeroLogo.png, round 35): white "TIDY" + yellow "HERO" faces on a red shield plate + cape inside a blue rim, a navy
// subtitle ribbon with white letters, yellow trim and pink ends (the ribbon letters / trim count as faces too). The faces are
// told from the rest by being bright in BOTH red and green (linear): white ~0.8/0.8, yellow ~1/0.4-0.65; the grey and
// orange extrusions, the red plate, the cape highlights and the blue rim all fail one of the two. Ink is a multiply, like
// ComicHatch, so the colors stay readable; _TH_ComicAmount fades all of it (0 = the plain artwork).
Shader "TidyHero/ComicLogo"
{
    Properties
    {
        [PerRendererData] _MainTex ("Logo", 2D) = "white" {}
        _InkColor ("Hatch ink (multiplied)", Color) = (0.30, 0.16, 0.36, 1)
        _LineColor ("Outline ink", Color) = (0.07, 0.04, 0.13, 1)
        _HatchOpacity ("Hatch opacity", Range(0, 1)) = 0.62
        _Spacing ("Hatch spacing (logo px)", Float) = 22
        _HalfWidth ("Hatch half width (logo px)", Float) = 3.2
        _Outline ("Outline (logo px)", Float) = 13
        _Inner ("Letter ink line (logo px)", Float) = 3.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half4 _InkColor, _LineColor;
            float _HatchOpacity, _Spacing, _HalfWidth, _Outline, _Inner;
            float _TH_ComicAmount;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            // Letter face (white or yellow): bright red AND bright green.
            float FaceOf(half4 t)
            {
                return smoothstep(0.55, 0.75, t.r) * smoothstep(0.22, 0.32, t.g) * t.a;
            }

            float Face(float2 uv, float lod)
            {
                return FaceOf(tex2Dlod(_MainTex, float4(uv, 0, lod)));
            }

            float Lines(float t, float halfWidth)
            {
                float w = max(fwidth(t), 1e-4);
                float d = abs(frac(t / _Spacing + 0.5) - 0.5) * _Spacing;
                return 1.0 - smoothstep(halfWidth - w * 0.7, halfWidth + w * 0.7, d);
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 px = _MainTex_TexelSize.xy;
                half4 art = tex2D(_MainTex, i.uv);
                float2 p = i.uv * _MainTex_TexelSize.zw;
                float2 fw = fwidth(p);
                float lod = max(0.0, log2(max(fw.x, fw.y))); // logo pixels per screen pixel: no jagged ink when minified

                // Outer ink line (dilated silhouette) and the faces' thin ink line.
                float grow = art.a;
                float lo = 1.0, hi = 0.0;
                [unroll] for (int k = 0; k < 16; k++)
                {
                    float a = k * 0.39269908;
                    float2 dir = float2(cos(a), sin(a));
                    grow = max(grow, tex2Dlod(_MainTex, float4(i.uv + dir * _Outline * px, 0, lod)).a);
                    if ((k & 1) == 0)
                    {
                        float m = Face(i.uv + dir * _Inner * px, lod);
                        lo = min(lo, m);
                        hi = max(hi, m);
                    }
                }
                half4 artL = tex2Dlod(_MainTex, float4(i.uv, 0, lod));
                float face = FaceOf(artL);
                // the line sits outside the face, so no letter gets thinner
                float edge = saturate(hi - lo) * (1.0 - face) * art.a;

                // Shaded side of every letter: what lies just lower right of a face (its extrusion and the shadow it
                // casts on the plate) = a face sampled toward the upper-left key light. The faces themselves stay clean
                // (hatching inside their narrow strokes broke into short dashes that read as stitches).
                float2 ul = float2(-0.7071, 0.7071) * px;     // uv y is up
                float slod = lod + 2.0;             // thin highlights (cape) blur away, letter strokes don't
                float cast = max(max(Face(i.uv + ul * 14.0, slod), Face(i.uv + ul * 28.0, slod)), Face(i.uv + ul * 42.0, slod));
                // A faint cel light on the upper left edges of the faces (a face below right of here = lit edge).
                float lit = face * (1.0 - Face(i.uv - ul * 10.0, slod));

                float fade = saturate(_TH_ComicAmount);
                // Off the faces: the extrusions and cast shadows, the art's own dark parts (the shadows on the plate,
                // the navy lower rim) and the plate's lower right rim.
                float value = max(artL.r, max(artL.g, artL.b));
                float shade = 1.0 - smoothstep(0.07, 0.34, value);
                float rim = 1.0 - tex2Dlod(_MainTex, float4(i.uv - ul * 26.0, 0, 2.7)).a;
                float amount = (1.0 - face) * max(cast, max(shade * 0.85, saturate(rim) * 0.7));

                float ink = Lines(p.x * 0.7071 + p.y * 0.7071, _HalfWidth * (0.35 + 0.9 * amount));
                half3 c = art.rgb;
                c = lerp(c, c * _InkColor.rgb, saturate(ink * saturate(amount * 1.8)) * _HatchOpacity * fade);
                c += c * lit * 0.08 * fade;
                c = lerp(c, _LineColor.rgb, edge * 0.85 * fade);

                float outline = saturate(grow) * fade;
                half3 col = lerp(_LineColor.rgb, c, art.a);
                float alpha = max(art.a, outline) * i.color.a;
                col = lerp(c, col, fade) * i.color.rgb;
                return half4(col * alpha, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
