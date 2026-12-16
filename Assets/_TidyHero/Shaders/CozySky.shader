// Procedural sunny sky with soft, drifting, partly-cloudy coverage.
// Sun direction/color come from SkySunSync (globals _TH_SunDir / _TH_SunColor).
Shader "TidyHero/CozySky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.30, 0.53, 0.86, 1)
        _HorizonColor ("Horizon", Color) = (0.78, 0.87, 0.96, 1)
        _GroundColor ("Below Horizon", Color) = (0.66, 0.70, 0.74, 1)
        _SunSize ("Sun Size", Range(0.0005, 0.05)) = 0.0025
        _SunGlow ("Sun Glow", Range(0, 4)) = 1.2
        _CloudColor ("Cloud Lit", Color) = (1, 0.98, 0.95, 1)
        _CloudShadeColor ("Cloud Shade", Color) = (0.74, 0.79, 0.88, 1)
        _CloudCoverage ("Cloud Coverage (lower = more)", Range(0, 1)) = 0.52
        _CloudSoftness ("Cloud Softness", Range(0.01, 0.5)) = 0.16
        _CloudScale ("Cloud Scale", Float) = 1.3
        _CloudSpeed ("Cloud Speed (xy)", Vector) = (0.006, 0.002, 0, 0)

        [Header(Cloud motion from the noise texture)]
        [NoScaleOffset] _CloudNoise ("Cloud Noise (RG warp, B billow, A detail)", 2D) = "gray" {}
        _WarpStrength ("Warp Strength", Range(0, 1.5)) = 0.45
        _WarpScale ("Warp Scale", Range(0.05, 2)) = 0.28
        _WarpSpeed ("Warp Speed", Range(0, 0.1)) = 0.005
        _BillowStrength ("Billow Strength", Range(0, 1)) = 0.3
        _DetailStrength ("Edge Detail Strength", Range(0, 1)) = 0.12
        _DetailScale ("Edge Detail Scale", Range(0.5, 8)) = 1.6

        [Header(Comic look blended in by the global TH ComicAmount)]
        _SkyBands ("Sky Bands", Range(2, 10)) = 5
        _SkyBandStrength ("Sky Band Strength", Range(0, 1)) = 0.7
        _ComicSunRadius ("Comic Sun Radius (rad)", Range(0.01, 0.08)) = 0.032
        _CloudInkWidth ("Cloud Ink Width (px)", Range(0.5, 4)) = 1.6
        _CloudInkOpacity ("Cloud Ink Opacity", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                float _SunSize;
                float _SunGlow;
                half4 _CloudColor;
                half4 _CloudShadeColor;
                float _CloudCoverage;
                float _CloudSoftness;
                float _CloudScale;
                float4 _CloudSpeed;
                float _SkyBands;
                float _SkyBandStrength;
                float _ComicSunRadius;
                float _CloudInkWidth;
                float _CloudInkOpacity;
                float _WarpStrength;
                float _WarpScale;
                float _WarpSpeed;
                float _BillowStrength;
                float _DetailStrength;
                float _DetailScale;
            CBUFFER_END

            TEXTURE2D(_CloudNoise);
            SAMPLER(sampler_CloudNoise);

            float4 _TH_SunDir;
            float4 _TH_SunColor;
            float _TH_ComicAmount; // set by ComicLook (0 = painted sky, 1 = comic sky)

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float sum = 0.0, amp = 0.5;
                [unroll] for (int i = 0; i < 5; i++)
                {
                    sum += valueNoise(p) * amp;
                    p = p * 2.03 + float2(17.1, 9.2);
                    amp *= 0.5;
                }
                return sum;
            }

            // Anti-aliased banding: flat steps whose edges are exactly ~1 px wide on screen,
            // so they never shimmer or crawl as clouds drift or the camera turns.
            float BandAA(float x, float bands)
            {
                float f = x * bands;
                float i = floor(f);
                float w = max(fwidth(f), 1e-4) * 1.2;
                return (i + smoothstep(1.0 - w, 1.0, f - i)) / bands;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;

                float3 sunDir = _TH_SunDir.xyz;
                if (dot(sunDir, sunDir) < 1e-4) sunDir = normalize(float3(0.3, 0.55, -0.6));
                sunDir = normalize(sunDir);
                float3 sunColor = _TH_SunColor.a > 0.0 ? _TH_SunColor.rgb : float3(1.0, 0.95, 0.85);
                float sd = dot(d, sunDir);

                // Cloud field: drift + slow two-layer domain warp from the noise texture, so the
                // clouds billow and curl in place instead of just sliding across the sky.
                float time = _Time.y;
                float2 baseUv = d.xz / (max(y, 0.0) + 0.15) * _CloudScale;
                float2 drift = time * _CloudSpeed.xy * 10.0;
                float2 w1 = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, baseUv * _WarpScale + time * _WarpSpeed * float2(1.0, 0.6)).rg - 0.5;
                float2 w2 = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, baseUv * _WarpScale * 1.9 + time * _WarpSpeed * float2(-0.7, 1.1)).rg - 0.5;
                float2 uv = baseUv + drift + (w1 + w2 * 0.5) * _WarpStrength;

                float n = 0.0, shadeNoise = 0.0;
                if (y > 0.0)
                {
                    float4 tex = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv * 0.35);
                    float detail = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv * _DetailScale + time * _WarpSpeed * 3.0).a;
                    n = fbm(uv);
                    n = lerp(n, n * 0.7 + tex.b * 0.3, _BillowStrength);          // puffier, rounder masses
                    n += (detail - 0.5) * _DetailStrength * 0.35;                    // soft wispy edges
                    shadeNoise = fbm(uv * 1.7 + 3.1) * 0.75 + tex.r * 0.25;
                }
                float horizonFade = smoothstep(0.0, 0.2, y);

                // ---------------- Painted (default) sky ----------------
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(y), 0.45));
                float3 col = y >= 0.0 ? sky : lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-y * 4.0));

                float glow = pow(saturate(sd), 64.0) * 0.6 + pow(saturate(sd), 6.0) * 0.18;
                col += sunColor * glow * _SunGlow;
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.5, sd);
                col = lerp(col, float3(1.0, 0.98, 0.92) * 4.0, disc);

                if (y > 0.0)
                {
                    float cover = smoothstep(_CloudCoverage, _CloudCoverage + _CloudSoftness, n);
                    float shade = saturate((n - _CloudCoverage) * 3.0 + shadeNoise * 0.6);
                    float3 cloud = lerp(_CloudShadeColor.rgb, _CloudColor.rgb, shade);
                    cloud += sunColor * pow(saturate(sd), 5.0) * 0.35;
                    col = lerp(col, cloud, cover * horizonFade * 0.95);
                }

                float comic = saturate(_TH_ComicAmount);
                if (comic <= 0.001) return half4(col, 1.0);

                // ---------------- Comic-book sky ----------------
                // Soft painted bands from horizon to zenith (partly banded, so it stays gentle).
                float t = pow(saturate(y), 0.45);
                float tb = lerp(t, BandAA(t, _SkyBands), _SkyBandStrength);
                float3 c = y >= 0.0 ? lerp(_HorizonColor.rgb, _ZenithColor.rgb, tb)
                                    : lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-y * 4.0));

                // Flat sun disc with two calm halo rings.
                float a = sqrt(max(0.0, 2.0 * (1.0 - sd))); // ~ angle to the sun, radians
                float wa = max(fwidth(a), 1e-5) * 1.2;
                float r = _ComicSunRadius;
                float ring2 = 1.0 - smoothstep(r * 3.6 - wa, r * 3.6 + wa, a);
                float ring1 = 1.0 - smoothstep(r * 2.2 - wa, r * 2.2 + wa, a);
                float sunDisc = 1.0 - smoothstep(r - wa, r + wa, a);
                c = lerp(c, lerp(c, sunColor * 1.15 + 0.1, 0.16), ring2);
                c = lerp(c, lerp(c, sunColor * 1.2 + 0.15, 0.26), ring1);
                c = lerp(c, float3(1.0, 0.96, 0.85) * 2.2, sunDisc);

                if (y > 0.0)
                {
                    // Crisp (but anti-aliased) cloud shapes, two flat tones and a soft blue-gray ink edge.
                    float wn = max(fwidth(n), 1e-4);
                    float mask = smoothstep(_CloudCoverage - wn, _CloudCoverage + wn, n);
                    float lit = saturate((n - _CloudCoverage) * 3.0 + shadeNoise * 0.6);
                    float wl = max(fwidth(lit), 1e-4);
                    float tone = smoothstep(0.45 - wl, 0.45 + wl, lit);
                    float3 cloud = lerp(_CloudShadeColor.rgb, _CloudColor.rgb, tone);
                    cloud += sunColor * pow(saturate(sd), 5.0) * 0.25;
                    c = lerp(c, cloud, mask * horizonFade);

                    // Overcast (storm): the few gaps would read as inked stains, so the ink fades out
                    // and the gaps soften as the cover closes.
                    float overcast = 1.0 - smoothstep(0.12, 0.35, _CloudCoverage);
                    float softMask = smoothstep(_CloudCoverage - 0.08, _CloudCoverage + 0.08, n);
                    c = lerp(c, cloud, (softMask - mask) * horizonFade * overcast);

                    float ink = 1.0 - smoothstep(0.0, wn * _CloudInkWidth, abs(n - _CloudCoverage));
                    float3 inkColor = _CloudShadeColor.rgb * 0.55;
                    c = lerp(c, inkColor, ink * horizonFade * _CloudInkOpacity * (1.0 - overcast));
                }

                return half4(lerp(col, c, comic), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
