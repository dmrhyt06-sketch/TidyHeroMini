// Comic-book hatching overlay. Added as an EXTRA material on furniture and item renderers (never on
// walls, floors, glass or lights): it re-draws the same mesh and multiplies ink lines over it.
// Diagonal lines appear on the sides facing away from a fixed "comic key light" and on silhouette edges;
// the darkest parts get a second, crossing set of lines. The ink is a tinted, semi-transparent multiply
// (shades the color instead of blackening it) and fades out with distance.
//
// The lines are anchored to the OBJECT (triplanar on the object-space position), not to the screen:
// screen-space lines stayed still while the objects slid under them ("shower door") and made moirÃ© with
// small geometry. To keep a steady on-screen density at any distance, two octaves of the same line set
// are blended by their on-screen spacing (every other line of the fine octave is a line of the coarse one,
// so lines fade in/out instead of popping). Up close the hatching softens (_NearFade*) so a held item
// is shaded, not striped.
// Strength follows the global _TH_ComicAmount (ComicLook), so the comic switch turns it off too.
Shader "TidyHero/ComicHatch"
{
    Properties
    {
        _InkColor ("Ink (multiplied)", Color) = (0.34, 0.28, 0.46, 1)
        _InkOpacity ("Ink opacity", Range(0, 1)) = 0.5
        _Spacing ("Line spacing on screen (px at 1080p)", Float) = 9
        _LineWidth ("Line half-width (px at 1080p)", Float) = 0.75
        _BaseSpacing ("Base line spacing on the object (m)", Float) = 0.004
        _Strength ("Strength", Range(0, 1)) = 0.8
        _KeyDir ("Comic key light direction", Vector) = (-0.35, 0.85, -0.4, 0)
        _Threshold ("Shade where hatching starts", Range(0, 1)) = 0.4
        _Rim ("Edge hatching", Range(0, 1)) = 0.25
        _NearFadeEnd ("Softest hatching closer than (m)", Float) = 0.4
        _NearFadeStart ("Full hatching from (m)", Float) = 1.2
        _NearAmount ("Hatching left up close (0..1)", Range(0, 1)) = 0.35
        _FadeStart ("Fade out from (m)", Float) = 7
        _FadeEnd ("Fade out to (m)", Float) = 18
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+50" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "ComicHatch"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest LEqual
            Cull Back
            // Constant depth bias only: a slope-scaled factor grows huge at grazing angles and let the
            // ink lines of cabinets behind a wall show through it.
            Offset 0, -1
            Blend DstColor Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _InkColor;
                float _Spacing;
                float _LineWidth;
                float _BaseSpacing;
                half _Strength;
                float4 _KeyDir;
                half _Threshold;
                half _Rim;
                half _InkOpacity;
                float _NearFadeEnd;
                float _NearFadeStart;
                half _NearAmount;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END
            float _TH_ComicAmount;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                return o;
            }

            // Ink of one line set along coordinate t (object meters): lines at t = n * period, a constant
            // width in pixels, two octaves blended by the on-screen spacing.
            float OctaveLines(float t, float w, float targetPx, float halfWidthPx)
            {
                w = max(w, 1e-7);                                      // meters per pixel along t
                float lvl = log2(targetPx * w / _BaseSpacing);
                float k = floor(lvl);
                float f = lvl - k;
                float fine = _BaseSpacing * exp2(k);                   // on screen: targetPx/2 .. targetPx
                float coarse = fine * 2.0;                             // on screen: targetPx .. 2 * targetPx
                float dFine = abs(frac(t / fine + 0.5) - 0.5) * fine / w;       // distance to the line in px
                float dCoarse = abs(frac(t / coarse + 0.5) - 0.5) * coarse / w;
                float inkFine = 1.0 - smoothstep(halfWidthPx - 0.5, halfWidthPx + 0.5, dFine);
                float inkCoarse = 1.0 - smoothstep(halfWidthPx - 0.5, halfWidthPx + 0.5, dCoarse);
                return max(inkCoarse, inkFine * (1.0 - f));
            }

            // Main diagonal (and the crossing one) in one projection plane. The screen derivatives of the
            // object position are taken once, up front, in uniform control flow (derivatives inside a branch
            // or after an early return are undefined); each line coordinate's fwidth follows from them.
            struct PlaneT { float a, b, wa, wb; };
            PlaneT MakePlane(float2 p, float2 dx, float2 dy)
            {
                PlaneT o;
                o.a = (p.x + p.y) * 0.7071;
                o.b = (p.x - p.y) * 0.7071;
                o.wa = (abs(dx.x + dx.y) + abs(dy.x + dy.y)) * 0.7071;
                o.wb = (abs(dx.x - dx.y) + abs(dy.x - dy.y)) * 0.7071;
                return o;
            }
            float PlaneInk(PlaneT t, float targetPx, float halfWidthPx, float cross)
            {
                float ink = OctaveLines(t.a, t.wa, targetPx, halfWidthPx);
                if (cross > 0.0)
                    ink = max(ink, OctaveLines(t.b, t.wb, targetPx, halfWidthPx * 0.85) * cross);
                return ink;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionOS;
                float3 dpx = ddx(p), dpy = ddy(p);
                float3 n = normalize(i.normalWS);
                float3 toEye = GetWorldSpaceViewDir(i.positionWS);
                float dist = length(toEye);
                float3 v = toEye / max(dist, 1e-4);
                // Half-Lambert: a side face turned 90 degrees from the key gets light hatching, only the
                // faces turned fully away get the dense, crossed lines.
                float shade = 1.0 - (dot(n, normalize(_KeyDir.xyz)) * 0.5 + 0.5);   // 0 lit .. 1 away
                float rim = pow(1.0 - saturate(abs(dot(n, v))), 3.0) * _Rim;
                float amount = saturate((shade - _Threshold) / (1.0 - _Threshold)) + rim;
                // Far: lines merge into a flat dark tone (racks across a room read as black silhouettes).
                // Near: a held item or a rack in your face should be shaded, not striped.
                float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, dist);
                fade *= lerp(_NearAmount, 1.0, smoothstep(_NearFadeEnd, _NearFadeStart, dist));
                amount = saturate(amount) * _Strength * _TH_ComicAmount * fade;
                if (amount < 0.02) return half4(1, 1, 1, 1);

                float res = max(_ScreenParams.y / 1080.0, 0.5);
                float targetPx = _Spacing * res;
                float halfWidthPx = max(_LineWidth * res, 0.5) * (0.8 + 0.5 * amount);
                float cross = saturate((amount - 0.55) * 3.0);

                // Triplanar on the object-space position: the lines stick to the object when it (or the camera) moves.
                float3 an = abs(normalize(i.normalOS));
                float3 wgt = an * an; wgt *= wgt;
                wgt /= max(wgt.x + wgt.y + wgt.z, 1e-5);
                float ink = 0.0;
                if (wgt.x > 0.02) ink += PlaneInk(MakePlane(p.zy, dpx.zy, dpy.zy), targetPx, halfWidthPx, cross) * wgt.x;
                if (wgt.y > 0.02) ink += PlaneInk(MakePlane(p.xz, dpx.xz, dpy.xz), targetPx, halfWidthPx, cross) * wgt.y;
                if (wgt.z > 0.02) ink += PlaneInk(MakePlane(p.xy, dpx.xy, dpy.xy), targetPx, halfWidthPx, cross) * wgt.z;

                // Tinted, semi-transparent ink (multiplied): shades the surface color, never blackens it.
                return lerp(half4(1, 1, 1, 1), _InkColor, saturate(ink) * saturate(amount * 1.6) * _InkOpacity);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
