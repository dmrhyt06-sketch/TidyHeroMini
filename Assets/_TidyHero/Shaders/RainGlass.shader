// Rain on exterior glass. Drawn as an OVERLAY: a second renderer with the same mesh as the glass, enabled
// by RainOnGlass only while it rains (so dry glass costs nothing and looks exactly as before).
//
// Procedural, anchored to the glass in world space (no screen-space swimming, no texture tiling):
//  - static beads that pop in (impacts), grow slowly and vanish (two grid sizes),
//  - runners: heavy drops that slide down in stick-slip jerks along slightly wobbly paths, leaving a
//    thin wet trail and a line of tiny beads that fade; they wipe the static beads they pass,
//  - dome mode: the surface is a sphere cap; beads + expanding ring splashes from impacts, runners flow
//    downhill along the meridians (faster where it is steep), wet runnels along the steel ribs.
// Every drop is a little lens: it shows a flipped, minified, slightly darker piece of the scene
// (_CameraOpaqueTexture), with a dark rim and a small highlight. Without the opaque texture it fakes it.
//
// Globals (RainOnGlass): _TH_RainIntensity 0..1, _TH_RainTime (s, advances faster in heavy rain),
// _TH_RainWind (world m/s, slants the runners like the falling streaks), _TH_RainOpaque (1 = scene
// color available), _TH_RainSkyColor (fallback tint).
Shader "TidyHero/RainGlass"
{
    Properties
    {
        [Toggle(_RAIN_DOME)] _Dome ("Dome (sphere cap) mode", Float) = 0
        _DomeCenter ("Dome sphere center (world)", Vector) = (0, -1.93, 12, 0)
        _DomeRadius ("Dome sphere radius (m)", Float) = 14.7
        _DomeRibs ("Dome rib count", Float) = 16
        _DropScale ("Drop size", Float) = 1
        _Density ("Drop density", Float) = 1
        _Refraction ("Lens strength (screen uv)", Float) = 0.03
        _WaterTint ("Water tint", Color) = (0.82, 0.9, 0.98, 1)
        _Highlight ("Highlight strength", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "RainGlass"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Back
            Blend One OneMinusSrcAlpha // premultiplied: drops replace the view, highlights add

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _RAIN_DOME
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DomeCenter;
                float _DomeRadius;
                float _DomeRibs;
                float _DropScale;
                float _Density;
                float _Refraction;
                half4 _WaterTint;
                half _Highlight;
                float _Dome;
            CBUFFER_END

            float _TH_RainIntensity;
            float _TH_RainTime;
            float _TH_RainOpaque;
            float4 _TH_RainWind;
            float4 _TH_RainSkyColor;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.screenPos = ComputeScreenPos(p.positionCS);
                return o;
            }

            // ---------------------------------------------------------------- helpers

            // Sine-free hashes (well-known public-domain construction).
            float3 Hash32(float2 p)
            {
                float3 p3 = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return frac((p3.xxy + p3.yzz) * p3.zyx);
            }
            float Hash12(float2 p)
            {
                float3 p3 = frac(p.xyx * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Anti-aliased disc: d = distance / radius (1 at the edge), aa = edge width in the same units.
            float Disc(float d, float aa) { return saturate((1.0 - d) / max(aa, 1e-3) + 0.5); }

            struct Water
            {
                float2 n;     // lens normal in the layer's 2D frame (x = along T, y = along B), |n| ~ 0 centre .. 1 rim
                float mask;   // drop coverage
                float trail;  // thin wet trail / left-behind micro beads
                float wipe;   // where a runner recently passed (static beads are wiped there)
                float size;   // radius in pixels of the drop that won (small drops get no dark rim)
                float tx;     // position across the strongest trail (-1..1): a trail is a thin cylindrical lens
            };

            void Add(inout Water w, float2 n, float mask, float sizePx)
            {
                // Drops rarely overlap; the stronger one wins so the lens shape stays clean.
                float take = step(w.mask, mask);
                w.n = lerp(w.n, n, take);
                w.size = lerp(w.size, sizePx, take);
                w.mask = max(w.mask, mask);
            }

            // Static beads: one per cell (cell in metres). They pop in, grow, then vanish (merge / evaporate).
            void Beads(inout Water w, float2 p, float cell, float rMin, float rMax, float density, float t,
                       float px, float seed, float keep)
            {
                float2 q = p / cell + seed;
                float2 id = floor(q);
                float2 f = frac(q) - 0.5;
                float3 h = Hash32(id);
                float life = 6.0 + 10.0 * h.x;
                float cyc = t / life + h.y;
                float ph = frac(cyc);
                float3 g = Hash32(id + floor(cyc) * 13.17 + seed);
                float2 c = (g.xy - 0.5) * 0.48;                                   // centre stays inside the cell
                float r = lerp(rMin, rMax, g.x * (0.4 + 0.6 * g.y)) / cell;       // radius in cell units
                r *= 0.45 + 0.55 * smoothstep(0.0, 0.7, ph);                      // slowly grows
                float alive = step(g.z, density) * smoothstep(0.0, 0.03, ph) * (1.0 - smoothstep(0.9, 1.0, ph));
                float2 dp = f - c;
                dp.y *= 1.0 + 0.18 * step(0.0, dp.y);                             // a bit flatter on top
                float d = length(dp) / r;
                float m = Disc(d, px / cell / r * 1.3) * alive * keep;
                // tiny beads under a pixel turn into film instead of sparkling
                m *= smoothstep(0.35, 0.9, r * cell / px);
                Add(w, dp / r, m, r * cell / px);
            }

            // Runners: one column of cells (w wide, H tall); each cell sends a drop down it now and then.
            // xs = metres per x unit (dome columns get narrower near the top), slant = sideways drift per metre.
            void Runners(inout Water w, float2 p, float wCol, float H, float rDrop, float density, float speed,
                         float t, float px, float seed, float xs, float slant)
            {
                float2 q = p;
                q.x += slant * p.y;                                               // wind leans the paths
                float cx = q.x / wCol;
                float col = floor(cx);
                float fx = frac(cx) - 0.5;
                float hc = Hash12(float2(col, seed * 7.31));
                float yy = q.y / H + hc;                                          // rows staggered per column
                float row = floor(yy);
                float fy = frac(yy) - 0.5;                                        // -0.5 bottom .. 0.5 top

                float3 h = Hash32(float2(col, row) + seed * 3.17);
                float v = lerp(0.1, 0.42, h.x * h.x) * speed;                     // m/s, very different per drop
                const float span = 2.1;                                           // cycle = run (1) + pause
                float cyc = t * v / (H * span) + h.y;
                float ci = floor(cyc);
                float s = frac(cyc) * span;                                       // travelled, in cell heights
                float3 g = Hash32(float2(col + ci * 31.7, row - ci * 17.3) + seed);
                float present = step(g.z, density);

                // Stick-slip: monotone, with two pauses mid-run where the drop gathers water before moving
                // on; it starts and ends at speed (never parked against the cell border).
                const float TAU = 6.2831853;
                float sr = min(s, 1.0);
                float sl = sr + sin(sr * TAU * 2.0) / (TAU * 2.0) * 0.85;
                float rm = rDrop * lerp(0.7, 1.3, g.y);
                float margin = rm * 2.2 / H;                                      // keep the head inside the cell
                // drop centre (cell units); after the run it keeps "moving" below the cell so the trail ages
                float yd = lerp(0.5 - margin, -0.5 + margin, s <= 1.0 ? sl : s);

                // Wobbly path, a function of the world height so the trail follows the same line.
                float wob = 0.12 * sin(p.y * 7.0 + h.z * 40.0) + 0.06 * sin(p.y * 19.0 + g.y * 17.0);
                float pathX = (g.x - 0.5) * 0.18 + wob * (0.5 + 0.5 * h.y);

                rm *= lerp(1.0, 0.45, smoothstep(0.8, 1.0, s));                   // loses water to its trail
                present *= saturate((wCol * xs - rm * 2.6) / (rm * 0.5));         // dome: column too narrow
                float dxm = (fx - pathX) * wCol * xs;
                float dym = (fy - yd) * H;
                float above = dym;                                                // metres above the drop

                // The head: round at the bottom, drawn out at the top.
                float dyS = above > 0.0 ? above * 0.55 : above;
                float d = length(float2(dxm, dyS)) / rm;
                float onRun = step(s, 1.0) * smoothstep(0.0, 0.04, s) * (1.0 - smoothstep(0.88, 1.0, s));
                float head = Disc(d, px / rm * 1.3) * present * onRun;
                head *= smoothstep(0.3, 0.8, rm / px);
                Add(w, float2(dxm, above) / rm, head, rm / px);

                // Wet trail where the drop already passed in this cycle; fades with the time since.
                float tau = max(above, 0.0) / v;                                  // seconds since it passed
                float passed = step(0.0, above) * step(fy, 0.5) * present * smoothstep(0.0, 0.04, s);
                float tw = rm * (0.42 - 0.16 * saturate(above / 0.5));
                float streak = saturate((tw - abs(dxm)) / max(px, 1e-4) + 0.5);
                streak *= saturate(tw / px * 1.5);                                // sub-pixel trails thin out
                float trail = streak * exp(-tau / 1.6) * passed;

                // A string of tiny beads left behind on the trail.
                float seg = rm * 1.3;
                float sid = floor(p.y / seg);
                float sf = (frac(p.y / seg) - 0.5) * seg;
                float bh = Hash12(float2(col * 1.7 + sid, row + ci * 3.1 + seed));
                float br = rm * (0.16 + 0.22 * bh) * step(0.4, bh);
                float bx = dxm - (bh - 0.5) * rm * 0.5;
                float bead = Disc(length(float2(bx, sf)) / max(br, 1e-4), px / max(br, 1e-4)) * passed * exp(-tau / 3.0);
                bead *= step(0.0, br - 1e-5) * smoothstep(0.35, 0.9, br / px);
                Add(w, float2(bx, sf) / max(br, 1e-4) * 0.8, bead, br / px);

                w.tx = trail > w.trail ? dxm / max(tw, 1e-5) : w.tx;
                w.trail = max(w.trail, trail);
                w.wipe = max(w.wipe, smoothstep(rm * 1.5, rm * 0.7, abs(dxm)) * passed * exp(-tau / 4.0));
            }

            #if defined(_RAIN_DOME)
            // Impact splashes on the dome: a quick expanding ring and a fleeting centre dot.
            void Rings(inout Water w, float2 p, float cell, float density, float t, float px, float scale)
            {
                float2 q = p / cell;
                float2 id = floor(q);
                float2 f = frac(q) - 0.5;
                float3 h = Hash32(id + 71.3);
                float period = lerp(0.6, 1.7, h.x);
                float cyc = t / period + h.y;
                float age = frac(cyc) * period;
                float3 g = Hash32(id + floor(cyc) * 5.13);
                float alive = step(g.z, density);
                float2 dp = (f - (g.xy - 0.5) * 0.3) * cell;                      // metres
                float dist = length(dp);
                float life = 0.42;
                float rad = (0.006 + age * 0.3) * scale;
                float fade = saturate(1.0 - age / life);
                fade *= sqrt(fade);
                float wdt = max((0.005 + age * 0.014) * scale, px * 1.1);
                float x = (dist - rad) / wdt;
                float ring = saturate(1.0 - abs(x)) * fade * alive * step(age, life);
                float2 dir = dist > 1e-5 ? dp / dist : float2(0, 0);
                Add(w, dir * (0.8 + 0.2 * clamp(x, -1.0, 1.0)), ring, rad / px);
                float dot0 = Disc(dist / (0.007 * scale), px / (0.007 * scale)) * saturate(1.0 - age / 0.07) * alive;
                Add(w, dp / (0.007 * scale), dot0, 0.007 * scale / px);
            }
            #endif

            // ---------------------------------------------------------------- fragment

            half4 frag(Varyings i) : SV_Target
            {
                float k = _TH_RainIntensity;
                if (k <= 0.001) discard;

                float3 wp = i.positionWS;
                float t = _TH_RainTime;
                float px = max(length(fwidth(wp)) * 0.7, 1e-5);                   // pixel footprint (m)
                float sc = _DropScale;
                float dens = saturate(_Density * (0.25 + 0.75 * k));

                Water w;
                w.n = 0; w.mask = 0; w.trail = 0; w.wipe = 0; w.size = 0; w.tx = 0;
                float3 T, B, N;
                float film;

            #if defined(_RAIN_DOME)
                float3 dc = wp - _DomeCenter.xyz;
                float R = length(dc);
                N = dc / R;                                                       // outward
                float sinP = sqrt(saturate(1.0 - N.y * N.y));
                float polar = asin(sinP);
                float az = atan2(dc.z, dc.x);
                T = float3(-N.z, 0, N.x) / max(sinP, 1e-3);                       // increasing azimuth
                B = normalize(float3(0, 1, 0) - N * N.y + float3(0, 1e-4, 0));    // uphill
                float rh = R * sinP;
                float slope = saturate(sinP / 0.72);                               // 1 at the rim

                // Runners in (azimuth, -arc length) space: columns are an integer division of the circle,
                // so the atan2 seam and the steel ribs fall on column borders.
                float2 pr = float2(0, -R * polar);
                float steep = smoothstep(0.15, 0.55, slope);
                {
                    float nCol = _DomeRibs * 9.0;
                    float rCol = nCol * 0.16 * sc / 6.2831853;                   // radius where columns are 16 cm
                    pr.x = az * rCol;
                    Runners(w, pr, 0.16 * sc, 1.6, 0.016 * sc, dens * 0.55 * steep * k, 0.5 + 1.6 * slope,
                            t, px, 1.0, rh / rCol, 0.0);
                    nCol = _DomeRibs * 5.0;
                    rCol = nCol * 0.26 * sc / 6.2831853;
                    pr.x = az * rCol;
                    Runners(w, pr, 0.26 * sc, 2.3, 0.022 * sc, dens * 0.4 * steep * k, 0.6 + 1.8 * slope,
                            t + 37.0, px, 2.0, rh / rCol, 0.0);
                }
                float keep = 1.0 - w.wipe;
                float2 pp = wp.xz;
                Beads(w, pp, 0.05 * sc, 0.004 * sc, 0.011 * sc, dens * 0.8, t, px, 0.0, keep);
                Beads(w, pp, 0.031 * sc, 0.003 * sc, 0.007 * sc, dens * 0.7, t * 1.3, px, 5.3, keep);
                Rings(w, pp, 0.3 * sc, dens * 0.75, t, px, sc);
                Rings(w, pp + 0.13, 0.43 * sc, dens * 0.6, t * 1.1 + 3.0, px, sc);

                // Runnels: water gathers along both sides of every rib and pulses downhill.
                {
                    float ribU = az * _DomeRibs / 6.2831853;
                    float dRib = abs(frac(ribU + 0.5) - 0.5) * 6.2831853 / _DomeRibs * rh;   // metres to the rib
                    float wdt = max(0.012 * sc, px);
                    float lineR = saturate(1.0 - abs(dRib - 0.085) / wdt);
                    float pulse = 0.55 + 0.45 * sin((R * polar) * 9.0 + t * 5.0 * (0.4 + slope) + floor(ribU + 0.5) * 2.3);
                    float runnel = lineR * pulse * steep * smoothstep(0.1, 0.5, k);
                    float side = sign(frac(ribU + 0.5) - 0.5);
                    Add(w, float2(side * (abs(dRib - 0.085) / wdt), 0) * 0.6, runnel * 0.55, 2.0);
                    w.tx = runnel * 0.6 > w.trail ? (dRib - 0.085) / wdt : w.tx;
                    w.trail = max(w.trail, runnel * 0.6);
                }
                film = 0.05;
            #else
                N = normalize(i.normalWS);
                if (abs(N.y) > 0.5) discard;                                      // only the vertical panes
                B = float3(0, 1, 0);
                T = normalize(cross(B, N));
                float2 pf = float2(dot(wp, T), wp.y);
                float slant = clamp(dot(_TH_RainWind.xyz, T) * 0.025, -0.25, 0.25);
                Runners(w, pf, 0.15 * sc, 1.3, 0.013 * sc, dens * 0.95 * k, 0.6 + 0.8 * k, t, px, 1.0, 1.0, slant);
                Runners(w, pf + float2(0.05, 0.6), 0.23 * sc, 1.9, 0.018 * sc, dens * 0.7 * k, 0.5 + 0.9 * k,
                        t + 51.0, px, 2.0, 1.0, slant);
                float keep = 1.0 - w.wipe;
                Beads(w, pf, 0.036 * sc, 0.004 * sc, 0.0115 * sc, dens * 0.92, t, px, 0.0, keep);
                Beads(w, pf, 0.021 * sc, 0.0025 * sc, 0.0062 * sc, dens * 0.85, t * 1.4, px, 7.7, keep);
                film = 0.04;
            #endif

                // ---- shading: every drop is a small lens
                float mask = saturate(w.mask);
                float trail = saturate(w.trail) * (1.0 - mask);
                float nl = saturate(length(w.n));

                // Screen-space direction of the lens normal (projected, so it works at any angle / on the dome).
                // (on a trail, the "normal" points across it: a trail is a thin cylindrical lens)
                float onTrail = step(mask, 0.01) * step(0.01, trail);
                float2 nn = lerp(w.n, float2(w.tx, 0), onTrail);
                float3 W = T * nn.x + B * nn.y;
                float4 c0 = TransformWorldToHClip(wp);
                float4 c1 = TransformWorldToHClip(wp + W * 0.02);
                float2 uv0 = i.screenPos.xy / i.screenPos.w;
                float2 d01 = c1.xy / c1.w - c0.xy / c0.w;
                d01.y *= _ProjectionParams.x;                                     // same flip as ComputeScreenPos
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 dA = d01 * float2(aspect, 1.0);
                float dl = length(dA);
                float2 dirUv = dl > 1e-7 ? (dA / dl) * float2(1.0 / aspect, 1.0) : float2(0, 0);
                // Flipped (minus) and minified: a lens shows the scene behind it upside down.
                float txa = saturate(abs(w.tx));
                float2 uvDrop = uv0 - dirUv * (nl * _Refraction * (1.0 + 0.6 * nl) + onTrail * txa * 0.012);

                float3 sky = _TH_RainSkyColor.rgb;
                float3 bgDrop, bg0;
                if (_TH_RainOpaque > 0.5)
                {
                    // Something indoors right in front of the glass must not show up inside the drop.
                    float glassZ = c0.w;
                    float zDrop = LinearEyeDepth(SampleSceneDepth(uvDrop), _ZBufferParams);
                    uvDrop = zDrop < glassZ - 0.05 ? uv0 : uvDrop;
                    bgDrop = SampleSceneColor(uvDrop);
                    bg0 = SampleSceneColor(uv0);
                }
                else
                {
                    float upness = saturate(0.5 - w.n.y * 0.5);                   // flipped: sky at the bottom
                    bgDrop = lerp(sky * 0.45, sky * 1.1, upness);
                    bg0 = sky * 0.7;
                }

                // Big drops: a dark rim (light bent away at the edge). Tiny ones read as light specks instead.
                float big = smoothstep(1.0, 3.0, w.size);
                float rim = smoothstep(0.55, 1.0, nl) * big;
                float3 dropCol = bgDrop * _WaterTint.rgb * lerp(1.12, 0.22, rim);
                dropCol = lerp(bgDrop * _WaterTint.rgb * 0.92, dropCol, big);
                // Bright crescent at the lower inner edge (light focused through the drop).
                float crescent = smoothstep(0.45, 0.85, nl) * (1.0 - smoothstep(0.85, 1.0, nl)) * saturate(-w.n.y / max(nl, 1e-3));
                float lumSky = dot(max(bgDrop, sky), float3(0.3, 0.55, 0.15));
                dropCol += crescent * 0.35 * (lumSky + 0.1) * _WaterTint.rgb;

                // Small highlight up and to the side (the sky light catching the dome of the drop).
                float hl = smoothstep(0.3, 0.08, length(w.n - float2(-0.3, 0.42))) * mask * lerp(0.3, 1.0, big);
                float3 hlCol = _Highlight * (0.35 + 0.65 * saturate(lumSky * 1.4)) * float3(1.0, 1.0, 1.0);

                float vis = smoothstep(0.0, 0.12, k);
                float a = mask * 0.94 * vis;
                float3 col = dropCol * a;

                // Trail: darker core, bright edges, slightly shifted view.
                float ta = trail * 0.7 * vis;
                float3 trailCol = bgDrop * _WaterTint.rgb * lerp(0.8, 1.3, txa * txa);
                col += (1.0 - a) * ta * trailCol;
                a += (1.0 - a) * ta;

                float fa = film * k;
                col += (1.0 - a) * fa * bg0 * 0.75;
                a += (1.0 - a) * fa;

                col += hl * hlCol * vis;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
