// Cozy dust motes (Environment/DustMotes.cs): tiny soft dots that only show where light falls.
// Each mote is lit once at its center (custom vertex stream "Center"): the sun with its shadow map (so motes light up
// in the sun patches through the glass and the hall dome, not under the ceilings) and the lamps / rack lights with
// their shadows (Forward+ cluster loop). Unlit motes keep a faint base visibility. Warm gold in the sun, the room's
// tint elsewhere, light-colored near lamps. Transparent, no depth write: the Comic Ink pass (before transparents)
// never outlines them, and they stay below the bloom threshold.
Shader "TidyHero/DustMote"
{
    Properties
    {
        _Tint ("Room tint", Color) = (1, 0.95, 0.85, 1)
        _SunColor ("Sun mote color", Color) = (1, 0.86, 0.52, 1)
        _Opacity ("Opacity", Range(0, 1)) = 1
        _Ambient ("Base visibility (unlit)", Range(0, 1)) = 0.08
        _SunGain ("Sun gain", Float) = 1.3
        _LampGain ("Lamp gain", Float) = 0.12
        _FadeNear ("Fade near (m)", Vector) = (0.25, 0.7, 0, 0)
        _FadeFar ("Fade far start/end (m)", Vector) = (8, 14, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One OneMinusSrcAlpha // premultiplied: a light speck over the scene

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _SunColor;
                half _Opacity;
                half _Ambient;
                half _SunGain;
                half _LampGain;
                float4 _FadeNear;
                float4 _FadeFar;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvCenter : TEXCOORD0; // xy = corner UV, zw = center.xy
                float centerZ : TEXCOORD1;   // center.z
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 center : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uvCenter.xy;
                o.center = float3(v.uvCenter.zw, v.centerZ); // world space (the system simulates in world space)
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Soft round dot.
                float r = length(i.uv * 2.0 - 1.0);
                half dotMask = saturate(1.0 - r);
                dotMask *= dotMask;
                if (dotMask <= 0.001) discard;

                float3 posWS = i.center;
                float dist = distance(posWS, GetCameraPositionWS());
                half fade = smoothstep(_FadeNear.x, _FadeNear.y, dist) * (1.0 - smoothstep(_FadeFar.x, _FadeFar.y, dist));
                if (fade <= 0.001) discard;

                // Sun, through its shadow map: bright only in the sun patches.
                Light sun = GetMainLight(TransformWorldToShadowCoord(posWS));
                half3 sunLight = sun.color * sun.shadowAttenuation;
                half sunAmount = dot(sunLight, half3(0.3, 0.59, 0.11)) * _SunGain;

                // Lamps and rack lights (spot cone and range are in distanceAttenuation), with their shadows.
                half3 lampLight = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, posWS, half4(1, 1, 1, 1));
                    lampLight += l.color * (l.distanceAttenuation * l.shadowAttenuation);
                LIGHT_LOOP_END
            #endif
                half lampAmount = dot(lampLight, half3(0.3, 0.59, 0.11)) * _LampGain;

                half lit = saturate(sunAmount + lampAmount);
                half3 lampTint = lampAmount > 0.0001 ? lampLight / max(max(lampLight.r, lampLight.g), max(lampLight.b, 0.0001)) : half3(1, 1, 1);
                half sunShare = sunAmount / max(sunAmount + lampAmount, 0.0001);
                half3 litColor = lerp(lerp(_Tint.rgb, half3(1, 1, 1), 0.35) * lampTint, _SunColor.rgb, sunShare);
                half3 col = lerp(_Tint.rgb * 0.8, litColor, lit);

                half a = dotMask * fade * i.color.a * _Opacity * saturate(_Ambient + lit * (1.0 - _Ambient));
                return half4(min(col, 1.0) * a, a * 0.55);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
