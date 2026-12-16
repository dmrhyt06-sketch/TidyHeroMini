// Hero figures for the world events (HeroFigureBuilder / HeroFigure): one skinned mesh per look, one shared material,
// every colour from a property block. The mesh only carries part ids (uv1.x: 0 body, 1 hair, 2 fins / blades / pads,
// 3 cape, 4 emblem plate, 5 emblem symbol, 6 leaf glider), limb kinds (uv1.y: 0 torso, 1 arm, 2 leg, 3 head, 4 neck),
// limb coordinates (uv0: cos / sin around the limb, t along it; cape: u, v) and the rest position (uv2). Everything
// else is drawn per pixel: the face (domino mask, visor band, helmet slits, smile), belt + buckle, gloves, metal
// cuffs, boots, side stripes, the torso design and Cinderveil's glowing lines (the only emissive bits, capped just
// above the bloom threshold). Flat cartoon light: two cel bands from the sun + SH ambient (like the city birds), its
// own fog amount, cape ripples in the vertex shader, and its own inverted-hull ink outline (the Comic Ink pass only
// outlines near things against the sky).
Shader "TidyHero/HeroFigure"
{
    Properties
    {
        _ColSuit ("Suit", Color) = (0.49, 0.25, 0.62, 1)
        _ColSuit2 ("Suit 2", Color) = (0.35, 0.17, 0.47, 1)
        _ColSkin ("Skin", Color) = (0.85, 0.6, 0.45, 1)
        _ColMask ("Mask", Color) = (0.3, 0.15, 0.4, 1)
        _ColCowl ("Cowl / helmet", Color) = (0.49, 0.25, 0.62, 1)
        _ColVisor ("Visor", Color) = (0.9, 0.95, 0.95, 1)
        _ColHair ("Hair", Color) = (0.3, 0.2, 0.25, 1)
        _ColHair2 ("Hair tips", Color) = (0.3, 0.2, 0.25, 1)
        _ColExtra ("Fins / pads", Color) = (0.9, 0.7, 0.3, 1)
        _ColGlove ("Gloves", Color) = (0.35, 0.17, 0.47, 1)
        _ColBoot ("Boots", Color) = (0.35, 0.17, 0.47, 1)
        _ColBelt ("Belt", Color) = (0.89, 0.67, 0.28, 1)
        _ColMetal ("Metal (cuffs, buckle)", Color) = (0.89, 0.67, 0.28, 1)
        _ColStripe ("Stripes", Color) = (0.89, 0.67, 0.28, 1)
        _ColCapeOut ("Cape outside", Color) = (0.3, 0.18, 0.5, 1)
        _ColCapeIn ("Cape lining", Color) = (0.89, 0.67, 0.28, 1)
        _ColPlate ("Emblem plate", Color) = (0.95, 0.9, 0.77, 1)
        _ColEmblem ("Emblem symbol", Color) = (0.49, 0.25, 0.62, 1)
        _ColGlow ("Glow lines", Color) = (1, 0.36, 0.22, 1)
        _Ink ("Ink", Color) = (0.17, 0.14, 0.24, 1)
        _Face ("Face: style, cowl, smile, -", Vector) = (0, 0, 1, 0)
        _Torso ("Torso: design, belt, flank stripe, -", Vector) = (0, 1, 0, 0)
        _Limb ("Limb: glove t, boot t, cuffs, emblem glows", Vector) = (0.95, 0.72, 1, 0)
        _Stripe ("Stripes: on, width, zigzag, glow", Vector) = (0, 0.2, 0, 0)
        _Cape ("Cape: edge trim, edge glows, -, -", Vector) = (0, 0, 0, 0)
        _Hands ("Open hands: right, left", Vector) = (0, 0, 0, 0)
        _HeadC ("Head centre (rest) + scale", Vector) = (0, 1.75, 0, 1)
        _Flutter ("Cape flutter: amp, rate, -, -", Vector) = (0.02, 6, 0, 0)
        _Misc ("Glow gain, fog keep, outline px, figure height", Vector) = (1.6, 0.8, 2.0, 1.9)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _ColSuit, _ColSuit2, _ColSkin, _ColMask, _ColCowl, _ColVisor, _ColHair, _ColHair2, _ColExtra;
        half4 _ColGlove, _ColBoot, _ColBelt, _ColMetal, _ColStripe, _ColCapeOut, _ColCapeIn, _ColPlate, _ColEmblem, _ColGlow, _Ink;
        float4 _Face, _Torso, _Limb, _Stripe, _Cape, _HeadC, _Flutter, _Misc, _Hands;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 uv0 : TEXCOORD0;
        float4 uv1 : TEXCOORD1;   // part, head flag, torso cos, torso sin
        float3 uv2 : TEXCOORD2;   // rest position
        float4 uv3 : TEXCOORD3;   // body net region weights: torso, arm, leg, hard extra
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 normalWS : TEXCOORD0;
        float3 positionWS : TEXCOORD1;
        float4 uv0 : TEXCOORD2;
        float4 uv1 : TEXCOORD3;
        float3 rest : TEXCOORD4;
        float fog : TEXCOORD5;
        float4 region : TEXCOORD6;
    };

    /// Parts 7 / 8 = fist / open palm of one side (uv1.z); only the one in use is drawn.
    bool Hidden(Attributes v)
    {
        if (v.uv1.x < 6.5 || v.uv1.x > 8.5) return false;
        float open = v.uv1.z > 0 ? _Hands.x : _Hands.y;
        return (v.uv1.x > 7.5) != (open > 0.5);
    }

    void Deform(Attributes v, out float3 p, out float3 n)
    {
        p = v.positionOS.xyz;
        n = v.normalOS;
        if (abs(v.uv1.x - 3.0) < 0.5) // cape ripples, growing toward the hem
        {
            float u = v.uv0.x, t = v.uv0.y;
            float ph = _Time.y * _Flutter.y;
            float w = sin(ph + t * 7.5 + u * 2.2) + 0.55 * sin(ph * 1.73 + t * 13.0 - u * 3.1);
            p += n * w * _Flutter.x * pow(saturate(t), 1.3);
        }
    }

    Varyings Vert(Attributes input)
    {
        Varyings o = (Varyings)0;
        float3 p, n;
        Deform(input, p, n);
        o.positionWS = TransformObjectToWorld(p);
        o.positionCS = Hidden(input) ? float4(2, 2, 2, 1) : TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(n);
        o.uv0 = input.uv0;
        o.uv1 = input.uv1;
        o.rest = input.uv2;
        o.region = input.uv3;
        o.fog = ComputeFogFactor(o.positionCS.z);
        return o;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            /// 1 where d < 0 (d = a signed distance-like value), anti-aliased.
            float Inside(float d)
            {
                float aa = max(fwidth(d), 1e-5);
                return saturate(-d / aa + 0.5);
            }

            float Tri(float x) { return abs(frac(x) - 0.5) * 4.0 - 1.0; }

            half3 FaceColor(float3 rest, inout half glow)
            {
                float3 h = (rest - _HeadC.xyz) / _HeadC.w;
                float style = _Face.x, cowl = _Face.y;
                half3 c = _ColSkin.rgb;
                const float eyeY = -0.006;
                float ax = abs(h.x);
                float front = Inside(0.022 - h.z);

                // Cowl / helmet: the upper head (and the sides) covered, the lower face open (helmet: all covered).
                if (cowl > 1.5) c = _ColCowl.rgb;
                else if (cowl > 0.5)
                {
                    float open = Inside(h.y + 0.03) * Inside(ax - 0.068) * front;
                    c = lerp(_ColCowl.rgb, c, open);
                }

                if (style < 1.5) // domino mask; style 0: white lenses, 1: big friendly eyes
                {
                    bool eyes = style > 0.5;
                    float bandH = (eyes ? 0.040 : 0.034) - 0.014 * smoothstep(0.03, 0.09, ax);
                    float mask = length(float2(ax / 0.092, (h.y - eyeY) / bandH)) - 1.0;
                    c = lerp(c, _ColMask.rgb, Inside(mask) * front);
                    float ey = h.y - eyeY - 0.002 - (eyes ? 0.0 : (ax - 0.037) * 0.2);
                    float eye = length(float2((ax - 0.038) / (eyes ? 0.0265 : 0.026), ey / (eyes ? 0.027 : 0.0165))) - 1.0;
                    c = lerp(c, half3(0.97, 0.96, 0.92), Inside(eye) * front);
                    if (eyes)
                    {
                        float pupil = length(float2(ax - 0.036, (h.y - eyeY) * 0.85)) - 0.0145;
                        c = lerp(c, _Ink.rgb, Inside(pupil) * front);
                        float hi = length(float2(h.x - sign(h.x) * 0.036 - 0.005, h.y - eyeY - 0.008)) - 0.0052;
                        c = lerp(c, half3(1, 1, 1), Inside(hi) * front);
                    }
                    float brow = abs(h.y - (eyeY + (eyes ? 0.054 : 0.046) - 7.0 * (ax - 0.042) * (ax - 0.042))) - 0.0042;
                    c = lerp(c, _ColHair.rgb, Inside(brow) * Inside(abs(ax - 0.040) - 0.025) * front);
                }
                else if (style < 2.5) // visor band all around the head, with a glint
                {
                    float band = abs(h.y - eyeY) - 0.027;
                    c = lerp(c, _ColVisor.rgb, Inside(band));
                    float glint = abs(h.y - eyeY - 0.013 + h.x * 0.06) - 0.0032;
                    c = lerp(c, lerp(_ColVisor.rgb, half3(1, 1, 1), 0.65), Inside(glint) * front * Inside(abs(h.x - 0.02) - 0.038));
                }
                else // Cinderveil: a smooth full helm split by one off-centre ember crack from brow to jaw (no eye slits)
                {
                    float xc = 0.026 + 0.011 * Tri(h.y * 13.0) - h.y * 0.12;
                    float taper = saturate((h.y + 0.098) / 0.03) * saturate((0.085 - h.y) / 0.03);
                    float m = Inside(abs(h.x - xc) - (0.0085 * taper + 0.0015)) * Inside(abs(h.y + 0.006) - 0.09);
                    float bc = -0.004 + 0.008 * Tri(h.x * 17.0) - (h.x - 0.026) * 0.6; // one short branch toward the temple
                    m = max(m, Inside(abs(h.y - bc) - 0.004) * Inside(0.026 - h.x) * Inside(h.x - 0.072));
                    m *= front;
                    glow = max(glow, m);
                    c = lerp(c, _ColGlow.rgb, m);
                }

                if (_Face.z > 0.5 && cowl < 1.5)
                {
                    float x2 = h.x * h.x, mf = Inside(0.05 - h.z);
                    if (_Face.z > 1.5) // open smile: dark mouth, teeth on top, tongue
                    {
                        float top = -0.054 + 5.0 * x2, low = -0.090 + 30.0 * x2;
                        float m = Inside(h.y - top) * Inside(low - h.y) * Inside(ax - 0.036) * mf;
                        half3 mouth = lerp(half3(0.28, 0.07, 0.11), half3(0.86, 0.36, 0.38), Inside(length(float2(h.x / 0.022, (h.y + 0.092) / 0.016)) - 1.0));
                        mouth = lerp(mouth, half3(0.97, 0.96, 0.93), Inside(top - 0.0115 - h.y));
                        c = lerp(c, mouth, m);
                        c = lerp(c, _Ink.rgb, Inside(abs(h.y - top) - 0.0022) * Inside(ax - 0.037) * mf);
                        c = lerp(c, _Ink.rgb, Inside(abs(h.y - low) - 0.0026) * Inside(ax - 0.0365) * mf);
                    }
                    else // closed confident smile, lifted on one side
                    {
                        float y = -0.066 + 12.0 * x2 + h.x * 0.12;
                        c = lerp(c, _Ink.rgb * 1.2, Inside(abs(h.y - y) - 0.0032) * Inside(ax - 0.032) * mf);
                    }
                }
                return c;
            }
            half3 StripeOver(half3 c, float4 uv, inout half glow)
            {
                if (_Stripe.x < 0.5) return c;
                float a = atan2(uv.y, uv.x) - 1.5708 + _Stripe.z * Tri(uv.z * 4.0);
                float m = Inside(abs(a) - _Stripe.y);
                glow = max(glow, m * _Stripe.w);
                return lerp(c, _ColStripe.rgb, m);
            }

            half3 Albedo(Varyings i, bool frontFace, out half glow)
            {
                glow = 0;
                float part = round(i.uv1.x);
                // Body net: the region with the largest weight (0 torso / neck, 1 arm, 2 leg, 5 hard extra); head net: 3.
                float4 rg = i.region;
                float kind = i.uv1.y > 0.5 ? 3.0 : (rg.w > max(rg.x, max(rg.y, rg.z)) ? 5.0 : (rg.y > max(rg.x, rg.z) ? 1.0 : (rg.z > rg.x ? 2.0 : 0.0)));
                if (part < 0.5 && kind > 4.5) return _ColExtra.rgb;
                float3 r = i.rest;
                if (part > 0.5)
                {
                    if (part < 1.5)
                        return lerp(_ColHair.rgb, _ColHair2.rgb, smoothstep(_HeadC.y + 0.06, _HeadC.y + 0.2, r.y));
                    if (part < 2.5) return _ColExtra.rgb;
                    if (part < 3.5)
                    {
                        half3 c = frontFace ? _ColCapeOut.rgb : _ColCapeIn.rgb;
                        float edge = max(Inside(0.92 - abs(i.uv0.x)), Inside(0.945 - i.uv0.z)) * _Cape.x;
                        glow = max(glow, edge * _Cape.y);
                        return lerp(c, _ColStripe.rgb, edge);
                    }
                    if (part < 4.5) return _ColPlate.rgb;
                    if (part < 5.5) { glow = _Limb.w; return _ColEmblem.rgb; }
                    if (part > 8.5) return _ColMetal.rgb; // clasps, glider stems
                    if (part > 6.5) return _ColGlove.rgb;
                    // leaf glider: midrib + rim veins
                    float rib = Inside(abs(r.x) - 0.016);
                    float vein = Inside(abs(frac(r.z * 4.0 + abs(r.x) * 5.0) - 0.5) - 0.04) * Inside(abs(r.x) - 0.2) * 0.7;
                    return lerp(_ColExtra.rgb, _ColSuit2.rgb, saturate(rib + vein));
                }

                if (kind > 2.5 && kind < 3.5) return FaceColor(r, glow);
                if (kind < 0.5 && _Face.y > 1.5 && r.y > 1.435 && abs(r.x) < 0.12) return _ColCowl.rgb; // helmeted neck

                half3 c = _ColSuit.rgb;
                float4 uv = i.uv0;
                float design = _Torso.x;
                if (design > 3.5 && kind != 1.0) c = lerp(c, _ColSuit2.rgb, Inside(r.y - 0.965)); // waver: jacket + trousers
                // Rest-position features are drawn across limb-kind borders (the kind is per vertex, so a border
                // cuts through triangles): yoke on torso + neck + upper arms, belt on torso + hips of the legs.
                if (design > 0.5 && design < 1.5 && kind < 1.5)
                    c = lerp(c, _ColSuit2.rgb, Inside(1.378 - 0.035 * saturate(r.z / 0.1) - r.y));
                if (_Torso.y > 0.5 && (kind < 0.5 || (kind > 1.5 && kind < 2.5)))
                    c = lerp(c, _ColBelt.rgb, Inside(abs(r.y - 0.965) - 0.0285));
                float4 tuv = float4(i.uv1.z, i.uv1.w, r.y, 0); // torso coordinates
                if (kind < 0.5) // torso, neck
                {
                    if (design > 1.5 && design < 2.5) // side panels
                        c = lerp(c, _ColSuit2.rgb, Inside(0.74 - abs(tuv.y)) * Inside(r.y - 1.31));
                    else if (design > 2.5 && design < 3.5) // Cinderveil: one jagged ember crack from shoulder to hip (front)
                    {
                        float k = (r.y - 0.99) / 0.37;
                        float xc = lerp(0.10, -0.15, k) + 0.02 * Tri(r.y * 9.0);
                        float m = Inside(abs(r.x - xc) - 0.0085) * Inside(abs(k - 0.5) - 0.5);
                        float xb = xc + (r.y - 1.10) * 0.75; // a branch across the ribs
                        m = max(m, Inside(abs(r.x - xb) - 0.006) * Inside(abs(r.y - 1.165) - 0.065));
                        m *= Inside(0.02 - r.z);
                        glow = max(glow, m);
                        c = lerp(c, _ColGlow.rgb, m);
                    }
                    else if (design > 3.5) // waver: a trim band from the breastbone round the right side
                        c = lerp(c, _ColStripe.rgb, Inside(abs(r.y - 1.115 - 0.42 * max(r.x, 0.0)) - 0.026) * Inside(-0.035 - r.x));                    if (_Torso.z > 0.5) // flank stripe continuing the limb stripes
                    {
                        float a = asin(clamp(abs(tuv.y), 0.0, 1.0)) - 1.5708 + _Stripe.z * Tri(r.y * 4.0);
                        float m = Inside(abs(a) - _Stripe.y) * Inside(r.y - 1.30) * Inside(0.99 - r.y);
                        glow = max(glow, m * _Stripe.w);
                        c = lerp(c, _ColStripe.rgb, m);
                    }
                    if (_Torso.y > 0.5) // buckle
                    {
                        float buckle = Inside(max(abs(r.x) - 0.036, abs(r.y - 0.965) - 0.034)) * Inside(-tuv.x + 0.5);
                        c = lerp(c, _ColMetal.rgb, buckle);
                    }
                    else if (design > 2.5)
                    {
                        float m = 0;
                        glow = max(glow, m);
                        c = lerp(c, _ColGlow.rgb, m);
                    }
                    return c;
                }

                float t = uv.z;
                c = StripeOver(c, uv, glow);
                if (kind < 1.5) // arm
                {
                    float glove = Inside(_Limb.x - t);
                    c = lerp(c, _ColGlove.rgb, glove);
                    if (_Limb.z > 0.5)
                    {
                        c = lerp(c, _ColMetal.rgb, glove);
                        float groove = Inside(abs(t - 0.955) - 0.010) * 0.35;
                        c = lerp(c, c * 0.72, groove);
                    }
                }
                else // leg
                {
                    float boot = Inside(_Limb.y - t);
                    c = lerp(c, _ColBoot.rgb, boot);
                    float top = boot * Inside(t - _Limb.y - 0.068);
                    c = lerp(c, _Limb.z > 0.5 ? _ColMetal.rgb : _ColBoot.rgb * 0.82, top);
                    c = lerp(c, lerp(_ColBoot.rgb, _Ink.rgb, 0.6), Inside(r.y - 0.036)); // sole
                    if (design > 2.5 && design < 3.5) // Cinderveil: a crack down the left thigh
                    {
                        float m = Inside(abs(r.x + 0.10 - 0.014 * Tri(r.y * 10.0)) - 0.006) * Inside(abs(r.y - 0.66) - 0.13) * Inside(-r.z + 0.02);
                        glow = max(glow, m);
                        c = lerp(c, _ColGlow.rgb, m);
                    }
                }
                return c;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half glow;
                half3 alb = Albedo(i, front, glow);

                Light ml = GetMainLight();
                float ndl = dot(n, ml.direction);
                float cel = smoothstep(-0.1, 0.08, ndl) * 0.7 + smoothstep(0.38, 0.55, ndl) * 0.3;
                half3 amb = SampleSH(n);
                half3 light = min(amb * 1.1 + ml.color * (0.2 + 0.8 * cel) * 0.5, 1.3);
                half3 col = alb * light;

                float fr = 1.0 - saturate(abs(dot(n, V)));
                col = lerp(col, _Ink.rgb, pow(fr, 5.0) * 0.35);
                col = lerp(col, alb * _Misc.x, glow); // energy lines: unlit, capped gain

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
                float3 p, n;
                Deform(input, p, n);
                float3 posWS = TransformObjectToWorld(p);
                float3 nWS = TransformObjectToWorldNormal(n);
                float4 cs = TransformWorldToHClip(posWS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float dist = length(posWS - GetCameraPositionWS());
                float px = lerp(_Misc.z, _Misc.z * 0.55, smoothstep(4.0, 150.0, dist)) * max(_ScreenParams.y / 1080.0, 0.5);
                float figPx = _Misc.w * UNITY_MATRIX_P[1][1] * _ScreenParams.y * 0.5 / max(dist, 0.1);
                px = min(px, max(figPx * 0.03, 0.45));
                cs.xy += normalize(nCS + 1e-6) * px * 2.0 / _ScreenParams.xy * cs.w;
                o.positionCS = Hidden(input) ? float4(2, 2, 2, 1) : cs;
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

            half4 NormalsFrag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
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
