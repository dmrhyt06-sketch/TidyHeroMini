// Super Vision's X-ray overlays (HeroPowers.Vision.cs), drawn on top of everything (ZTest Always): through walls,
// racks and the heap. Two uses of the same shader:
//  - the target FIXTURE: a soft translucent hero-colored fill with a bright rim and an ink edge, plus object-space
//    scanlines, only where something is in front of it (where it is in plain sight, only a faint rim);
//  - the ITEM ghost at its exact slot: full hero color with a white rim, gently pulsing.
// Comic look: flat fill, fresnel rim bands (bright, then navy ink at the very edge). Where scene depth is in front of
// the surface it is "seen through": thinner fill plus scanlines (anti-aliased, world-anchored, never screen-locked).
// A stencil bit per use (fixture 128, item 64) keeps overlapping parts from stacking into darker patches.
// Kept below the bloom threshold (1.35): it glows through its bright rim, not as a lamp.
Shader "TidyHero/XRayGhost"
{
    Properties
    {
        _Color ("Hero Color", Color) = (0.23, 0.56, 0.9, 1)
        _InkColor ("Ink", Color) = (0.12, 0.13, 0.32, 1)
        _RimColor ("Rim", Color) = (1, 1, 1, 1)
        _Alpha ("Alpha (fade)", Range(0, 1)) = 1
        _Pulse ("Pulse 0..1", Range(0, 1)) = 0
        _FillVisible ("Fill alpha where in sight", Range(0, 1)) = 0.82
        _FillHidden ("Fill alpha behind things", Range(0, 1)) = 0.62
        _RimVisible ("Rim alpha where in sight", Range(0, 1)) = 0.9
        _Scan ("Scanlines behind things", Range(0, 1)) = 0
        _ScanPeriod ("Scanline period (object m)", Float) = 0.06
        _StencilBit ("Stencil bit", Float) = 64
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+60" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "XRayGhost"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Back
            Blend One OneMinusSrcAlpha
            Stencil
            {
                Ref [_StencilBit]
                ReadMask [_StencilBit]
                WriteMask [_StencilBit]
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _InkColor, _RimColor;
                float _Alpha, _Pulse, _FillVisible, _FillHidden, _RimVisible, _Scan, _ScanPeriod, _StencilBit;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float scanCoord : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // Scanlines along world height (anchored in the world, never to the screen).
                o.scanCoord = o.positionWS.y / max(_ScanPeriod, 0.005);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = 1.0 - saturate(dot(n, v));

                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                if (sceneZ < 0.45) discard; // the item in the hands (view model) stays in front
                float ownZ = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float hidden = step(sceneZ, ownZ - 0.04);

                float shade = 0.8 + 0.2 * saturate(n.y * 0.5 + 0.5);
                float3 fill = _Color.rgb * shade;
                float glintBand = smoothstep(0.38, 0.58, rim) * (1.0 - smoothstep(0.7, 0.82, rim));
                float inkBand = smoothstep(0.74, 0.88, rim);

                // Scanlines (behind things only), faded out once they get finer than ~2 px.
                float s = i.scanCoord;
                float fw = fwidth(s);
                float scanLine = smoothstep(0.55 - fw, 0.75 + fw, abs(frac(s) - 0.5) * 2.0) * saturate(1.0 - fw * 1.6);
                float scan = scanLine * _Scan * hidden;

                float3 col = fill;
                col = lerp(col, _RimColor.rgb, saturate(glintBand * (0.6 + 0.4 * _Pulse) + scan * 0.55));
                col = lerp(col, _InkColor.rgb, inkBand);

                float fillA = lerp(_FillVisible, _FillHidden, hidden) * (0.88 + 0.12 * _Pulse);
                float rimA = lerp(_RimVisible, 1.0, hidden);
                float a = max(fillA + scan * 0.3, max(glintBand, inkBand) * 0.92 * rimA) * _Alpha;
                a = saturate(a);
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
