// Freckles' flat cartoon look: two soft cel bands from a fixed key light (no ambient occlusion, so a white coat stays clean).
// _EYE draws the whole eye per pixel (iris, pupil, highlights) so the gaze can move on the surface.
// _ORB is his glowing ball: teal/violet swirl with our hexagon + chevron mark.
Shader "TidyHero/FrecklesToon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade", Color) = (0.8, 0.78, 0.9, 1)
        _Unlit ("Unlit", Range(0, 1)) = 0
        _Gaze ("Gaze", Vector) = (0, 0, 0, 0)
        [Toggle(_EYE)] _Eye ("Eye", Float) = 0
        [Toggle(_ORB)] _Orb ("Orb", Float) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _ShadeColor;
        half _Unlit;
        float4 _Gaze;
        half _Eye;
        half _Orb;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float2 uv : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 normalWS : TEXCOORD0;
        float2 uv : TEXCOORD1;
        float3 positionOS : TEXCOORD2;
        float3 positionWS : TEXCOORD3;
        UNITY_VERTEX_INPUT_INSTANCE_ID
        UNITY_VERTEX_OUTPUT_STEREO
    };

    Varyings Vert(Attributes input)
    {
        Varyings o = (Varyings)0;
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_TRANSFER_INSTANCE_ID(input, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(input.normalOS);
        o.uv = input.uv;
        o.positionOS = input.positionOS.xyz;
        return o;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _EYE
            #pragma shader_feature_local _ORB

            float Disc(float2 p, float2 c, float r, float aa) { return saturate((r - length(p - c)) / aa + 0.5); }

            float Hex(float2 p)
            {
                p = abs(p);
                return max(p.x * 0.8660254 + p.y * 0.5, p.y);
            }

            half3 EyeColor(float2 uv)
            {
                float aa = max(fwidth(uv.x), fwidth(uv.y)) * 1.2;
                float2 gaze = _Gaze.xy;
                float2 p = uv - gaze;

                const half3 white = half3(1.0, 0.98, 0.93);
                const half3 irisOuter = half3(0.40, 0.24, 0.15);
                const half3 irisInner = half3(0.70, 0.47, 0.28);
                const half3 irisGlow = half3(0.86, 0.65, 0.40);
                const half3 pupil = half3(0.11, 0.08, 0.16);

                half3 c = lerp(half3(0.80, 0.78, 0.88), white, smoothstep(0.98, 0.45, uv.y + 0.28)); // soft lid shadow on top
                float r = length(p);
                // Iris: dark rim, warm amber, brighter toward the bottom.
                half3 iris = lerp(irisInner, irisOuter, smoothstep(0.50, 0.76, r));
                iris = lerp(iris, irisGlow, saturate((-p.y - 0.02) * 1.9) * smoothstep(0.66, 0.34, r));
                c = lerp(c, iris, saturate((0.76 - r) / aa + 0.5));
                // Pupil, clearly smaller than the iris.
                c = lerp(c, pupil, saturate((0.41 - r) / aa + 0.5));
                // Highlights: they stay near the light, sliding only a little with the gaze.
                float2 h = uv - gaze * 0.65;
                c = lerp(c, half3(1, 1, 1), Disc(h, float2(0.20, 0.27), 0.205, aa));
                c = lerp(c, half3(1, 1, 1), Disc(h, float2(-0.23, -0.23), 0.085, aa));
                return pow(c, 2.2); // authored in display space
            }

            half3 OrbColor(float3 pos, float3 normalWS, float3 positionWS)
            {
                float3 d = normalize(pos);
                float3 view = normalize(GetWorldSpaceViewDir(positionWS));
                float rim = pow(saturate(1.0 - dot(normalize(normalWS), view)), 2.2);
                float t = _Time.y;
                float swirl = 0.5 + 0.5 * sin(atan2(d.z, d.x) * 3.0 + d.y * 5.0 + t * 1.8);
                half3 c = lerp(half3(0.07, 0.62, 0.60), half3(0.40, 0.20, 0.66), smoothstep(0.42, 0.62, swirl));

                // Our mark on both faces: a hexagon with an upward chevron.
                float2 p = d.xy / max(0.35, abs(d.z)) * 1.25;
                float aa = max(fwidth(p.x), fwidth(p.y)) * 1.2;
                float h = Hex(p);
                float ring = saturate((0.14 - abs(h - 0.82)) / aa + 0.5);
                float chev = p.y + abs(p.x) * 0.8 - 0.12;
                float mark = saturate((0.17 - abs(chev)) / aa + 0.5) * saturate((0.50 - abs(p.x)) / aa + 0.5);
                c = lerp(c, half3(0.13, 0.10, 0.34), saturate((0.98 - h) / aa + 0.5));        // deep violet plate behind the mark
                c = lerp(c, half3(0.92, 1.0, 0.98), max(ring, mark));

                float pulse = 0.82 + 0.18 * sin(t * 4.0);
                return pow(c, 2.2) * (1.15 + 0.6 * pulse) + half3(0.25, 1.05, 0.95) * rim * (1.4 + pulse);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
            #if defined(_ORB)
                return half4(OrbColor(i.positionOS, i.normalWS, i.positionWS), 1);
            #else
                float3 n = normalize(i.normalWS);
                // A fixed comic key light: the same friendly shading in every room.
                float ndl = dot(n, normalize(float3(0.32, 0.86, -0.38))) * 0.5 + 0.5;
                float view = dot(n, normalize(GetWorldSpaceViewDir(i.positionWS)));
                float lit = smoothstep(0.20, 0.40, ndl) * 0.7 + smoothstep(0.44, 0.66, ndl) * 0.3;
                lit = lerp(lit, 1.0, _Unlit);
                #if defined(_EYE)
                    half3 c = EyeColor(i.uv);
                    c *= lerp(0.93, 1.0, saturate(view * 2.0));
                    return half4(c, 1);
                #else
                    half3 baseC = _BaseColor.rgb;
                    return half4(lerp(baseC * _ShadeColor.rgb, baseC, lit), 1);
                #endif
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDir = normalize(_LightPosition - positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return cs;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            half4 DepthFrag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 NormalsFrag(Varyings i) : SV_Target
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 n = normalize(i.normalWS);
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0);
            #else
                return half4(NormalizeNormalPerPixel(i.normalWS), 0);
            #endif
            }
            ENDHLSL
        }
    }
}
