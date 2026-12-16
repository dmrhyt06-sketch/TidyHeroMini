// The Hexfin Leviathan (giant-creature world event): our own sky wyvern, seen hundreds of meters away in the haze.
// One skinned mesh, all patterns procedural (no textures): uv0 = part coordinates, uv1.x = part id, uv1.y = part
// value, uv2 = body arc meters / mean radius.
//   part 0 body: uv0 = (meters behind the snout, angle from the top in degrees 0..180), mirror-symmetric
//   part 1 fin:  uv0 = (chord 0 lead .. 1 trail, height 0..1)
//   part 2 wing membrane: uv0 = wing-plane meters, uv1.y = tear amount (holes are alpha-clipped)
//   part 3 wing bones / claws
// Look: cel-lit charcoal-indigo plates, ice belly, aqua hexagon veins + lateral line, violet-blue throat and gill
// glow, translucent back-lit membranes, a faint aqua rim. The glow is fogged less than the body so it reads in the
// haze; back faces (seen only through the open jaw) are the glowing mouth.
// _Style picks the creature (one shader, three looks; uniform branch):
//   0 Hexfin Leviathan (above), 1 Sickleclaw (red mecha serpent: crimson riveted armour, hexagon bolts and cores, chevrons,
//   amber visor / seams / blade edges, sickle blades (part 11), joint faces + hexagon cores (part 7)), 2 Glimmerwhip Eel (dark teal with pale chevron bands, rose hexagon dots, frills, streamers
//   with hexagon lanterns). Extra parts: 5 sheet (sail / frill; uv0 = scallop coordinate, height 0..1),
//   6 streamer (uv0 = t along, angle from top; uv2 = meters along, half width), 7 lantern (uv0 = local hex coords).
Shader "TidyHero/SkyCreature"
{
    Properties
    {
        _Style ("Style (0 Hexfin, 1 Sickleclaw, 2 Glimmerwhip)", Float) = 0
        _BodyTop ("Body top", Color) = (0.137, 0.149, 0.29, 1)
        _BodyFlank ("Body flank", Color) = (0.184, 0.267, 0.525, 1)
        _Fin ("Fins / bones", Color) = (0.098, 0.106, 0.2, 1)
        _FinPanel ("Fin panel", Color) = (0.07, 0.31, 0.36, 1)
        _Belly ("Belly", Color) = (0.81, 0.886, 0.933, 1)
        _BellyLine ("Belly plate lines", Color) = (0.53, 0.66, 0.78, 1)
        _Membrane ("Membrane", Color) = (0.165, 0.165, 0.34, 1)
        _MembraneBack ("Membrane back-lit", Color) = (0.49, 0.39, 0.88, 1)
        _GlowColor ("Glow (aqua)", Color) = (0.25, 0.96, 0.88, 1)
        _GlowViolet ("Glow (violet)", Color) = (0.55, 0.42, 1.0, 1)
        _Ink ("Ink", Color) = (0.1, 0.09, 0.19, 1)
        _GlowStrength ("Glow strength", Float) = 4.0
        _GlowFogKeep ("Glow kept through fog", Range(0, 1)) = 0.85
        _BodyFogKeep ("Body kept through fog", Range(0, 1)) = 0.72
        _RimInk ("Rim ink", Range(0, 1)) = 0.55
        _HexSize ("Vein hexagon size (m)", Float) = 4.2
        _HoleCell ("Membrane hole cell (m)", Float) = 13.0
        _GlowPulse ("Glow pulse (runtime)", Float) = 1.0
        _Roar ("Roar (runtime)", Float) = 0.0
        _Fade ("Fade (runtime, dithered)", Float) = 1.0
        _Thrust ("Thrust (runtime: Sickleclaw arm flex)", Float) = 0.0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BodyTop, _BodyFlank, _Fin, _FinPanel, _Belly, _BellyLine, _Membrane, _MembraneBack;
        half4 _GlowColor, _GlowViolet, _Ink;
        float _GlowStrength, _GlowFogKeep, _BodyFogKeep, _RimInk, _HexSize, _HoleCell, _GlowPulse, _Roar, _Fade, _Style, _Thrust;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float2 uv0 : TEXCOORD0;
        float2 uv1 : TEXCOORD1;
        float2 uv2 : TEXCOORD2;
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 normalWS : TEXCOORD0;
        float3 positionWS : TEXCOORD1;
        float2 uv0 : TEXCOORD2;
        float2 uv1 : TEXCOORD3;
        float2 uv2 : TEXCOORD4;
        float fog : TEXCOORD5;
    };

    Varyings Vert(Attributes input)
    {
        Varyings o = (Varyings)0;
        o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(input.normalOS);
        o.uv0 = input.uv0;
        o.uv1 = input.uv1;
        o.uv2 = input.uv2;
        o.fog = ComputeFogFactor(o.positionCS.z);
        return o;
    }

    float Hash21(float2 p)
    {
        p = frac(p * float2(123.34, 456.21));
        p += dot(p, p + 45.32);
        return frac(p.x * p.y);
    }

    float2 Hash22(float2 p)
    {
        float h = Hash21(p);
        return float2(h, Hash21(p + h * 17.13));
    }

    float Noise(float2 p)
    {
        float2 i = floor(p), f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        float a = Hash21(i), b = Hash21(i + float2(1, 0)), c = Hash21(i + float2(0, 1)), d = Hash21(i + float2(1, 1));
        return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
    }

    bool IsPart(float id, float part) { return abs(id - part) < 0.5; }

    /// Membrane holes: sparse ragged rips on a cell grid, only where the builder allows tearing.
    float HoleMask(float2 wuv, float tear)
    {
        if (tear < 0.02) return 1.0;
        float2 p = wuv / _HoleCell;
        float2 c = floor(p);
        float result = 1.0;
        float jag = (Noise(p * 7.0) - 0.5) * 0.09 + (Noise(p * 19.0) - 0.5) * 0.04;
        [unroll] for (int y = -1; y <= 1; y++)
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 cell = c + float2(x, y);
            float h = Hash21(cell + 3.7);
            if (h < 0.5) continue;
            float2 fp = cell + 0.2 + 0.6 * Hash22(cell);
            float2 d = p - fp;
            float ang = h * 6.2831;
            float2 dr = float2(d.x * cos(ang) - d.y * sin(ang), d.x * sin(ang) + d.y * cos(ang));
            float dist = length(dr * float2(1.0, 1.6));
            float r = (0.1 + 0.2 * frac(h * 7.31)) * saturate(tear * 1.3 - 0.1);
            result = min(result, dist - r + jag);
        }
        return result;
    }

    void ClipHoles(Varyings i)
    {
        // Fade in/out of the haze as a screen-door dither (stays opaque: depth, ink pass and sorting keep working).
        if (_Fade < 0.999)
        {
            float n = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
            clip(_Fade - n - 0.001);
        }
        if (IsPart(i.uv1.x, 2.0) && _Style < 0.5) clip(HoleMask(i.uv0, i.uv1.y)); // only the Hexfin's wings are torn
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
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

            /// Anti-aliased line of half-width w around d = 0; far away it widens to a pixel and dims by the
            /// same ratio, so the average glow stays the same instead of flickering.
            float AALine(float d, float w)
            {
                float fw = max(fwidth(d), 1e-5);
                float wEff = max(w, fw * 0.75);
                return saturate((wEff - abs(d)) / fw + 0.5) * (w / wEff);
            }

            float HexDist(float2 p)
            {
                p = abs(p);
                return max(dot(p, float2(0.5, 0.8660254)), p.x);
            }

            float2 Mod2(float2 a, float2 r) { return a - r * floor(a / r); }

            /// Distance to the nearest hexagon edge (cell units) and the cell id.
            float HexEdge(float2 uv, out float2 id)
            {
                const float2 r = float2(1.0, 1.7320508);
                const float2 h = r * 0.5;
                float2 a = Mod2(uv, r) - h;
                float2 b = Mod2(uv - h, r) - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                id = uv - gv;
                return 0.5 - HexDist(gv);
            }

            void BodyColor(float s, float A, float arcM, float R, float far, out half3 alb, out half3 glow)
            {
                const float deg = 0.0174533;
                float aaA = max(fwidth(A), 1e-4);

                half3 c = lerp(_BodyTop.rgb, _BodyFlank.rgb, smoothstep(14.0, 88.0, A));
                c = lerp(_Fin.rgb, c, smoothstep(5.0, 13.0, A));        // dark dorsal ridge under the fins

                // Hexagon plates: a faint value change per plate, glowing cracks on a random subset of edges.
                float2 hp = float2(s, arcM) / _HexSize;
                hp += (float2(Noise(hp * 0.7), Noise(hp * 0.7 + 9.1)) - 0.5) * 0.35;
                float2 id;
                float edge = HexEdge(hp, id);
                float plate = Hash21(id);
                c *= 0.9 + 0.18 * plate;
                float veinZone = smoothstep(13.0, 22.0, A) * (1.0 - smoothstep(90.0, 104.0, A)) * smoothstep(14.0, 22.0, s);
                float vein = AALine(edge, 0.04) * step(0.6, plate) * veinZone * (1.0 - 0.7 * far); // fine cracks would wash the body teal far away
                c = lerp(c, _Ink.rgb, AALine(edge, 0.03) * (1.0 - step(0.6, plate)) * veinZone * 0.5); // inked seams elsewhere

                // Ice belly with a sawtooth edge and transverse plates.
                float bellyEdge = 124.0 + 7.0 * abs(frac(s / 3.4) - 0.5) * 2.0; // a narrow ice keel: the dark flanks own the silhouette
                float belly = saturate((A - bellyEdge) / aaA + 0.5);
                float scute = AALine(abs(frac(s / 2.3) - 0.5) - 0.5, 0.07); // 1 on the seams between belly plates
                half3 bellyC = lerp(_Belly.rgb, _BellyLine.rgb, scute);
                bellyC = lerp(bellyC, _Belly.rgb * 0.82, smoothstep(160.0, 180.0, A) * 0.4);
                alb = lerp(c, bellyC, belly);

                // Glowing lateral line along each flank, with pulses running head to tail.
                float lat = AALine((A - 97.0) * deg * R, 0.45) * smoothstep(22.0, 32.0, s) * (1.0 - smoothstep(168.0, 196.0, s));
                lat *= 0.6 + 0.4 * sin(s * 0.09 - _Time.y * 2.4);

                // Gill slits on the neck: five slanted glowing cuts.
                float gill = 0.0;
                if (s > 21.0 && s < 38.0)
                {
                    float sc = s - (A - 84.0) * 0.045;
                    float k = clamp(round((sc - 24.0) / 2.5), 0.0, 4.0);
                    float taper = smoothstep(62.0, 72.0, A) * (1.0 - smoothstep(98.0, 108.0, A));
                    gill = AALine(sc - (24.0 + k * 2.5), 0.3) * taper;
                }

                // Throat: a violet-blue glow under the neck, fading to aqua toward the chest.
                float throat = smoothstep(10.0, 17.0, s) * (1.0 - smoothstep(38.0, 50.0, s)) * smoothstep(114.0, 132.0, A);
                alb = lerp(alb, _GlowViolet.rgb * 0.55, throat * 0.6);

                // Mouth line under the snout and the eyes.
                float mouth = AALine((A - 110.0) * deg * R, 0.2) * smoothstep(0.8, 2.0, s) * (1.0 - smoothstep(17.5, 19.0, s));
                float2 e = float2((s - 9.6) / 1.4, ((A - 56.0) * deg * R) / 0.6);
                e = float2(e.x + e.y * 0.35, e.y);
                float eye = saturate((1.0 - length(e)) / max(fwidth(length(e)), 1e-4) + 0.5);
                alb = lerp(alb, _Ink.rgb, saturate((1.6 - length(e)) / max(fwidth(length(e)), 1e-4) + 0.5) * 0.8); // inked socket

                half3 aqua = _GlowColor.rgb, violet = _GlowViolet.rgb;
                glow = aqua * (vein * 0.9 + lat * 1.4 + mouth * (1.3 + _Roar * 1.5) + eye * 1.8)
                     + lerp(violet, aqua, 0.2) * gill * 0.6
                     + lerp(violet, aqua, smoothstep(26.0, 48.0, s)) * throat * (0.32 + 0.25 * _Roar) * (0.75 + 0.25 * scute);
            }

            /// Eye: ink socket + glowing iris; returns the glow amount, darkens alb.
            float EyeAt(float s, float A, float R, float s0, float a0, float rs, float ra, inout half3 alb)
            {
                const float deg = 0.0174533;
                float2 e = float2((s - s0) / rs, ((A - a0) * deg * R) / ra);
                e.x += e.y * 0.3;
                float l = length(e), fw = max(fwidth(l), 1e-4);
                alb = lerp(alb, _Ink.rgb, saturate((1.7 - l) / fw + 0.5) * 0.85);
                return saturate((1.0 - l) / fw + 0.5);
            }

            // ---------- Sickleclaw (style 1): the red mecha serpent ----------
            // Crimson armour in riveted panels with hexagon bolt heads (team touch), cream / ink chevron marks, amber visor
            // slits and mouth seam, a plum belly in segment plates with glowing amber seams, plum-navy machinery. Part 9 =
            // armour shells and arm beams (uv1.y = plate value, -1 = cut edges), part 1 = chevron blades (back, horns, tail),
            // part 11 = sickle blades (uv0 = along, 0 edge .. 1 back), part 7 = discs (uv2.x 2 joint face, 3 hexagon core).
            float Panel(float2 q, float2 size, out float2 cell)
            {
                float row = floor(q.y / size.y);
                float2 p = float2(q.x / size.x + 0.5 * frac(row * 0.5), q.y / size.y);
                cell = floor(p);
                float2 f = frac(p);
                float2 d = min(f, 1.0 - f) * size;
                return min(d.x, d.y); // meters to the nearest panel seam
            }

            /// Hexagon core: ink rim, crimson bezel, an amber hexagon that glows hotter in the middle. Returns the glow.
            half3 HexCore(float2 q, out half3 alb)
            {
                float hd = HexDist(q.yx) / 0.866;
                alb = lerp(_Fin.rgb, _BodyTop.rgb, smoothstep(0.78, 0.84, hd));
                alb = lerp(alb, _Ink.rgb, AALine(hd - 0.74, 0.04) + AALine(hd - 0.98, 0.03));
                float core = 1.0 - smoothstep(0.0, 0.72, hd);
                float ring = AALine(hd - 0.46, 0.035);
                return (_GlowColor.rgb * (0.55 + 0.6 * core) + _GlowViolet.rgb * core * core * 0.9) * step(hd, 0.74) * (1.0 - 0.5 * ring)
                     * (0.9 + 0.6 * _Roar);
            }

            void SickleBody(float s, float A, float arcM, float R, float joint, float far, out half3 alb, out half3 glow)
            {
                const float deg = 0.0174533;
                // Head (to the collar): crimson armour panels. Behind it the body is the dark plum-navy under-frame: only seen in
                // the joints between the armour shingles and underneath, where a glowing amber line runs round every joint.
                float headM = 1.0 - smoothstep(44.0, 47.0, s);
                half3 c = lerp(_BodyTop.rgb, _BodyFlank.rgb, smoothstep(30.0, 100.0, A));

                float2 cell;
                float seam = Panel(float2(s, arcM), float2(5.0, 3.6), cell);
                c *= 0.92 + 0.14 * Hash21(cell);
                c = lerp(c, _Ink.rgb, AALine(seam, 0.09) * 0.7 * (1.0 - 0.6 * far));
                float2 cp = float2(s, arcM);
                float2 corner = float2(round(cp.x / 5.0) * 5.0, round(cp.y / 3.6) * 3.6);
                float bolt = HexDist((cp - corner + float2(0.7, 0.7)).yx / 0.42) / 0.866;
                c = lerp(c, lerp(c * 1.4, _Ink.rgb, AALine(bolt - 1.0, 0.08)), saturate((1.0 - bolt) / max(fwidth(bolt), 1e-4) + 0.5) * (1.0 - far));

                // Cream / ink chevrons pointing forward on the snout top.
                float snout = (1.0 - smoothstep(6.0, 7.0, s)) * smoothstep(0.8, 1.6, s) * (1.0 - smoothstep(40.0, 46.0, A));
                float chev = step(0.5, frac((s + abs(arcM) * 0.9) / 1.8));
                c = lerp(c, lerp(_BellyLine.rgb, _Ink.rgb * 1.5, chev), snout);

                // Visor: two slanted amber slits on each side of the head, on an ink band under the brow plates.
                float va = A - 64.0 + (s - 14.0) * 0.8;
                float visorBand = smoothstep(12.0, 13.0, s) * (1.0 - smoothstep(27.0, 28.0, s)) * (1.0 - smoothstep(5.0, 6.5, abs(va)));
                c = lerp(c, _Ink.rgb * 1.3, visorBand);
                float slit = (AALine(va * deg * R - 0.6, 0.25) + AALine(va * deg * R + 0.6, 0.18)) * visorBand;

                // Under-frame: plum-navy with ribs; a dark underside.
                float ribs = AALine(frac(s / 1.6) - 0.5, 0.08);
                half3 frame = lerp(_Fin.rgb * 1.15, _Ink.rgb, ribs * 0.5);
                frame = lerp(frame, _Belly.rgb, smoothstep(118.0, 130.0, A));
                c = lerp(frame, c, headM);
                float jl = smoothstep(0.35, 1.0, joint) * (1.0 - headM);
                c = lerp(c, _GlowColor.rgb * 0.6, jl);
                float pulse = 0.65 + 0.35 * sin(s * 0.08 - _Time.y * 2.2);

                float mouth = AALine((A - 112.0) * deg * R, 0.22) * smoothstep(0.5, 1.5, s) * (1.0 - smoothstep(27.5, 29.0, s));
                alb = c;
                glow = _GlowColor.rgb * (slit * (1.8 + 1.4 * _Roar) + jl * pulse * 1.1 + mouth * (0.7 + 1.6 * _Roar));
            }

            void SicklePart(Varyings i, float part, float far, out half3 alb, out half3 glow)
            {
                glow = 0;
                float2 q = i.uv0;
                if (IsPart(part, 0.0)) { SickleBody(i.uv0.x, i.uv0.y, i.uv2.x, i.uv2.y, i.uv1.y, far, alb, glow); return; }
                if (IsPart(part, 9.0))
                {
                    // Armour shingles and arm beams: deep crimson in two shades, panel seams, hexagon bolts along the front edge,
                    // a bright red-orange rim on the raised rear edge, a cream chevron now and then; belly plates (value > 1.5)
                    // darker; the cut edges (value -1) are plum machinery.
                    if (i.uv1.y < -0.5) { alb = _Fin.rgb; return; }
                    bool bellyPlate = i.uv1.y > 1.5;
                    half3 c = lerp(_BodyTop.rgb, _BodyFlank.rgb, 0.25 + 0.4 * step(0.5, frac(i.uv1.y * 4.0 + 0.01)));
                    if (bellyPlate) c = _BodyTop.rgb * 0.62;
                    c *= 0.93 + 0.1 * Noise(q * float2(7.0, 11.0));
                    float seam = max(AALine(frac(q.y * 6.0) - 0.5, 0.012), AALine(frac(q.x * 2.0) - 0.5, 0.01));
                    c = lerp(c, _Ink.rgb, seam * 0.65 * (1.0 - 0.6 * far));
                    c = lerp(c, bellyPlate ? _BodyTop.rgb : _FinPanel.rgb, smoothstep(0.84, 0.88, q.x));
                    float chevOn = step(0.8, frac(i.uv1.y * 7.31 + 0.13)) * (bellyPlate ? 0.0 : 1.0);
                    float cx = q.x - 0.45 - abs(q.y - 0.5) * 0.9; // tip toward the head (q.x = 0 at the front edge)
                    float chev = AALine(cx, 0.07) * step(abs(q.y - 0.5), 0.3) * chevOn;
                    c = lerp(c, _BellyLine.rgb, chev);
                    float2 bp = float2((frac(q.y * 12.0) - 0.5) * 0.9, (q.x - 0.08) * 6.0) / 0.32;
                    float bolt = HexDist(bp.yx) / 0.866;
                    c = lerp(c, lerp(c * 1.45, _Ink.rgb, AALine(bolt - 1.0, 0.08)), saturate((1.0 - bolt) / max(fwidth(bolt), 1e-4) + 0.5) * (1.0 - far));
                    alb = c;
                    return;
                }
                if (IsPart(part, 11.0))
                {
                    // Sickle blade: plum-navy steel, a glowing amber cutting edge, hexagon notches along the back.
                    float u = q.x, e = q.y;
                    half3 c = _Membrane.rgb * (0.9 + 0.12 * Noise(float2(u * 30.0, e * 3.0)));
                    c = lerp(c, _FinPanel.rgb, smoothstep(0.75, 0.9, e));
                    float2 hp = float2((frac(u * 9.0) - 0.5) * 2.2, (e - 0.72) * 9.0);
                    float hd = HexDist(hp) / 0.866;
                    c = lerp(c, _Ink.rgb, saturate((0.55 - hd) / max(fwidth(hd), 1e-4) + 0.5) * step(u, 0.85) * (1.0 - far));
                    float edge = 1.0 - smoothstep(0.08, 0.3, e);
                    c = lerp(c, _GlowColor.rgb * 0.8, edge);
                    alb = c;
                    glow = _GlowColor.rgb * edge * (0.55 + 0.6 * _Thrust + 1.0 * _Roar) * (0.85 + 0.15 * sin(u * 20.0 - _Time.y * 6.0));
                    return;
                }
                if (IsPart(part, 1.0))
                {
                    // Chevron blades: crimson with a plum root, a glowing amber leading edge and tip.
                    half3 c = lerp(_FinPanel.rgb, _BodyTop.rgb, smoothstep(0.1, 0.3, q.y));
                    c = lerp(c, _Ink.rgb, AALine(frac(q.x * 3.0) - 0.5, 0.03) * 0.5);
                    alb = c;
                    glow = _GlowColor.rgb * ((1.0 - smoothstep(0.0, 0.08, q.x)) * smoothstep(0.15, 0.4, q.y) * 0.5 + smoothstep(0.85, 1.0, q.y) * 0.6);
                    return;
                }
                if (IsPart(part, 7.0))
                {
                    if (i.uv2.x > 2.5) { glow = HexCore(q, alb); return; }
                    // Joint face: plum steel, a crimson ring, a hexagon hub.
                    float r = length(q);
                    alb = lerp(_Fin.rgb * 1.25, _BodyTop.rgb, AALine(r - 0.8, 0.08));
                    alb = lerp(alb, _Ink.rgb, AALine(HexDist(q.yx * 3.2) / 0.866 - 1.0, 0.08) + AALine(r - 0.98, 0.03));
                    return;
                }
                if (IsPart(part, 4.0)) { alb = half3(0.78, 0.76, 0.84); return; }        // steel fangs
                if (IsPart(part, 3.0)) { alb = lerp(_Fin.rgb * 1.3, half3(0.7, 0.68, 0.78), step(0.5, i.uv0.x)); return; } // pistons: plum cylinder, steel rod
                alb = _Fin.rgb * (0.95 + 0.12 * Noise(i.positionWS.xz * 0.2));          // wrist hubs, machinery
            }

            // ---------- Glimmerwhip Eel (style 2) ----------
            void GlimmerBody(float s, float A, float arcM, float R, float far, out half3 alb, out half3 glow)
            {
                const float deg = 0.0174533;
                float aaA = max(fwidth(A), 1e-4);
                half3 c = lerp(_BodyTop.rgb, _BodyFlank.rgb, smoothstep(20.0, 95.0, A));

                // Pale chevron bands (pointing back along the spine), each with a rose edge line behind it.
                float qb = (s + 0.9 * arcM) / 7.0;
                float fb = frac(qb);
                float bandZone = smoothstep(14.0, 18.0, s) * (1.0 - smoothstep(168.0, 176.0, s));
                float fwB = max(fwidth(qb), 1e-4);
                float band = saturate((0.3 - fb) / fwB + 0.5) * saturate(fb / fwB + 0.5) * bandZone;
                c = lerp(c, _Belly.rgb, band * 0.85);
                float edgeGlow = AALine((fb - 0.3) * 7.0, 0.1) * bandZone * (1.0 - 0.6 * far);

                float scute = AALine(abs(frac(s / 1.6) - 0.5) - 0.5, 0.06);
                half3 belly = lerp(_Belly.rgb, _BellyLine.rgb, scute);
                float bellyMask = saturate((A - 128.0) / aaA + 0.5);
                alb = lerp(c, belly, bellyMask);

                // Rose hexagon dots along each flank; quick pulses run toward the tail.
                float2 dp = float2((frac(s / 4.5) - 0.5) * 4.5, (A - 96.0) * deg * R) / 0.75;
                float hd = HexDist(dp.yx) / 0.866;
                float fwH = max(fwidth(hd), 1e-4);
                float dotZone = smoothstep(16.0, 20.0, s) * (1.0 - smoothstep(160.0, 168.0, s));
                float dots = saturate((1.0 - hd) / fwH + 0.5) * dotZone;
                alb = lerp(alb, _Ink.rgb, saturate((1.3 - hd) / fwH + 0.5) * dotZone * 0.7);
                float pulse = 0.6 + 0.4 * sin(s * 0.25 - _Time.y * 4.0);

                float mouth = AALine((A - 108.0) * deg * R, 0.12) * smoothstep(1.2, 2.2, s) * (1.0 - smoothstep(9.5, 10.5, s));
                float eye = EyeAt(s, A, R, 6.2, 58.0, 0.8, 0.55, alb);

                glow = _GlowColor.rgb * (edgeGlow * 0.55 + dots * pulse * 1.3 + mouth * (1.0 + 1.5 * _Roar))
                     + _GlowViolet.rgb * eye * 1.6;
            }

            void GlimmerPart(Varyings i, float part, float far, out half3 alb, out half3 glow)
            {
                glow = 0;
                float2 q = i.uv0;
                if (IsPart(part, 0.0)) { GlimmerBody(i.uv0.x, i.uv0.y, i.uv2.x, i.uv2.y, far, alb, glow); return; }
                if (IsPart(part, 6.0))
                {
                    // Streamer: dark teal with pale bands, a rose core line on its face, brighter toward the lantern.
                    float m = i.uv2.x, t = q.x;
                    float band = AALine(frac(m / 5.0) - 0.5, 0.12);
                    alb = lerp(_BodyFlank.rgb, _Belly.rgb, band * 0.8);
                    float core = AALine((q.y - 90.0) * 0.0174533 * max(i.uv2.y, 0.3), 0.22); // along the middle of its face
                    float flow = 0.55 + 0.45 * sin(m * 0.35 - _Time.y * 5.0);                 // pulses run out to the lantern
                    glow = _GlowColor.rgb * (core * (0.5 + 0.9 * t) * flow + 0.12 * t) * (1.0 - 0.3 * far);
                    return;
                }
                if (IsPart(part, 7.0))
                {
                    // Hexagon lantern: a glowing core, an ink inner hexagon, a pale rim.
                    float hd = HexDist(q.yx) / 0.866;
                    float fw = max(fwidth(hd), 1e-4);
                    alb = lerp(_Belly.rgb, _FinPanel.rgb, smoothstep(0.6, 0.9, hd));
                    alb = lerp(alb, _Ink.rgb, AALine(hd - 0.62, 0.035));
                    float core = 1.0 - smoothstep(0.0, 0.62, hd);
                    float rim = AALine(hd - 0.93, 0.04);
                    glow = _GlowViolet.rgb * core * 1.4 + _GlowColor.rgb * (rim * 0.8 + 0.25 * (1.0 - smoothstep(0.6, 1.0, hd)));
                    return;
                }
                if (IsPart(part, 5.0))
                {
                    // Frills: translucent teal with fine rays and a glowing rose hem.
                    float ray = AALine(frac(q.x * 4.0) - 0.5, 0.06);
                    alb = _FinPanel.rgb * (0.9 + 0.16 * Noise(q * float2(4.0, 3.0))) * (1.0 - 0.18 * ray);
                    glow = _GlowColor.rgb * smoothstep(0.72, 1.0, q.y) * 0.5;
                    return;
                }
                if (IsPart(part, 1.0))
                {
                    alb = _FinPanel.rgb;
                    glow = _GlowColor.rgb * ((1.0 - smoothstep(0.0, 0.1, q.x)) * 0.35 + smoothstep(0.8, 1.0, q.y) * 0.4);
                    return;
                }
                alb = _Belly.rgb; // teeth
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                ClipHoles(i);
                float part = i.uv1.x;
                bool membrane = IsPart(part, 2.0);
                bool thin = membrane || IsPart(part, 5.0);   // light shines through (wings, sails, frills)
                bool sheet = thin || IsPart(part, 7.0);      // single-sided surfaces: their back face is not the mouth
                float far = smoothstep(250.0, 700.0, length(i.positionWS - GetCameraPositionWS()));
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                float vis = ComputeFogIntensity(i.fog); // 1 = clear
            #else
                float vis = 1.0;
            #endif

                // Inside of the body: only visible through the open jaw = the glowing mouth.
                if (!front && IsPart(part, 0.0)) // only the body's inside is the mouth (open tube ends and spars stay their colour)
                {
                    // brighter at the lips, deeper violet down the throat
                    // (dark deep in: an open mouth must read as a hole with depth, not as a lit lid)
                    half3 m = lerp(_GlowColor.rgb * 0.9, _GlowViolet.rgb * 0.14, smoothstep(2.0, 15.0, i.uv0.x)) * (0.7 + 1.2 * _Roar) * _GlowPulse;
                    if (_Style > 0.5 && _Style < 1.5) // Sickleclaw: a machine throat - dark crimson ribs, amber hexagon cells, a hot core deep in
                    {
                        float ribs = AALine(frac(i.uv0.x / 2.6) - 0.5, 0.08);
                        float2 hid;
                        float cells = AALine(HexEdge(float2(i.uv0.x, i.uv2.x) / 2.2, hid), 0.05);
                        half3 dark = half3(0.2, 0.05, 0.08) * (1.0 - 0.5 * ribs);
                        float core = smoothstep(14.0, 26.0, i.uv0.x);
                        m = dark + _GlowColor.rgb * cells * (0.12 + 0.35 * _Roar) * (1.0 - core)
                          + _GlowViolet.rgb * core * (0.4 + 1.3 * _Roar) * _GlowPulse * (1.0 - 0.6 * ribs);
                    }
                    return half4(lerp(unity_FogColor.rgb, m * 0.35, pow(vis, 1.0 - _BodyFogKeep)) + m * pow(vis, 1.0 - _GlowFogKeep), 1);
                }

                half3 alb;
                half3 glow = 0;
                if (_Style > 1.5)
                {
                    GlimmerPart(i, part, far, alb, glow);
                }
                else if (_Style > 0.5)
                {
                    SicklePart(i, part, far, alb, glow);
                }
                else if (IsPart(part, 0.0))
                {
                    BodyColor(i.uv0.x, i.uv0.y, i.uv2.x, i.uv2.y, far, alb, glow);
                }
                else if (IsPart(part, 1.0))
                {
                    float u = i.uv0.x, h = i.uv0.y;
                    float panel = smoothstep(0.12, 0.3, u) * (1.0 - smoothstep(0.62, 0.85, u)) * smoothstep(0.1, 0.25, h) * (1.0 - smoothstep(0.55, 0.8, h));
                    alb = lerp(_Fin.rgb, _FinPanel.rgb, panel);
                    glow = _GlowColor.rgb * ((1.0 - smoothstep(0.0, 0.09, u)) * 0.3 * smoothstep(0.08, 0.2, h) + (1.0 - smoothstep(0.0, 0.1, h)) * 0.5 + panel * 0.04);
                }
                else if (membrane)
                {
                    // Veins fan out from the wrist like the finger bones, wobbling a little; faint violet sheen.
                    float2 p = i.uv0;
                    float2 w = p - (p.x > 200.0 ? float2(348.0, -40.0) : float2(48.0, -40.0));
                    float r = length(w);
                    float ang = atan2(w.y, w.x) + (Noise(p / 11.0) - 0.5) * 0.12;
                    const float step = 0.13; // ~7.5° between veins
                    float dv = (frac(ang / step) - 0.5) * step * r;
                    float vein = AALine(dv, 0.22) * smoothstep(6.0, 14.0, r);
                    alb = _Membrane.rgb * (0.85 + 0.3 * Noise(p / 6.0));
                    alb = lerp(alb, _Fin.rgb, AALine(dv, 0.45) * 0.6 * smoothstep(6.0, 14.0, r));
                    glow = _GlowColor.rgb * vein * 0.28 * (1.0 - 0.6 * far) + _GlowViolet.rgb * 0.03;
                }
                else if (IsPart(part, 4.0))
                {
                    alb = _Belly.rgb;
                    glow = _GlowColor.rgb * 0.08;
                }
                else
                {
                    alb = _Fin.rgb;
                }

                Light ml = GetMainLight();
                float ndl = dot(n, ml.direction);
                float cel = smoothstep(-0.05, 0.12, ndl) * 0.72 + smoothstep(0.42, 0.58, ndl) * 0.28;
                half3 amb = SampleSH(n);
                half3 col = alb * (amb + ml.color * cel * 0.9);

                if (thin)
                {
                    // Thin skin: light through it from behind (strongest looking toward the sun) and a little always.
                    float back = pow(saturate(dot(-V, ml.direction)), 3.0) * 0.8 + saturate(-ndl) * 0.2;
                    col += _MembraneBack.rgb * ml.color * back * 0.24;
                }

                float fr = 1.0 - saturate(abs(dot(n, V)));
                col = lerp(col, _Ink.rgb, pow(fr, 5.0) * _RimInk);
                glow += _GlowColor.rgb * pow(fr, 3.0) * 0.025;

                glow *= _GlowStrength * _GlowPulse;
                // Our own fog amounts: the body keeps more of its dark value than the city (a readable silhouette
                // in the haze), the glow even more.
                half3 outCol = lerp(unity_FogColor.rgb, col, pow(vis, 1.0 - _BodyFogKeep)) + glow * pow(vis, 1.0 - _GlowFogKeep);
                return half4(outCol, 1);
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
            half4 DepthFrag(Varyings i) : SV_Target { ClipHoles(i); return i.positionCS.z; }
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
                ClipHoles(i);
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
