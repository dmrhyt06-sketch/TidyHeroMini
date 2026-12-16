// City birds (pigeons, gulls): one shared low-poly mesh (CityBirdMesh) with the wing fold done in the vertex shader.
// Every bird is its own MeshRenderer with a property block (GPU instanced): wing joint angles (shoulder, elbow, wrist:
// flap around the body axis + sweep back), head bob, tail spread and the palette / pattern of its variant.
// Flat cartoon look: two cel bands from the sun + SH ambient, patterns drawn per pixel from the mesh's uvs, its own fog
// amount so a flock still reads in the haze. Cull Off (normals flipped on back faces) so winding never matters.
Shader "TidyHero/CityBird"
{
    Properties
    {
        _Ink ("Ink", Color) = (0.17, 0.14, 0.24, 1)
        _FogKeep ("Kept through fog", Range(0, 1)) = 0.78
        _RimInk ("Rim ink", Range(0, 1)) = 0.35
        _OutlineNear ("Outline px @1080p (near)", Float) = 2.2
        _OutlineFar ("Outline px @1080p (far)", Float) = 1.1
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _Ink;
        half _FogKeep;
        half _RimInk;
        float _OutlineNear;
        float _OutlineFar;
    CBUFFER_END

    UNITY_INSTANCING_BUFFER_START(BirdProps)
        UNITY_DEFINE_INSTANCED_PROP(float4, _WingA)     // shoulder flap, elbow flap, wrist flap, shoulder sweep (radians)
        UNITY_DEFINE_INSTANCED_PROP(float4, _WingB)     // elbow sweep, wrist sweep, head bob (m), tail spread
        UNITY_DEFINE_INSTANCED_PROP(float4, _Shape)     // span scale, wing tip start (0-1), tail band, neck band
        UNITY_DEFINE_INSTANCED_PROP(float4, _Pat)       // wing bars, checker, mirror spot, bill spot
        UNITY_DEFINE_INSTANCED_PROP(float4, _Look)      // beak length, tail length, -, -
        UNITY_DEFINE_INSTANCED_PROP(float4, _ColBody)
        UNITY_DEFINE_INSTANCED_PROP(float4, _ColBelly)
        UNITY_DEFINE_INSTANCED_PROP(float4, _ColHead)
        UNITY_DEFINE_INSTANCED_PROP(float4, _ColWing)
        UNITY_DEFINE_INSTANCED_PROP(float4, _ColTip)
        UNITY_DEFINE_INSTANCED_PROP(float4, _ColAccent)
        UNITY_DEFINE_INSTANCED_PROP(float4, _ColBeak)
        UNITY_DEFINE_INSTANCED_PROP(float4, _ColEye)
    UNITY_INSTANCING_BUFFER_END(BirdProps)

    #define BIRD_PROP(n) UNITY_ACCESS_INSTANCED_PROP(BirdProps, n)

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 uv0 : TEXCOORD0;   // region, span (or length) fraction, chord fraction, top surface
        float4 uv1 : TEXCOORD1;   // side (-1 / 0 / 1), wing segment (0 arm, 1 forearm, 2 hand)
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 normalWS : TEXCOORD0;
        float3 positionWS : TEXCOORD1;
        float4 uv0 : TEXCOORD2;
        float3 restOS : TEXCOORD3;
        float3 normalOS : TEXCOORD4;
        float fog : TEXCOORD5;
        UNITY_VERTEX_INPUT_INSTANCE_ID
        UNITY_VERTEX_OUTPUT_STEREO
    };

    // Rest pivots of the right wing's joints (mesh units, before the span scale).
    static const float ShoulderX = 0.04;
    static const float ElbowX = 0.15;
    static const float WristX = 0.24;
    static const float PivotY = 0.025;
    static const float PivotZ = 0.03;

    void Joint(inout float3 p, inout float3 n, float3 pivot, float sweep, float flap)
    {
        p -= pivot;
        float cs = cos(sweep), sn = sin(sweep);
        p = float3(p.x * cs + p.z * sn, p.y, -p.x * sn + p.z * cs);   // sweep: the outer wing swings back
        n = float3(n.x * cs + n.z * sn, n.y, -n.x * sn + n.z * cs);
        float cf = cos(flap), sf = sin(flap);
        p = float3(p.x * cf - p.y * sf, p.x * sf + p.y * cf, p.z);     // flap: the outer wing lifts
        n = float3(n.x * cf - n.y * sf, n.x * sf + n.y * cf, n.z);
        p += pivot;
    }

    void Deform(Attributes v, out float3 p, out float3 n)
    {
        p = v.positionOS.xyz;
        n = v.normalOS;
        float region = v.uv0.x;
        float side = v.uv1.x;

        if (abs(side) > 0.5)
        {
            float4 wa = BIRD_PROP(_WingA);
            float4 wb = BIRD_PROP(_WingB);
            float span = BIRD_PROP(_Shape).x;
            float seg = v.uv1.y;
            // Mirror into the right wing, stretch the span, fold the joints outermost first, mirror back.
            p.x *= side; n.x *= side;
            p.x = ShoulderX + (p.x - ShoulderX) * span;
            float elbowX = ShoulderX + (ElbowX - ShoulderX) * span;
            float wristX = ShoulderX + (WristX - ShoulderX) * span;
            if (seg > 1.5) Joint(p, n, float3(wristX, PivotY, PivotZ), wb.y, wa.z);
            if (seg > 0.5) Joint(p, n, float3(elbowX, PivotY, PivotZ), wb.x, wa.y);
            Joint(p, n, float3(ShoulderX, PivotY, PivotZ), wa.w, wa.x);
            p.x *= side; n.x *= side;
        }
        else if (region > 5.5) // tail fan: spread and length
        {
            float4 look = BIRD_PROP(_Look);
            p.x *= BIRD_PROP(_WingB).w;
            p.z = -0.13 + (p.z + 0.13) * look.y;
        }
        else
        {
            // Head, beak and eyes bob a little; the neck blends into it.
            float bob = BIRD_PROP(_WingB).z;
            float w = region > 0.5 ? 1.0 : smoothstep(0.07, 0.13, p.z);
            if (region > 1.5 && region < 2.5) p.z = 0.212 + max(p.z - 0.212, 0.0) * BIRD_PROP(_Look).x + min(p.z - 0.212, 0.0);
            p.z += bob * w;
            p.y += bob * 0.35 * w;
        }
    }

    Varyings Vert(Attributes input)
    {
        Varyings o = (Varyings)0;
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_TRANSFER_INSTANCE_ID(input, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float3 p, n;
        Deform(input, p, n);
        o.positionWS = TransformObjectToWorld(p);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(n);
        o.normalOS = n;
        o.uv0 = input.uv0;
        o.restOS = input.positionOS.xyz;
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
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            /// 1 inside |x - c| < w, anti-aliased.
            float Band(float x, float c, float w)
            {
                float aa = max(fwidth(x), 1e-4);
                return saturate((w - abs(x - c)) / aa + 0.5);
            }

            float Above(float x, float edge)
            {
                float aa = max(fwidth(x), 1e-4);
                return saturate((x - edge) / aa + 0.5);
            }

            half3 Albedo(Varyings i)
            {
                float region = round(i.uv0.x);
                float span = i.uv0.y, chord = i.uv0.z;
                bool top = i.uv0.w > 0.5;
                float4 shape = BIRD_PROP(_Shape);
                float4 pat = BIRD_PROP(_Pat);
                half3 body = BIRD_PROP(_ColBody).rgb, belly = BIRD_PROP(_ColBelly).rgb, tip = BIRD_PROP(_ColTip).rgb;

                if (region < 0.5) // body: back colour, light belly, iridescent neck band
                {
                    half3 c = lerp(body, belly, smoothstep(0.2, -0.45, normalize(i.normalOS).y));
                    float neck = Band(i.restOS.z, 0.105, 0.03) * shape.w;
                    half3 accent = BIRD_PROP(_ColAccent).rgb;
                    accent = lerp(accent, accent.gbr * 0.9 + 0.08, 0.25 + 0.25 * sin(i.restOS.y * 90.0)); // a faint two-tone shimmer
                    c = lerp(c, accent, neck);
                    return lerp(c, BIRD_PROP(_ColHead).rgb, smoothstep(0.11, 0.135, i.restOS.z));
                }
                if (region < 1.5) return BIRD_PROP(_ColHead).rgb;
                if (region < 2.5) // beak (gull: a red spot under the tip)
                {
                    half3 c = BIRD_PROP(_ColBeak).rgb;
                    float spot = pat.w * Above(i.restOS.z, 0.238) * Above(0.067 - i.restOS.y, 0.0);
                    return lerp(c, half3(0.87, 0.35, 0.22), spot);
                }
                if (region < 3.5) return BIRD_PROP(_ColEye).rgb;
                if (region < 4.5) return _Ink.rgb;
                if (region < 5.5) // wings
                {
                    half3 c = BIRD_PROP(_ColWing).rgb;
                    if (top)
                    {
                        float inner = 1.0 - Above(span, 0.52);
                        float bars = max(Band(chord, 0.56, 0.06), Band(chord, 0.8, 0.055)) * inner * pat.x;
                        c = lerp(c, tip, bars);
                        float cells = floor(span * 9.0) + floor(chord * 4.0 + floor(span * 9.0) * 0.5);
                        float check = frac(cells * 0.5) * 2.0 * pat.y * (1.0 - Above(span, shape.y - 0.02));
                        c = lerp(c, c * half3(0.74, 0.7, 0.74), check);
                        // Feather lines on the hand (fade with distance: fwidth widens them)
                        float feather = Band(frac(span * 11.0), 0.5, 0.06) * Above(span, 0.62) * Above(chord, 0.35) * 0.25;
                        c = lerp(c, tip, feather * saturate(0.08 / max(fwidth(span * 11.0), 1e-3) - 0.5));
                    }
                    else
                    {
                        c = lerp(c, belly, 0.4); // lighter underwing: reads from below
                    }
                    float tipMask = Above(span + chord * 0.12, shape.y);
                    c = lerp(c, tip, tipMask);
                    float mirror = pat.z * Band(length(float2((span - 0.93) * 3.0, chord - 0.42)), 0.0, 0.13);
                    return lerp(c, belly, mirror);
                }
                // tail fan with a dark end band
                return lerp(body, tip, Above(span, 1.0 - shape.z) * step(0.01, shape.z));
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                if (dot(n, V) < 0) n = -n; // thin wing plates: always light the face we see
                half3 alb = Albedo(i);

                Light ml = GetMainLight();
                float ndl = dot(n, ml.direction);
                float cel = smoothstep(-0.1, 0.08, ndl) * 0.7 + smoothstep(0.38, 0.55, ndl) * 0.3;
                half3 amb = SampleSH(n);
                // Friendly mid values: a lifted shadow side, the sun capped below the bloom threshold (white gulls).
                half3 light = min(amb * 1.1 + ml.color * (0.2 + 0.8 * cel) * 0.5, 1.3);
                half3 col = alb * light;

                float fr = 1.0 - saturate(abs(dot(n, V)));
                col = lerp(col, _Ink.rgb, pow(fr, 5.0) * _RimInk);

            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                float vis = ComputeFogIntensity(i.fog);
                col = lerp(unity_FogColor.rgb, col, pow(vis, 1.0 - _FogKeep));
            #endif
                return half4(col, 1);
            }
            ENDHLSL
        }

        // Inverted-hull ink outline (constant pixel width): the Comic Ink pass only outlines near things against the
        // sky, so without this a passing flock had no ink at all. Eyes get none.
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            struct OutlineV
            {
                float4 positionCS : SV_POSITION;
                float fog : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            OutlineV OutlineVert(Attributes input)
            {
                OutlineV o = (OutlineV)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p, n;
                Deform(input, p, n);
                float3 posWS = TransformObjectToWorld(p);
                float3 nWS = TransformObjectToWorldNormal(n);
                float4 cs = TransformWorldToHClip(posWS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float dist = length(posWS - GetCameraPositionWS());
                float region = input.uv0.x;
                float px = lerp(_OutlineNear, _OutlineFar, smoothstep(4.0, 120.0, dist)) * max(_ScreenParams.y / 1080.0, 0.5);
                // Never more than ~6 % of the bird's size on screen: a far bird keeps its colours instead of
                // becoming an ink blot.
                float objScale = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float birdPx = objScale * 0.8 * UNITY_MATRIX_P[1][1] * _ScreenParams.y * 0.5 / max(dist, 0.1);
                px = min(px, max(birdPx * 0.06, 0.45)) * (region > 2.5 && region < 4.5 ? 0.0 : 1.0);
                cs.xy += normalize(nCS + 1e-6) * px * 2.0 / _ScreenParams.xy * cs.w;
                o.positionCS = cs;
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }

            half4 OutlineFrag(OutlineV i) : SV_Target
            {
                half3 col = _Ink.rgb;
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                col = lerp(unity_FogColor.rgb, col, pow(ComputeFogIntensity(i.fog), 1.0 - _FogKeep));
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
