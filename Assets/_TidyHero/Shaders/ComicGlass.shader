// Comic-book glass: a light flat tint, the classic white diagonal glint streaks and a soft tinted rim at
// grazing angles (glass edges get no ink from the Comic Ink pass, which runs before transparents).
// No reflections and no specular: the city and the items behind it stay clearly readable.
//
// Glints:
// - _Mode 1, panes (facade / shaft): uv.x = pane coordinate (integer part = pane index), uv.y = height
//   in meters (BlockoutBuilder.ApplyPaneUv). Each pane gets a hashed pair of streaks (wide + thin).
// - _Mode 0, flat glass without UVs (shelves, table tops): streak pairs in cells of _GlintPeriod meters
//   on the object-space plane of each face (the pattern rides along with the object).
// - _Mode 2, round glass around the object's vertical pivot axis (capsules, elevator cab and doors, pods,
//   dome): the classic cartoon tube glint, two vertical stripes at a fixed place across the silhouette
//   as seen from the camera, so they stay put and clean on faceted meshes.
// Strength follows _TH_ComicAmount a little (the comic switch keeps a faint plain glass).
Shader "TidyHero/ComicGlass"
{
    Properties
    {
        _BaseColor ("Tint (rgb) and opacity (a)", Color) = (0.78, 0.9, 0.96, 0.08)
        _GlintColor ("Glint color", Color) = (1, 1, 1, 1)
        _GlintAlpha ("Glint opacity", Range(0, 1)) = 0.32
        _GlintPeriod ("Glint cell (m, flat glass without panes)", Float) = 1.3
        _GlintWidth ("Glint wide streak (m)", Float) = 0.16
        _BandAlpha ("Round glass stripe opacity", Range(0, 1)) = 0.28
        _RimColor ("Rim color", Color) = (0.36, 0.62, 0.78, 1)
        _RimAlpha ("Rim opacity", Range(0, 1)) = 0.22
        _Mode ("Mode: 0 flat, 1 panes (uv), 2 round", Float) = 0
        _PaneWidth ("Pane width (m)", Float) = 3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "ComicGlass"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _GlintColor;
                half _GlintAlpha;
                float _GlintPeriod;
                float _GlintWidth;
                half _BandAlpha;
                half4 _RimColor;
                half _RimAlpha;
                float _Mode;
                float _PaneWidth;
            CBUFFER_END
            float _TH_ComicAmount;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOSm : TEXCOORD2; // object space in meters (scale applied, rotation not)
                float3 normalOS : TEXCOORD3;
                float2 uv : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                o.positionOSm = v.positionOS.xyz * scale;
                o.normalOS = v.normalOS;
                o.uv = v.uv;
                return o;
            }

            float Hash11(float n) { return frac(sin(n * 127.1 + 311.7) * 43758.5453); }

            // 1 inside [a, a + w] along t, antialiased.
            float Band(float t, float a, float w)
            {
                float aa = max(fwidth(t), 1e-4);
                return saturate((t - a) / aa + 0.5) * saturate((a + w - t) / aa + 0.5);
            }

            // A wide + thin streak pair across a pane. q = diagonal coordinate in meters (0..span).
            float StreakPair(float q, float span, float width, float seed)
            {
                float h = Hash11(seed);
                float c = width + max(span - width * 3.8, 0.0) * Hash11(seed + 7.3);
                float s = Band(q, c, width);
                s = max(s, Band(q, c + width * 1.7, width * 0.35) * 0.85);
                s = max(s, Band(q, c + width * 2.6, width * 0.18) * 0.6 * step(0.8, h)); // a third hairline now and then
                return s * step(0.28, h);                      // some panes stay clear
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = abs(dot(n, v));

                float glint = 0;
                float glintAlpha = _GlintAlpha;
                if (_Mode > 1.5)
                {
                    // Round: position across the silhouette (-1 left edge .. +1 right edge) seen from the camera.
                    // "Right" as seen from the camera toward THIS object's axis, so an off-centre capsule keeps
                    // its stripes at the same place across its own silhouette.
                    float3 pivot = UNITY_MATRIX_M._m03_m13_m23;
                    float3 toAxis = pivot - _WorldSpaceCameraPos;
                    toAxis.y = 0;
                    float3 right = normalize(cross(float3(0, 1, 0), toAxis + float3(1e-4, 0, 0)));
                    float s = dot(i.positionWS - pivot, right) / max(length(i.positionOSm.xz), 0.05);
                    // One set toward the left edge (a wide and a thin stripe); the middle stays clear.
                    glint = Band(s, -0.66, 0.14) + Band(s, -0.45, 0.045) * 0.85;
                    // Only the near, outer skin: outward normal (away from the axis) that faces the camera.
                    // The inner wall and the far side seen through the glass would double every stripe.
                    glint *= step(0.0, dot(i.normalOS.xz, i.positionOSm.xz)) * step(0.0, dot(n, v)) * step(0.0, dot(i.positionWS - pivot, -toAxis));
                    glintAlpha = _BandAlpha;
                }
                else if (_Mode > 0.5)
                {
                    float pane = floor(i.uv.x);
                    // Diagonal rising to the left; the pair sits somewhere in the pane's middle band.
                    float q = frac(i.uv.x) * _PaneWidth + i.uv.y * 0.75;
                    glint = StreakPair(q - _PaneWidth * 0.3, _PaneWidth + 1.2, _GlintWidth, pane * 3.17 + 1.0);
                }
                else
                {
                    float3 no = abs(normalize(i.normalOS));
                    float3 p = i.positionOSm;
                    float2 ab = no.y >= no.x && no.y >= no.z ? p.xz : (no.x >= no.z ? p.zy : p.xy);
                    float q = ab.x + ab.y * 0.75;
                    float cell = floor(q / _GlintPeriod);
                    float local = q - cell * _GlintPeriod;
                    glint = StreakPair(local, _GlintPeriod, _GlintWidth, cell * 5.31 + 2.0);
                }
                glint = saturate(glint) * lerp(0.35, 1.0, saturate(_TH_ComicAmount));

                // Brightness follows the light around (dim at night / in a storm), never glows.
                half3 amb = SampleSH(n);
                half light = saturate(0.35 + 0.5 * dot(amb, half3(0.3, 0.59, 0.11)) + 0.25 * dot(_MainLightColor.rgb, half3(0.3, 0.59, 0.11)));

                float rim = pow(1.0 - ndv, 3.0) * _RimAlpha;
                half3 col = lerp(_BaseColor.rgb, _RimColor.rgb, saturate(rim * 3.0));
                half a = _BaseColor.a + rim;
                col = lerp(col, _GlintColor.rgb, saturate(glint));
                a = max(a, glint * glintAlpha);
                return half4(col * light, saturate(a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
