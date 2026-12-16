// "Gloop", the living goo critter inside serum_vial v7 "Gloop Specimen" (Tidy/GloopCritter.cs builds the mesh).
// All motion is in the vertex shader from _Time (no CPU work per frame besides two floats in a property block):
//  - body (part 0): squash and stretch about its floor point, a slow lean, a small surface ripple;
//  - tendrils (part 1, uv0.y = 0 root .. 1 tip): swirl back and forth around the vial axis, a radial and vertical wave,
//    roots ride the body;
//  - eyes (2) blink at random moments and glance around; highlights (3) vanish into the eye while it blinks;
//    the smile (4) rides the body. The whole critter turns to face the camera (plus a lazy wander).
// _GloopAmp (property block: 1 held / carried / on the rack, ~0.3 on the heap) x a distance fade 5-12 m scales every
// motion, so far away it simply stands still (never toggled).
// Look: flat cel-lit ooze in the owner's hero color with darker hue-shifted swirls that drift slowly, a crisp glossy
// highlight, a thin ink rim. Lit by the sun (with its shadow), SH ambient and the lamps / rack lights (Forward+ loop).
// Drawn in the transparent queue (2990) with depth write: after the Comic Ink pass (so the ink pass never outlines it
// through the glass; it draws its own rim), before the vial's glass (3000) which tints it. Kept below the bloom
// threshold (hue-preserving cap at 1.1). Parts are encoded in uv0.x; uv1.xyz = the part's pivot (eye center, tendril root).
Shader "TidyHero/GloopGoo"
{
    Properties
    {
        _BaseColor ("Goo color", Color) = (0.87, 0.35, 0.22, 1)
        _SwirlColor ("Swirl color", Color) = (0.45, 0.12, 0.20, 1)
        _InkColor ("Ink (rim, mouth)", Color) = (0.17, 0.11, 0.24, 1)
        _EyeColor ("Eye", Color) = (0.11, 0.08, 0.19, 1)
        _ShineColor ("Highlight", Color) = (1, 0.97, 0.9, 1)
        _GloopAmp ("Motion amount (property block)", Range(0, 1)) = 0.3
        _GloopSeed ("Phase seed (property block)", Float) = 0
        _Floor ("Body floor height (object m)", Float) = 0.0105
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Back
            Blend Off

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
                half4 _BaseColor;
                half4 _SwirlColor;
                half4 _InkColor;
                half4 _EyeColor;
                half4 _ShineColor;
                float _GloopAmp;
                float _GloopSeed;
                float _Floor;
            CBUFFER_END
            float _TH_ComicAmount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv0 : TEXCOORD0;   // x part, y along (tendril 0..1), z tendril phase
                float4 uv1 : TEXCOORD1;   // xyz pivot
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 restOS : TEXCOORD2;
                float2 partAlong : TEXCOORD3;
            };

            float Hash11(float n) { return frac(sin(n * 127.1 + 311.7) * 43758.5453); }

            // Rotation about the vial axis (object Y), Unity's left-handed convention.
            float3 RotY(float3 p, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c);
            }

            // Body squash / stretch (volume kept) about the floor point plus a slow lean.
            float3 BodyDeform(float3 q, float sy, float2 lean)
            {
                float h = q.y - _Floor;
                float sxz = rsqrt(sy);
                float3 r = float3(q.x * sxz, _Floor + h * sy, q.z * sxz);
                r.xz += h * lean;
                return r;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float t = _Time.y + _GloopSeed;
                float3 originWS = UNITY_MATRIX_M._m03_m13_m23;
                float fade = 1.0 - smoothstep(5.0, 12.0, distance(_WorldSpaceCameraPos, originWS));
                float a = saturate(_GloopAmp) * fade;

                float part = v.uv0.x;
                float s = v.uv0.y;
                float ph = v.uv0.z;
                float3 p = v.positionOS.xyz;
                float3 n = v.normalOS;
                float3 pivot = v.uv1.xyz;

                float sy = 1.0 + a * (0.075 * sin(t * 2.3) + 0.025 * sin(t * 3.7 + 1.1));
                float2 lean = a * float2(0.10 * sin(t * 0.9), 0.08 * sin(t * 0.73 + 2.0));

                if (part < 0.5)            // body
                {
                    float ang = atan2(p.z, p.x);
                    float ripple = 0.0011 * a * sin(ang * 3.0 + p.y * 260.0 + t * 3.1);
                    p = BodyDeform(p, sy, lean) + n * ripple;
                    n = normalize(n * float3(sqrt(sy), 1.0 / sy, sqrt(sy)));
                }
                else if (part < 1.5)       // tendril
                {
                    float rootW = 1.0 - smoothstep(0.0, 0.35, s);
                    p += (BodyDeform(pivot, sy, lean) - pivot) * rootW;
                    float swirl = a * (smoothstep(0.05, 0.6, s) * 0.85 * sin(t * 0.42 + ph)
                                     + s * s * 0.35 * sin(t * 1.05 + ph * 1.7));
                    p = RotY(p, swirl);
                    n = RotY(n, swirl);
                    float2 radial = p.xz;
                    float rr = length(radial);
                    if (rr > 1e-5) p.xz += radial / rr * (a * s * 0.0028 * sin(t * 1.6 - s * 7.0 + ph));
                    p.y += a * s * 0.004 * sin(t * 0.8 + ph * 2.1);
                }
                else                       // eyes, highlights, smile: rigid, riding the body
                {
                    float3 local = p - pivot;
                    if (part < 3.5)
                    {
                        // Blink at a random moment of every ~3.3 s cycle (0.1 s closed), glances every ~2.2 s.
                        float bt = t / 3.3 + 0.37;
                        float bi = floor(bt);
                        float closed = saturate(1.0 - abs(frac(bt) - (0.15 + 0.7 * Hash11(bi + 3.0))) / 0.016) * fade;
                        float gt = t * 0.45 + 0.5;
                        float gi = floor(gt);
                        float gf = smoothstep(0.0, 0.16, frac(gt));
                        float2 g0 = float2(Hash11(gi + 11.0), Hash11(gi + 29.0)) * 2.0 - 1.0;
                        float2 g1 = float2(Hash11(gi + 12.0), Hash11(gi + 30.0)) * 2.0 - 1.0;
                        float2 gaze = lerp(g0, g1, gf) * saturate(a * 3.0);
                        if (part < 2.5) local.y *= lerp(1.0, 0.1, closed);
                        else local *= 1.0 - closed;
                        local.xy += gaze * float2(0.0017, 0.0011);
                    }
                    p = BodyDeform(pivot, sy, lean) + local;
                }

                // Face the camera (plus a lazy wander), around the vial axis.
                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float face = atan2(-camOS.x, -camOS.z - 1e-5) + a * 0.55 * sin(t * 0.21 + 0.7);
                p = RotY(p, face);
                n = RotY(n, face);

                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(n);
                o.restOS = v.positionOS.xyz;
                o.partAlong = float2(part, s);
                return o;
            }

            half3 GooLight(float3 posWS, float3 nW, float4 positionCS)
            {
                half3 L = SampleSH(nW);
                Light sun = GetMainLight(TransformWorldToShadowCoord(posWS));
                L += sun.color * (sun.shadowAttenuation * smoothstep(-0.05, 0.3, dot(nW, sun.direction)));
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, posWS, half4(1, 1, 1, 1));
                    L += l.color * (l.distanceAttenuation * l.shadowAttenuation * smoothstep(-0.1, 0.35, dot(nW, l.direction)));
                LIGHT_LOOP_END
            #endif
                return L;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float part = i.partAlong.x;
                float s = i.partAlong.y;
                float3 nW = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 L = GooLight(i.positionWS, nW, i.positionCS);
                half lum = dot(L, half3(0.3, 0.59, 0.11));

                half3 col;
                if (part > 3.5)                       // smile
                    col = _InkColor.rgb;
                else if (part > 2.5)                  // eye highlight: stays a highlight in dim racks, never glows
                    col = _ShineColor.rgb * clamp(lum, 0.7, 0.98);
                else if (part > 1.5)                  // eye: ink dot with a faint shading
                    col = _EyeColor.rgb * lerp(0.85, 1.3, saturate(dot(nW, V)));
                else
                {
                    // Dark hue-shifted swirls that drift slowly through the goo (rest space: they ride along).
                    float3 q = i.restOS * 1000.0;     // millimeters
                    float t = _Time.y * 0.5 + _GloopSeed;
                    float ang = atan2(q.z, q.x);
                    float sw = sin(ang * 2.0 + q.y * 0.17 + t + 1.4 * sin(q.y * 0.085 - t * 0.7 + ang));
                    float aa = max(fwidth(sw), 1e-3);
                    float swirlMask = saturate((sw - 0.45) / aa + 0.5) * (part < 0.5 ? 0.85 : 0.6);
                    // Keep the face clear (a dark band over the eyes read as angry brows).
                    float front = -i.restOS.z / max(length(i.restOS.xz), 1e-4);
                    float faceZone = smoothstep(0.15, 0.55, front) * smoothstep(0.020, 0.027, i.restOS.y) * (1.0 - smoothstep(0.060, 0.066, i.restOS.y));
                    if (part < 0.5) swirlMask *= 1.0 - faceZone;
                    half3 albedo = _BaseColor.rgb;
                    if (part > 0.5) albedo = lerp(albedo, _SwirlColor.rgb, 0.45 * s);   // tendrils darken toward the tip
                    albedo = lerp(albedo, _SwirlColor.rgb, swirlMask);

                    // Soft shoulder on very bright light (rack lights right above): keeps the hero color saturated.
                    half3 Lc = L / (1.0 + 0.35 * max(lum - 1.0, 0.0));
                    col = albedo * Lc;

                    // Glossy ooze: one crisp highlight up-left as seen from the camera, on the body only above the eyes (next to an eye a white spot read as a white eye shape).
                    float3 up = UNITY_MATRIX_V[1].xyz, right = UNITY_MATRIX_V[0].xyz;
                    float3 key = normalize(V + 0.85 * up - 0.4 * right);
                    float sp = dot(nW, key);
                    float spAA = max(fwidth(sp), 1e-3);
                    float spec = saturate((sp - (part < 0.5 ? 0.93 : 0.975)) / spAA + 0.5);
                    if (part < 0.5) spec *= smoothstep(0.050, 0.054, i.restOS.y);
                    col = lerp(col, lerp(albedo, _ShineColor.rgb, 0.8) * clamp(lum * 1.1, 0.55, 0.98), spec * 0.7);

                    // Thin ink rim (the Comic Ink pass does not see it behind the glass).
                    float rim = 1.0 - saturate(dot(nW, V));
                    float rAA = max(fwidth(rim), 1e-3);
                    float ink = saturate((rim - (part < 0.5 ? 0.80 : 0.88)) / rAA + 0.5);
                    col = lerp(col, _InkColor.rgb, ink * lerp(0.4, 0.9, saturate(_TH_ComicAmount)));
                }
                // Hue-preserving cap (a per-channel clamp washed the goo out to pastel under the bright rack lights),
                // still under the bloom threshold (1.35).
                half peak = max(col.r, max(col.g, col.b));
                col *= peak > 1.1 ? 1.1 / peak : 1.0;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
