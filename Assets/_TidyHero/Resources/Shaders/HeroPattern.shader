// COLOUR-BLIND AID (Settings > COMFORT): URP Lit with a bold per-hero pattern in the albedo, so the five hero colours
// can be told apart by shape too (Ember diagonal stripes, Tide waves, Grove dots, Spark zigzag, Team hexagon outlines).
// Only used while the aid is ON: Tidy/ColorBlindAid swaps runtime copies of the shared Hero_* (item bodies, rack accent
// bands) and Fixture_Trim_* materials onto this shader; OFF = the original URP Lit materials, untouched.
//
// - The hero is read from the HUE of _BaseColor (no extra material data, so the material CBUFFER stays URP Lit's and the
//   SRP batcher keeps batching; TidyItem's highlight / dim tints keep the hue).
// - Two-tone, never ink: dark marks (x0.3) with a light rim on light colours; light marks with a dark rim on Team violet.
// - Object space, triplanar (never screen space: see ComicHatch). Like ComicHatch, the cell size steps by octaves of
//   its on-screen size (short cross-fade), so the cells stay 20-40 px wide at any distance and item size (held view
//   models, the heap, racks across the room, album thumbnails). Cells are 2-4x the hatch spacing and filled shapes /
//   broad bands, so they never read as (or moire with) the hatch lines.
Shader "TidyHero/HeroPattern"
{
    Properties
    {
        _WorkflowMode("WorkflowMode", Float) = 1.0
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}
        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0
        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}
        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        _QueueOffset("Queue offset", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment HeroPatternFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            // The pattern needs the fragment's position in every variant.
            #ifndef REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            float _TH_HeroPatternStrength;   // global, set by ColorBlindAid (1 = full pattern)

            static const float CellPx = 40.0;        // cell size on screen (px at 1080p): one octave covers CellPx/2 .. CellPx
            static const float BaseCell = 0.004;     // smallest cell on the object (m)
            static const float RimWidth = 0.07;      // contrasting edge round each mark (cell units, ~2-3 px)

            // Hero from hue: 0 Ember (red-orange), 1 Tide (blue), 2 Grove (green), 3 Spark (yellow), 4 Team (violet).
            int HeroKind(half3 c)
            {
                float mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
                float d = max(mx - mn, 1e-4);
                float h;
                if (mx == c.r) h = (c.g - c.b) / d;
                else if (mx == c.g) h = 2.0 + (c.b - c.r) / d;
                else h = 4.0 + (c.r - c.g) / d;
                h = frac(h / 6.0 + 1.0) * 360.0;
                if (h < 32.0 || h >= 330.0) return 0;
                if (h < 75.0) return 3;
                if (h < 170.0) return 2;
                if (h < 248.0) return 1;
                return 4;
            }

            // Nearest centre of a hex lattice (neighbours 1 apart; rows 0.866 apart, every other row shifted half a cell).
            float2 HexLocal(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float2 a = (frac(p / s) - 0.5) * s;
                float2 b = (frac((p - float2(0.5, 0.8660254)) / s) - 0.5) * s;
                return dot(a, a) < dot(b, b) ? a : b;
            }

            // Signed distance to the hero's mark in cell units (< 0 inside); aaScale widens the anti-aliasing on wavy shapes.
            float PatternSd(int kind, float2 p, out float aaScale)
            {
                aaScale = 1.0;
                if (kind == 0)          // Ember: broad diagonal stripes (against the hatch's main diagonal)
                    return abs(frac((p.x - p.y) * 0.7071068) - 0.5) - 0.25;
                if (kind == 1)          // Tide: waves
                {
                    aaScale = 1.8;
                    return abs(frac(p.y + 0.22 * sin(p.x * 6.2831853)) - 0.5) - 0.19;
                }
                if (kind == 2)          // Grove: big dots on a hex lattice
                    return length(HexLocal(p)) - 0.3;
                if (kind == 3)          // Spark: zigzag bands
                {
                    aaScale = 1.6;
                    return abs(frac(p.y + abs(frac(p.x) - 0.5) * 1.1) - 0.5) - 0.19;
                }
                float2 v = abs(HexLocal(p));                                  // Team: honeycomb outlines
                return (0.5 - max(v.y, dot(v, float2(0.8660254, 0.5)))) - 0.1;
            }

            // x = mark, y = its contrasting rim.
            float2 MarkAndRim(int kind, float2 p, float aa)
            {
                float s;
                float sd = PatternSd(kind, p, s);
                aa *= s;
                float mark = 1.0 - smoothstep(-aa, aa, sd);
                float rim = (1.0 - smoothstep(RimWidth - aa, RimWidth + aa, sd)) - mark;
                return float2(mark, rim);
            }

            // One projection plane. One octave at a time (cells CellPx/2 .. CellPx on screen); only the last 20 % of an octave
            // cross-fades into the next, so marks stay crisp instead of two half-strength patterns over each other.
            float2 PlaneMask(int kind, float2 q, float2 dx, float2 dy, float targetPx)
            {
                float w = max(max(length(float2(dx.x, dy.x)), length(float2(dx.y, dy.y))), 1e-7);   // m per px
                float lvl = log2(targetPx * w / BaseCell);
                float k = floor(lvl), f = lvl - k;
                float fine = BaseCell * exp2(k);
                float coarse = fine * 2.0;
                float2 mFine = MarkAndRim(kind, q / fine, 0.6 * w / fine);
                float2 mCoarse = MarkAndRim(kind, q / coarse, 0.6 * w / coarse);
                return lerp(mFine, mCoarse, smoothstep(0.8, 1.0, f));
            }

            half3 ApplyHeroPattern(half3 albedo, float3 positionWS, float3 normalWS)
            {
                float3 p = TransformWorldToObject(positionWS);
                float3 dpx = ddx(p), dpy = ddy(p);   // uniform control flow
                float3 n = normalize(TransformWorldToObjectDir(normalWS));
                float3 wgt = n * n; wgt *= wgt; wgt *= wgt;   // sharp triplanar: little blending between projections
                wgt /= max(wgt.x + wgt.y + wgt.z, 1e-5);

                int kind = HeroKind(_BaseColor.rgb);
                float res = max(_ScreenParams.y / 1080.0, 0.25);
                float targetPx = CellPx * res;
                float2 m = PlaneMask(kind, p.zy, dpx.zy, dpy.zy, targetPx) * wgt.x
                         + PlaneMask(kind, p.xz, dpx.xz, dpy.xz, targetPx) * wgt.y
                         + PlaneMask(kind, p.xy, dpx.xy, dpy.xy, targetPx) * wgt.z;
                m = saturate(m) * _TH_HeroPatternStrength;

                // Two-tone, never ink: marks are a dark shade of the colour with a light rim (on the dark violet: light marks,
                // dark rim). Linear albedo: x0.3 = ~58 % in sRGB, x3.5 on the violet = ~1.75x lighter.
                half lum = dot(albedo, half3(0.2126, 0.7152, 0.0722));
                bool darkHue = lum < 0.12;
                half3 markCol = darkHue ? min(albedo * 3.5 + 0.03, 1.0) : albedo * 0.3;
                half3 rimCol = darkHue ? albedo * 0.45 : min(albedo * 1.45 + 0.03, 1.0);
                half3 c = lerp(albedo, rimCol, m.y);
                return lerp(c, markCol, m.x);
            }
            void HeroPatternFragment(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData;
                InitializeStandardLitSurfaceData(input.uv, surfaceData);
                surfaceData.albedo = ApplyHeroPattern(surfaceData.albedo, input.positionWS, input.normalWS);

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);
                SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));
            #if defined(_DBUFFER)
                ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
            #endif
                InitializeBakedGIData(input, inputData);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent());
                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _NORMALMAP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
