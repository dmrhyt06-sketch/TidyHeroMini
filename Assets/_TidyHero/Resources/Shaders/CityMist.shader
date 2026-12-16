// Low mist drifting between the city's towers far below the HQ floor (Environment/CityMist.cs).
// One huge horizontal quad per layer. Everything is procedural (no textures): a domain-warped value-noise fbm in
// world xz drifts with the wind, cut into soft cloud banks by _Amount (more mist = lower threshold). Soft against the
// scene depth (towers poke through without a hard line), faded near the camera, colored by the C# side from the sun
// and the fog (so storms and fog banks recolor it for free) and finally run through the scene fog like everything
// else at that distance. Transparent, no depth write, drawn before the other transparents (queue 2950) so the
// windows and rain overlays stay on top; the Comic Ink pass (before transparents) never outlines it.
Shader "TidyHero/CityMist"
{
    Properties
    {
        _LitColor ("Lit top (set by code)", Color) = (1, 0.96, 0.9, 1)
        _ShadeColor ("Shaded (set by code)", Color) = (0.72, 0.76, 0.86, 1)
        _Amount ("Mist amount (set by code)", Range(0, 1)) = 0.4
        _Opacity ("Layer opacity", Range(0, 1)) = 0.8
        _Scale ("Noise scale (1/m)", Float) = 0.0028
        _Seed ("Layer seed", Float) = 0
        _Wind ("Drift (m/s, xz)", Vector) = (2.2, 0.9, 0, 0)
        _SoftDepth ("Soft against geometry (m)", Float) = 26
        _NearFade ("Near fade start/end (m)", Vector) = (25, 70, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LitColor;
                half4 _ShadeColor;
                half _Amount;
                half _Opacity;
                float _Scale;
                float _Seed;
                float4 _Wind;
                float _SoftDepth;
                float4 _NearFade;
            CBUFFER_END

            float _TH_ComicAmount; // ComicLook: 0 = painted, 1 = comic (soft cel steps on the banks)
            float _TH_MistTime;    // CityMist: drift time (s), wraps without a visible jump (large period)

            struct Attributes { float4 positionOS : POSITION; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                const float2x2 r = float2x2(0.8, -0.6, 0.6, 0.8);
                [unroll] for (int k = 0; k < 4; k++) { s += a * Noise(p); p = mul(r, p) * 2.03 + 11.7; a *= 0.5; }
                return s / 0.9375;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _TH_MistTime;
                float2 w = i.positionWS.xz;
                float2 p = (w - _Wind.xy * t) * _Scale + _Seed * 17.3;
                // Slow domain warp: the banks curl and change shape instead of sliding like a decal.
                float2 warp = float2(Noise(p * 0.5 + t * 0.004), Noise(p * 0.5 + 5.2 - t * 0.003)) - 0.5;
                float n = Fbm(p + warp * 1.6);

                // More mist = lower cut: from a few wisps (0) to a nearly closed cloud sea (1).
                float cut = lerp(0.70, 0.30, _Amount);
                float dens = saturate((n - cut) / 0.28);
                // Comic look: soft steps on the banks (never hard edges).
                float stepped = (floor(dens * 3.0) + smoothstep(0.0, 1.0, frac(dens * 3.0))) / 3.0;
                dens = lerp(dens, stepped, saturate(_TH_ComicAmount) * 0.6);

                // Soft where towers stand in the mist, and nothing right in front of the camera.
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float fragEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float soft = saturate((sceneEye - fragEye) / _SoftDepth);
                float near = smoothstep(_NearFade.x, _NearFade.y, fragEye);

                // Dense bank cores catch the sun, thin wisps take the shade color.
                half3 col = lerp(_ShadeColor.rgb, _LitColor.rgb, saturate(dens * 1.2));
                col = MixFog(col, i.fog);
                half alpha = dens * _Opacity * soft * near * saturate(0.35 + _Amount);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
