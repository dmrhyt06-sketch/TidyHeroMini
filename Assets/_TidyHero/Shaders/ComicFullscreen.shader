// Gentle comic-book look as a URP full-screen pass (runs before post-processing).
// Designed to be easy on the eyes:
// - thin, soft, warm-brown ink lines (never pure black), scaled to resolution
// - two kinds of near lines:
//     SILHOUETTES (depth jumps): drawn only on the FAR side of the jump, so a thin part (bow string, rod,
//       strap) keeps its own color with a line along it instead of turning solid ink; planar-safe test
//       (second difference), so floors at grazing angles stay clean; also drawn against the sky.
//     CREASES (normal jumps inside one surface): only sharp ones (> ~50 deg), lighter than silhouettes,
//       and faded out beyond a few meters, where bevels, rivets and grip wraps of small items would
//       otherwise turn into a dense, crawling mesh of lines.
// - two ink zones:
//     NEAR (interior, up to ~90 m): silhouettes on everything, creases close by
//     FAR  (the city outside): only building silhouettes and corners, softer, with higher thresholds;
//          street-level clutter (cars, trees, sidewalks) is ignored so nothing small "crawls" while moving,
//          and the ink fades toward the fog color with distance (comic-style atmospheric perspective)
// - soft cel banding (smooth band edges, only partly applied) instead of harsh posterization; the bands
//   are cut in perceptual (gamma) space: cut in linear HDR space, the lowest band covered most mid-tones
//   and crushed them toward black (a muddy, dark, high-contrast image)
// - optional screen-space halftone in deep shadows, OFF by default (screen-locked patterns can cause
//   a "shower-door" effect that some players find uncomfortable)
// The global _TH_ComicAmount (0..1, set by ComicLook) blends the whole effect in or out.
Shader "TidyHero/ComicFullscreen"
{
    Properties
    {
        [Header(Near ink)]
        _InkColor ("Ink Color", Color) = (0.14, 0.1, 0.08, 1)
        _InkOpacity ("Silhouette Ink Opacity", Range(0, 1)) = 0.85
        _LineWidth ("Line Width (px @1080p, from 6 m)", Range(0.5, 4)) = 1.8
        _LineWidthNear ("Line Width (px @1080p, within 1 m)", Range(0.5, 4)) = 2.6
        _DepthThreshold ("Depth Edge Threshold", Range(0.001, 0.2)) = 0.02
        _CreaseOpacity ("Crease Ink Opacity", Range(0, 1)) = 0.45
        _NormalThreshold ("Crease Threshold (normal delta)", Range(0.05, 1.5)) = 0.75
        _CreaseFadeStart ("Creases Fade From (m)", Float) = 2.5
        _CreaseFadeEnd ("Creases Gone At (m)", Float) = 7
        _FadeStart ("Near→Far Blend Start (m)", Float) = 18
        _FadeEnd ("Near→Far Blend End (m)", Float) = 90

        [Header(Far ink for the city)]
        _FarInkOpacity ("Far Ink Opacity", Range(0, 1)) = 0.6
        _FarLineWidth ("Far Line Width (px @1080p)", Range(0.5, 3)) = 1.3
        _FarDepthThreshold ("Far Depth Edge Threshold", Range(0.001, 0.3)) = 0.05
        _FarNormalThreshold ("Far Normal Edge Threshold", Range(0.05, 1.5)) = 0.6
        _FarFadeEnd ("Far Ink Fade End (m)", Float) = 1500
        _FarFogTint ("Far Ink Fog Tint", Range(0, 1)) = 0.65
        _StreetLevel ("Street Level (world Y)", Float) = -170
        _StreetIgnore ("Ignore Below Street + (m)", Float) = 9

        [Header(Color)]
        _Bands ("Cel Bands", Range(2, 8)) = 4
        _CelStrength ("Cel Strength", Range(0, 1)) = 0.3
        _FarCelStrength ("Far Cel Strength", Range(0, 1)) = 0.5
        _Saturation ("Saturation", Range(0.5, 1.5)) = 1.08
        _HalftoneStrength ("Halftone Strength (0 = off)", Range(0, 0.5)) = 0
        _HalftoneSize ("Halftone Cell (px @1080p)", Range(3, 16)) = 7
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "ComicInk"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _InkColor;
            float _InkOpacity, _LineWidth, _LineWidthNear, _DepthThreshold, _CreaseOpacity, _NormalThreshold, _CreaseFadeStart, _CreaseFadeEnd;
            float _FadeStart, _FadeEnd;
            float _FarInkOpacity, _FarLineWidth, _FarDepthThreshold, _FarNormalThreshold, _FarFadeEnd, _FarFogTint;
            float _StreetLevel, _StreetIgnore;
            float _Bands, _CelStrength, _FarCelStrength, _Saturation, _HalftoneStrength, _HalftoneSize;
            float _TH_ComicAmount;
            // Super Vision (HeroPowers.Vision.cs): 0..1 X-ray grade, a scan ring (xyz = origin, w = radius) and its strength.
            float _TH_XRay, _TH_XRayPulseAmt;
            float4 _TH_XRayPulse, _TH_XRayTint, _TH_XRayInk;

            static const float SkyDepth = 1e5;

            // X-ray grade (comic "x-ray panel"): colors drained most of the way toward a cool blue at the SAME perceptual
            // value (never near-black, never neon), silhouettes bolder in navy ink, faint world-anchored scanlines (never
            // screen-locked), a soft darker vignette, and the scan ring: a crisp bright leading edge with an ink line, then
            // a fading cool wake (world space, so it never swims with the camera).
            float3 XRayGrade(float3 col, float2 uv, float raw, bool sky, float silhouette, float depth)
            {
                // The item in the hands (a view model within ~0.3 m of the eye) keeps its colors: what you hold vs. where it goes.
                if (!sky && depth < 0.45) return col;
                float lum = dot(col, float3(0.2126, 0.7152, 0.0722));
                float p = sqrt(saturate(lum));                                   // perceptual
                float tintLum = max(dot(_TH_XRayTint.rgb, float3(0.2126, 0.7152, 0.0722)), 0.05);
                float v = lerp(p, 0.52, 0.08);                                   // a touch flatter
                float3 cool = _TH_XRayTint.rgb / tintLum * (v * v);              // same value, cool hue
                float3 graded = lerp(col, cool, 0.76);
                graded = lerp(graded, _TH_XRayInk.rgb, saturate(silhouette * 0.7));

                // Vignette: the periphery a little darker and bluer, so the view reads as "looking through".
                float2 c = (uv - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                float vig = smoothstep(0.35, 0.95, length(c));
                graded = lerp(graded, _TH_XRayInk.rgb * 1.6, vig * 0.32);

                if (!sky)
                {
                    float3 wp = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                    // Scanlines along world height (12 cm), faded out where they would get finer than ~2 px.
                    float s = wp.y / 0.12;
                    float fw = fwidth(s);
                    float scanLine = smoothstep(0.6 - fw, 0.85 + fw, abs(frac(s) - 0.5) * 2.0) * saturate(1.0 - fw * 1.5);
                    graded = lerp(graded, _TH_XRayInk.rgb * 1.5, scanLine * 0.11);

                    if (_TH_XRayPulseAmt > 0.001)
                    {
                        float d = length(wp.xz - _TH_XRayPulse.xz);
                        float ahead = d - _TH_XRayPulse.w;                   // > 0: not reached yet
                        float w = max(0.35, depth * 0.02);                  // stays a few pixels wide far away
                        float edge = 1.0 - smoothstep(0.0, w, abs(ahead + w));        // bright band just behind the front
                        float front = 1.0 - smoothstep(0.0, w * 0.45, abs(ahead));    // ink line at the very front
                        float wake = saturate(1.0 + ahead / 4.5) * step(ahead, 0.0);  // fades over 4.5 m behind it
                        float amt = _TH_XRayPulseAmt;
                        graded = lerp(graded, _TH_XRayTint.rgb * 1.25, wake * 0.35 * amt);
                        graded = lerp(graded, float3(0.92, 0.97, 1.0), edge * 0.9 * amt);
                        graded = lerp(graded, _TH_XRayInk.rgb, front * 0.85 * amt);
                    }
                }
                return lerp(col, graded, _TH_XRay);
            }
            bool IsSky(float rawDepth)
            {
            #if UNITY_REVERSED_Z
                return rawDepth <= 1e-6;
            #else
                return rawDepth >= 1.0 - 1e-6;
            #endif
            }

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            float EyeDepthOrSky(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                return IsSky(raw) ? SkyDepth : LinearEyeDepth(raw, _ZBufferParams);
            }

            // FAR zone (the city): Roberts cross on depth (relative) and on normals, both sides of an edge.
            // Returns (relative depth delta, normal delta).
            float2 EdgeDeltas(float2 uv, float centerDepth, float widthPx)
            {
                float2 texel = 1.0 / _ScreenParams.xy;
                float2 o = texel * widthPx * max(_ScreenParams.y / 1080.0, 0.5);

                float d1 = EyeDepth(uv + float2(-o.x, -o.y));
                float d2 = EyeDepth(uv + float2( o.x,  o.y));
                float d3 = EyeDepth(uv + float2( o.x, -o.y));
                float d4 = EyeDepth(uv + float2(-o.x,  o.y));
                float depthDelta = sqrt((d1 - d2) * (d1 - d2) + (d3 - d4) * (d3 - d4)) / max(centerDepth, 0.1);

                float3 n1 = SampleSceneNormals(uv + float2(-o.x, -o.y));
                float3 n2 = SampleSceneNormals(uv + float2( o.x,  o.y));
                float3 n3 = SampleSceneNormals(uv + float2( o.x, -o.y));
                float3 n4 = SampleSceneNormals(uv + float2(-o.x,  o.y));
                float normalDelta = sqrt(dot(n1 - n2, n1 - n2) + dot(n3 - n4, n3 - n4));
                return float2(depthDelta, normalDelta);
            }

            float EdgeFrom(float2 deltas, float depthThreshold, float normalThreshold)
            {
                float depthEdge = smoothstep(depthThreshold, depthThreshold * 2.5, deltas.x);
                float normalEdge = smoothstep(normalThreshold, normalThreshold * 2.0, deltas.y);
                return max(depthEdge, normalEdge);
            }

            // NEAR zone. Returns (silhouette, crease), both 0..1; nearest = the closest sampled depth.
            float2 NearEdges(float2 uv, float centerDepth, bool centerSky, float widthPx, out float nearest)
            {
                float2 texel = 1.0 / _ScreenParams.xy;
                float2 o = texel * widthPx * max(_ScreenParams.y / 1080.0, 0.5);
                float2 uv1 = uv + float2(-o.x, -o.y), uv2 = uv + float2(o.x, o.y);
                float2 uv3 = uv + float2(o.x, -o.y), uv4 = uv + float2(-o.x, o.y);

                float d1 = EyeDepthOrSky(uv1), d2 = EyeDepthOrSky(uv2), d3 = EyeDepthOrSky(uv3), d4 = EyeDepthOrSky(uv4);
                // Inner ring (axis-aligned, 0.7x): pixels right at the edge get both rings, pixels further out
                // only the outer one, so the line has a soft, anti-aliased falloff instead of a hard 1-px step.
                float2 oi = o * 0.7;
                float d5 = EyeDepthOrSky(uv + float2(-oi.x, 0)), d6 = EyeDepthOrSky(uv + float2(oi.x, 0));
                float d7 = EyeDepthOrSky(uv + float2(0, -oi.y)), d8 = EyeDepthOrSky(uv + float2(0, oi.y));
                nearest = min(min(min(d1, d2), min(d3, d4)), min(min(d5, d6), min(d7, d8)));
                float farthest = max(max(d1, d2), max(d3, d4));
                float scale = max(min(centerDepth, nearest), 0.1);

                // Silhouette on the FAR side only: the center lies behind the middle of an opposite pair
                // (second difference; ~0 on any plane, so sloped floors don't get false lines).
                float jumpOuter = max(centerDepth - 0.5 * (d1 + d2), centerDepth - 0.5 * (d3 + d4)) / scale;
                float jumpInner = max(centerDepth - 0.5 * (d5 + d6), centerDepth - 0.5 * (d7 + d8)) / scale;
                float silhouette = 0.4 * smoothstep(_DepthThreshold, _DepthThreshold * 2.5, jumpOuter)
                                 + 0.6 * smoothstep(_DepthThreshold, _DepthThreshold * 2.5, jumpInner);
                if (centerSky) return float2(silhouette, 0.0);

                // Creases: sharp normal changes inside one surface (depth coherent across the samples).
                // (half the offset: the Roberts pair straddles the crease, so this already gives a ~line-width stroke)
                float2 on = o * 0.5;
                float3 n1 = SampleSceneNormals(uv + float2(-on.x, -on.y)), n2 = SampleSceneNormals(uv + float2(on.x, on.y));
                float3 n3 = SampleSceneNormals(uv + float2(on.x, -on.y)), n4 = SampleSceneNormals(uv + float2(-on.x, on.y));
                float normalDelta = sqrt(dot(n1 - n2, n1 - n2) + dot(n3 - n4, n3 - n4));
                float spread = (max(farthest, centerDepth) - min(nearest, centerDepth)) / scale;
                float coherent = 1.0 - smoothstep(_DepthThreshold * 0.5, _DepthThreshold * 1.5, spread);
                float crease = smoothstep(_NormalThreshold, _NormalThreshold + 0.5, normalDelta) * coherent;
                return float2(silhouette, crease);
            }

            // Soft cel bands cut in perceptual space (sqrt ~ gamma 2): even steps from dark to light.
            float3 SoftCel(float3 col, float strength)
            {
                float lum = dot(col, float3(0.2126, 0.7152, 0.0722));
                if (lum <= 1e-4 || lum >= 1.0) return col;
                float perceptual = sqrt(lum);
                float scaled = perceptual * _Bands;
                float bandP = (floor(scaled) + smoothstep(0.3, 0.7, frac(scaled))) / _Bands; // smooth band edges
                float ratio = (bandP * bandP) / lum;
                return col * lerp(1.0, ratio, strength);
            }

            float Halftone(float2 pixel, float lum)
            {
                float cell = _HalftoneSize * max(_ScreenParams.y / 1080.0, 0.5);
                float2 p = float2(pixel.x + pixel.y, pixel.y - pixel.x) * 0.7071 / cell; // 45° grid
                float2 f = frac(p) - 0.5;
                float darkness = saturate(1.0 - lum / 0.35); // only in deep shadows
                float radius = sqrt(darkness) * 0.5;
                float dotMask = 1.0 - smoothstep(radius - 0.08, radius + 0.08, length(f));
                return dotMask * darkness;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float3 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                if (_TH_ComicAmount <= 0.001 && _TH_XRay <= 0.001) return half4(src, 1);

                float raw = SampleSceneDepth(uv);
                bool sky = IsSky(raw);
                float depth = sky ? SkyDepth : LinearEyeDepth(raw, _ZBufferParams);

                float nearest;
                // Lines a little bolder on near things (held items, a rack in front of you), thinner further away.
                float widthPx = lerp(_LineWidthNear, _LineWidth, smoothstep(1.0, 6.0, depth));
                float2 nearE = NearEdges(uv, depth, sky, widthPx, nearest);
                float zoneDepth = min(depth, nearest);
                float farWeight = smoothstep(_FadeStart, _FadeEnd, zoneDepth); // 0 = interior, 1 = city
                float nearWeight = 1.0 - farWeight;

                // Sky: only the outline of near things against it (dome frame, window mullions).
                if (sky)
                {
                    float skyInk = nearE.x * nearWeight * _InkOpacity * _TH_ComicAmount;
                    float3 skyCol = lerp(src, _InkColor.rgb, skyInk);
                    if (_TH_XRay > 0.001) skyCol = XRayGrade(skyCol, uv, raw, true, nearE.x * nearWeight, depth);
                    return half4(skyCol, 1);
                }

                float3 col = SoftCel(src, lerp(_CelStrength, _FarCelStrength, farWeight));
                float lum = dot(col, float3(0.2126, 0.7152, 0.0722));
                col = lerp(lum.xxx, col, _Saturation);

                if (_HalftoneStrength > 0.0)
                    col *= 1.0 - Halftone(uv * _ScreenParams.xy, lum) * _HalftoneStrength * nearWeight;

                // Near zone: silhouettes on everything, creases only close by (small parts further away would
                // become a dense mesh of lines).
                float creaseFade = 1.0 - smoothstep(_CreaseFadeStart, _CreaseFadeEnd, depth);
                float nearEdge = max(nearE.x * _InkOpacity, nearE.y * _CreaseOpacity * creaseFade) * nearWeight;

                // Far zone: only big shapes above street level, fading into the haze.
                float farEdge = 0.0;
                float3 farInk = _InkColor.rgb;
                if (farWeight > 0.001)
                {
                    float3 worldPos = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                    float aboveStreet = smoothstep(_StreetLevel + _StreetIgnore, _StreetLevel + _StreetIgnore + 6.0, worldPos.y);
                    float distanceFade = 1.0 - smoothstep(_FadeEnd, _FarFadeEnd, depth);
                    float2 deltas = EdgeDeltas(uv, depth, _FarLineWidth);
                    farEdge = EdgeFrom(deltas, _FarDepthThreshold, _FarNormalThreshold) * farWeight * aboveStreet * distanceFade * _FarInkOpacity;
                    float haze = saturate(depth / _FarFadeEnd) * _FarFogTint;
                    farInk = lerp(_InkColor.rgb, unity_FogColor.rgb * 0.75, haze);
                }

                col = lerp(col, farInk, farEdge);
                col = lerp(col, _InkColor.rgb, nearEdge);

                float3 outCol = lerp(src, col, _TH_ComicAmount);
                if (_TH_XRay > 0.001) outCol = XRayGrade(outCol, uv, raw, false, nearE.x * nearWeight, depth);
                return half4(outCol, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
