// Small lamp lenses (soffit downlights, hall ring spots, rack LED bars; Environment/LampLenses.cs) as area-correct,
// anti-aliased shapes instead of thin HDR boxes: a lens a few pixels high (a 16 cm disc at 16 m is ~1.5 px, a rack bar's
// 4-5 cm strip ~1 px) has no stable pixel coverage without MSAA, so it blinked on and off while the player walked.
// Every lens is one quad: a disc = its projected ellipse, a bar = a ribbon of its projected width. A lens thinner than
// ~1.4 px is drawn 1.4 px wide with its brightness scaled by the true coverage (so its total light is constant), edges are a
// 1 px box filter, and a lens under ~6 px loses its HDR gain (tonemapping and bloom would turn partial coverage back into
// on/off). Transparent queue right after the Comic Ink pass; depth-tested, pulled a few cm toward the camera.
// Vertex data: POSITION = disc center / bar end, NORMAL = bar axis (0 = disc), uv0 = corner x, corner y, disc radius or bar
// half depth, half thickness; uv1 = bar cross axis (xyz), bar length.
Shader "TidyHero/LampLens"
{
    Properties
    {
        [HDR] _LensColor ("Lens color (HDR)", Color) = (2, 2, 2, 1)
        _SmallMax ("Brightest channel of a tiny lens", Float) = 1.15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _LensColor;
                float _SmallMax;
            CBUFFER_END
            float _TH_XRay;
            float4 _TH_XRayTint;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 axis : NORMAL;
                float4 data : TEXCOORD0;
                float4 cross : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 shape : TEXCOORD0;   // disc: px offset, px radii; bar: meters along, px across, half length (m), half width (px)
                float4 extra : TEXCOORD1;   // alpha gain, is bar, size px, fog
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 cam = GetCameraPositionWS();
                float3 toP = p - cam;
                float dist = max(length(toP), 1e-3);
                float3 V = toP / dist;
                float viewZ = max(-TransformWorldToView(p).z, 0.05);
                float pxW = viewZ * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);   // meters per pixel there
                float sinE = V.y;                                  // > 0: seen from below
                float cosE = sqrt(saturate(1.0 - sinE * sinE));
                float visible = smoothstep(0.0, 0.015, sinE);      // the housing hides it from above
                float2 corner = v.data.xy;
                float bias;

                if (dot(v.axis, v.axis) < 0.25)
                {
                    float3 h = float3(-V.z, 0.0, V.x);
                    float hl = length(h);
                    float3 right = hl > 1e-3 ? h / hl : float3(1, 0, 0);
                    float3 up = cross(V, right);
                    float2 r = float2(v.data.z, v.data.z * abs(sinE) + v.data.w * cosE) / pxW;
                    float2 d = max(r, 0.7);
                    p += (right * corner.x * (d.x + 1.0) + up * corner.y * (d.y + 1.0)) * pxW;
                    o.shape = float4(corner * (d + 1.0), d);
                    o.extra = float4(visible * (r.x / d.x) * (r.y / d.y), 0.0, 2.0 * min(r.x, r.y), 0.0);
                    bias = v.data.z * 1.1 + 0.03 + v.cross.w;   // cross.w = extra pull (pendant bulbs: past their cage)
                }
                else
                {
                    float3 side = cross(v.axis, V);
                    float sl = length(side);
                    side = sl > 1e-3 ? side / sl : v.cross.xyz;
                    float r = (abs(dot(side, v.cross.xyz)) * v.data.z + abs(side.y) * v.data.w) / pxW;
                    float d = max(r, 0.7);
                    p += v.axis * corner.x * pxW + side * corner.y * (d + 1.0) * pxW;
                    o.shape = float4(corner.x * (v.cross.w * 0.5 + pxW), corner.y * (d + 1.0), v.cross.w * 0.5, d);
                    o.extra = float4(visible * r / d, 1.0, 2.0 * r, 0.0);
                    bias = 0.06;
                }

                float4 clip = TransformWorldToHClip(p);
                float4 pulled = TransformWorldToHClip(p - V * min(bias, dist * 0.3));
                if (clip.w > 0.05 && pulled.w > 0.05) clip.z = pulled.z / pulled.w * clip.w;
                o.positionCS = clip;
                o.extra.w = ComputeFogFactor(clip.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float cov;
                if (i.extra.y < 0.5)
                {
                    float2 d = i.shape.zw;
                    float k1 = length(i.shape.xy / d);
                    float k2 = length(i.shape.xy / (d * d));
                    cov = k1 < 0.05 ? 1.0 : saturate(0.5 - k1 * (k1 - 1.0) / max(k2, 1e-5));
                }
                else
                {
                    cov = saturate(i.shape.w + 0.5 - abs(i.shape.y));
                    float fw = max(fwidth(i.shape.x), 1e-4);
                    cov *= saturate((i.shape.z - abs(i.shape.x)) / fw + 0.5);
                }
                float3 col = _LensColor.rgb;
                float top = max(col.r, max(col.g, col.b));
                // Partly covered pixels have no HDR gain either (a half covered 2.6 would still tonemap to white).
                col *= lerp(min(1.0, _SmallMax / max(top, 1e-3)), 1.0, smoothstep(2.5, 8.0, i.extra.z) * cov * cov * cov);
                col = MixFog(col, i.extra.w);
                if (_TH_XRay > 0.001)
                {
                    float lum = saturate(dot(col, float3(0.2126, 0.7152, 0.0722)));
                    float tl = max(dot(_TH_XRayTint.rgb, float3(0.2126, 0.7152, 0.0722)), 0.05);
                    col = lerp(col, _TH_XRayTint.rgb / tl * lum, 0.76 * _TH_XRay);
                }
                float a = cov * i.extra.x;
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
