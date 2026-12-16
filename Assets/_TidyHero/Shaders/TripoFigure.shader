// The Tripo-made battle figures (TripoFigureData / TripoSkin): the HeroFigure look (flat two-band cel light from the sun +
// SH ambient, a soft ink rim, its own fog amount, own inverted-hull ink outline) on the model's own painted albedo.
// The texture is graded into the game's palette in perceptual space: darks are lifted toward a hue-shifted shadow colour
// (plum / navy, never black: 1 - (1 - c)(1 - lift)), saturation and value are pulled into the mid range, and one optional
// hue band (the villain's magenta runes) is the only "glow": unlit, gain capped under the bloom threshold.
// The outline is pushed out along smoothed normals that the builder stores in the tangents (the Tripo meshes have split
// normals; pushing along those tore the hull at every UV seam).
Shader "TidyHero/TripoFigure"
{
    Properties
    {
        _BaseMap ("Albedo (Tripo)", 2D) = "white" {}
        _Lift ("Shadow lift colour (perceptual)", Color) = (0.2, 0.15, 0.26, 1)
        _Grade ("Grade: saturation, value gain, value max, mip bias", Vector) = (1.05, 1.0, 0.92, -0.5)
        _GlowHue ("Glow band: hue centre, hue half width, min sat, min value", Vector) = (0.88, 0.06, 0.45, 0.55)
        _GlowOn ("Glow: 0 off, 1 hue band, 2 texture alpha (1 - a)", Float) = 0
        _Ink ("Ink", Color) = (0.17, 0.14, 0.24, 1)
        _Misc ("Glow gain, fog keep, outline px, figure height", Vector) = (1.25, 0.8, 2.0, 1.85)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_BaseMap);
    SAMPLER(sampler_BaseMap);

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _Lift, _Ink;
        float4 _Grade, _GlowHue, _Misc;
        float _GlowOn;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 tangentOS : TANGENT;   // xyz = smoothed normal (outline only)
        float2 uv : TEXCOORD0;
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 normalWS : TEXCOORD0;
        float3 positionWS : TEXCOORD1;
        float2 uv : TEXCOORD2;
        float fog : TEXCOORD3;
    };

    Varyings Vert(Attributes input)
    {
        Varyings o = (Varyings)0;
        o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(input.normalOS);
        o.uv = input.uv;
        o.fog = ComputeFogFactor(o.positionCS.z);
        return o;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Back

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 Hsv(float3 c)
            {
                float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                float4 p = c.g < c.b ? float4(c.bg, K.wz) : float4(c.gb, K.xy);
                float4 q = c.r < p.x ? float4(p.xyw, c.r) : float4(c.r, p.yzx);
                float d = q.x - min(q.w, q.y);
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-5)), d / (q.x + 1e-5), q.x);
            }

            /// The painted albedo graded into the game's palette; glow = the hue band mask.
            half3 Albedo(float2 uv, out half glow)
            {
                half4 texel = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, uv, _Grade.w);
                half3 lin = texel.rgb;
                float3 p = sqrt(max(lin, 0.0));                       // ~perceptual
                float3 hsv = Hsv(p);
                glow = 0;
                if (_GlowOn > 1.5) glow = 1.0 - texel.a;               // Blender heroes: the palette's alpha marks glowing swatches
                else if (_GlowOn > 0.5)
                {
                    float dh = abs(frac(hsv.x - _GlowHue.x + 0.5) - 0.5);
                    glow = saturate((_GlowHue.y - dh) / 0.02) * smoothstep(_GlowHue.z, _GlowHue.z + 0.1, hsv.y) * smoothstep(_GlowHue.w, _GlowHue.w + 0.1, hsv.z);
                }
                p = 1.0 - (1.0 - p) * (1.0 - _Lift.rgb);               // darks -> hue-shifted shadow colour, never black
                float l = dot(p, float3(0.299, 0.587, 0.114));
                p = lerp(l.xxx, p, _Grade.x);                          // saturation
                p *= _Grade.y;
                float m = max(p.r, max(p.g, p.b));
                p *= min(1.0, _Grade.z / max(m, 1e-4));                 // no paper-white suits
                return p * p;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half glow;
                half3 alb = Albedo(i.uv, glow);

                Light ml = GetMainLight();
                float ndl = dot(n, ml.direction);
                float cel = smoothstep(-0.1, 0.08, ndl) * 0.7 + smoothstep(0.38, 0.55, ndl) * 0.3;
                half3 amb = SampleSH(n);
                half3 light = min(amb * 1.1 + ml.color * (0.2 + 0.8 * cel) * 0.5, 1.3);
                half3 col = alb * light;

                float fr = 1.0 - saturate(abs(dot(n, V)));
                col = lerp(col, _Ink.rgb, pow(fr, 5.0) * 0.35);
                col = lerp(col, min(alb * _Misc.x, 1.3), glow);         // rune glow: unlit, capped under the bloom threshold (1.35)

            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                float vis = ComputeFogIntensity(i.fog);
                col = lerp(unity_FogColor.rgb, col, pow(vis, 1.0 - _Misc.y));
            #endif
                return half4(col, 1);
            }
            ENDHLSL
        }

        // Inverted-hull ink outline with a constant pixel width, never more than ~3 % of the figure's screen height.
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog

            struct OutlineV
            {
                float4 positionCS : SV_POSITION;
                float fog : TEXCOORD0;
            };

            OutlineV OutlineVert(Attributes input)
            {
                OutlineV o = (OutlineV)0;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 sn = dot(input.tangentOS.xyz, input.tangentOS.xyz) > 0.25 ? input.tangentOS.xyz : input.normalOS;
                float3 nWS = TransformObjectToWorldNormal(sn);
                float4 cs = TransformWorldToHClip(posWS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float dist = length(posWS - GetCameraPositionWS());
                float px = lerp(_Misc.z, _Misc.z * 0.55, smoothstep(4.0, 150.0, dist)) * max(_ScreenParams.y / 1080.0, 0.5);
                float figPx = _Misc.w * UNITY_MATRIX_P[1][1] * _ScreenParams.y * 0.5 / max(dist, 0.1);
                px = min(px, max(figPx * 0.03, 0.45));
                cs.xy += normalize(nCS + 1e-6) * px * 2.0 / _ScreenParams.xy * cs.w;
                o.positionCS = cs;
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }

            half4 OutlineFrag(OutlineV i) : SV_Target
            {
                half3 col = _Ink.rgb;
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                col = lerp(unity_FogColor.rgb, col, pow(ComputeFogIntensity(i.fog), 1.0 - _Misc.y));
            #endif
                return half4(col, 1);
            }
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
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 NormalsFrag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0);
            #else
                return half4(n, 0);
            #endif
            }
            ENDHLSL
        }
    }
}
