// Moving city traffic with zero CPU cost.
// All cars live in one static mesh; each vertex carries its car's travel direction, start position along
// the lane and lane speed (UV1). The vertex shader slides the car along its lane and wraps it around, so
// the whole city's traffic is a single draw call. Cars in one lane share a speed, so they never overlap.
Shader "TidyHero/Traffic"
{
    Properties
    {
        _WrapHalfLength ("Lane Half Length (m)", Float) = 720
        _SpeedScale ("Speed Scale", Float) = 1
        _Ambient ("Ambient Boost", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _WrapHalfLength;
            float _SpeedScale;
            float _Ambient;
        CBUFFER_END

        // uv1: xy = travel direction on the ground (x, z), z = start offset along that direction, w = speed (m/s)
        float3 MoveAlongLane(float3 positionOS, float4 lane)
        {
            float L = _WrapHalfLength;
            float s0 = lane.z;
            float s = frac((s0 + lane.w * _SpeedScale * _Time.y + L) / (2.0 * L)) * 2.0 * L - L;
            positionOS.xz += lane.xy * (s - s0);
            return positionOS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float4 lane : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float4 color : COLOR;
                float fog : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = MoveAlongLane(v.positionOS.xyz, v.lane);
                VertexPositionInputs pos = GetVertexPositionInputs(p);
                o.positionCS = pos.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                Light sun = GetMainLight();
                float3 light = sun.color * saturate(dot(n, sun.direction)) + SampleSH(n) * _Ambient;
                float3 col = i.color.rgb * light;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float4 lane : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(MoveAlongLane(v.positionOS.xyz, v.lane));
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
