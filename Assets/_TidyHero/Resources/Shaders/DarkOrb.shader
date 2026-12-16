// Dreadcrown's dark-energy orb (World/DarkOrb.cs): one generated mesh = a core sphere (part 0), two tilted rings (part 1)
// and a dozen motes (part 2) that spiral into the core. Everything moves in the vertex shader from _OrbState.x (the
// component's own clock, so edit-mode previews animate too): the core turns, the rings precess round the orb's Y, the motes
// orbit inward and shrink away. Look: flat comic cel bands - a dark plum centre, violet swirl bands, a lavender rim; rings
// and motes pale violet. Gain <= 1.3 (under the bloom threshold 1.35), unlit, own fog keep, own inverted-hull ink outline on
// core + rings; depth passes so the Comic Ink pass sees it. No textures.
Shader "TidyHero/DarkOrb"
{
    Properties
    {
        _Ink ("Ink", Color) = (0.06, 0.035, 0.09, 1)
        _Core ("Core (linear)", Color) = (0.045, 0.014, 0.08, 1)
        _Mid ("Swirl (linear)", Color) = (0.16, 0.04, 0.40, 1)
        _Rim ("Rim (linear)", Color) = (0.50, 0.25, 0.88, 1)
        _Ring ("Rings / motes (linear)", Color) = (0.62, 0.40, 1.0, 1)
        _OrbState ("Clock, flare 0-1, outline px, radius m", Vector) = (0, 0, 1.6, 0.2)
        _FogKeep ("Fog keep", Float) = 0.8
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _Ink, _Core, _Mid, _Rim, _Ring;
        float4 _OrbState;
        float _FogKeep;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 uv1 : TEXCOORD1;   // part, speed, phase, orbit radius (motes)
        float4 uv2 : TEXCOORD2;   // motes: orbit tilt (rad), height, inward rate, size
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 normalWS : TEXCOORD0;
        float3 positionWS : TEXCOORD1;
        float3 swirlOS : TEXCOORD2;
        float2 part : TEXCOORD3;   // part, mote life
        float fog : TEXCOORD4;
    };

    float3 RotY(float3 p, float a) { float s = sin(a), c = cos(a); return float3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z); }
    float3 RotX(float3 p, float a) { float s = sin(a), c = cos(a); return float3(p.x, c * p.y - s * p.z, s * p.y + c * p.z); }

    /// Animated object-space position / normal of one vertex.
    void Animate(Attributes v, out float3 pos, out float3 nrm, out float3 swirl, out float life)
    {
        float t = _OrbState.x;
        float flare = _OrbState.y;
        float part = v.uv1.x;
        pos = v.positionOS.xyz;
        nrm = v.normalOS;
        life = 1;
        swirl = pos;
        if (part < 0.5)
        {
            // core: breathing, a faster churn when flared
            float breath = 1.0 + 0.035 * sin(t * 5.3) + flare * 0.06 * sin(t * 23.0);
            pos *= breath;
            swirl = RotY(v.positionOS.xyz, -t * (1.1 + flare * 1.6));
        }
        else if (part < 1.5)
        {
            float a = t * v.uv1.y * (1.0 + flare * 0.8) + v.uv1.z;
            pos = RotY(pos, a);
            nrm = RotY(nrm, a);
        }
        else
        {
            // mote: spiral in from its orbit radius to the core, shrinking in and out
            float rate = v.uv2.z * (1.0 + flare * 1.2);
            float u = frac(t * rate + v.uv1.z);
            float r = v.uv1.w * (1.0 - 0.62 * u);
            float a = v.uv1.z * 6.2832 + t * v.uv1.y * (1.0 + 1.5 * u);
            float3 c = float3(cos(a) * r, v.uv2.y * (1.0 - u), sin(a) * r);
            c = RotX(c, v.uv2.x);
            float sz = sin(u * 3.14159) * (1.0 + flare * 0.35);
            pos = c + v.positionOS.xyz * sz;
            life = sz;
        }
    }

    Varyings Vert(Attributes input)
    {
        Varyings o = (Varyings)0;
        float3 pos, nrm, swirl; float life;
        Animate(input, pos, nrm, swirl, life);
        o.positionWS = TransformObjectToWorld(pos);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(nrm);
        o.swirlOS = swirl;
        o.part = float2(input.uv1.x, life);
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

            half4 Frag(Varyings i) : SV_Target
            {
                float flare = _OrbState.y;
                float3 n = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fr = 1.0 - saturate(dot(n, V));
                half3 col;
                if (i.part.x < 0.5)
                {
                    // swirl bands from the spinning object-space direction
                    float3 p = normalize(i.swirlOS);
                    float ang = atan2(p.z, p.x);
                    float sw = sin(ang * 3.0 + p.y * 5.5 + _OrbState.x * 2.4) * 0.5 + 0.5;
                    float v = fr * 0.85 + sw * (0.32 + flare * 0.12) - 0.1;
                    // three flat cel steps: dark heart, violet swirl, lavender rim
                    half3 c = _Core.rgb;
                    c = lerp(c, _Mid.rgb, step(0.27 - flare * 0.08, v));
                    c = lerp(c, _Rim.rgb, step(0.6 - flare * 0.12, v));
                    c = lerp(c, _Ring.rgb, step(0.9 - flare * 0.06, fr));   // thin bright rim line
                    col = c * (1.0 + flare * 0.25);
                }
                else
                {
                    col = _Ring.rgb * lerp(0.82, 1.0, fr) * (1.0 + flare * 0.25);
                }
                col = min(col, 1.3);
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                col = lerp(unity_FogColor.rgb, col, pow(ComputeFogIntensity(i.fog), 1.0 - _FogKeep));
            #endif
                return half4(col, 1);
            }
            ENDHLSL
        }

        // Ink outline (core + rings), constant pixel width, never more than ~8 % of the orb's screen size.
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
                float2 keep : TEXCOORD0;   // part, fog
            };

            OutlineV OutlineVert(Attributes input)
            {
                OutlineV o = (OutlineV)0;
                float3 pos, nrm, swirl; float life;
                Animate(input, pos, nrm, swirl, life);
                float3 posWS = TransformObjectToWorld(pos);
                float3 nWS = TransformObjectToWorldNormal(nrm);
                float4 cs = TransformWorldToHClip(posWS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float dist = length(posWS - GetCameraPositionWS());
                float px = _OrbState.z * max(_ScreenParams.y / 1080.0, 0.5);
                float orbPx = 2.0 * _OrbState.w * UNITY_MATRIX_P[1][1] * _ScreenParams.y * 0.5 / max(dist, 0.1);
                px = min(px, max(orbPx * 0.08, 0.4));
                cs.xy += normalize(nCS + 1e-6) * px * 2.0 / _ScreenParams.xy * cs.w;
                o.positionCS = cs;
                o.keep = float2(input.uv1.x, ComputeFogFactor(cs.z));
                return o;
            }

            half4 OutlineFrag(OutlineV i) : SV_Target
            {
                clip(1.5 - i.keep.x);                      // no ink round the motes
                half3 col = _Ink.rgb;
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                col = lerp(unity_FogColor.rgb, col, pow(ComputeFogIntensity(i.keep.y), 1.0 - _FogKeep));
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
