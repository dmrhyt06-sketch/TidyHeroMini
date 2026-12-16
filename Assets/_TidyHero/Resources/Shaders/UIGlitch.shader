// Locked teaser cards in the upgrade shop (UpgradeShop + TeaserGlitch.cs): the power icon as a slightly "corrupted"
// signal, still readable. At rest: a faint RGB fringe and fine scanlines tied to the icon's own pixels (nothing crawls).
// During a glitch hit (_Glitch 1, a few times a minute, ~0.1 s, set from script on unscaled time): a few horizontal slices
// shift sideways, the picture drops to a coarse pixel grid, the RGB split widens and one slice dims. _Seed picks the slices
// (a new one per hit). No brightness flash (cozy game: no strobe). Standard UI pieces kept: vertex color, RectMask2D clip
// rect (the card strip slides inside one), stencil, ZTest from the canvas.
Shader "TidyHero/UIGlitch"
{
    Properties
    {
        [PerRendererData] _MainTex ("Icon", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Glitch ("Glitch hit (0..1)", Range(0, 1)) = 0
        _Seed ("Hit seed", Float) = 0
        _Fringe ("RGB split at rest (uv)", Float) = 0.007
        _FringeHit ("RGB split in a hit (uv)", Float) = 0.035
        _Scan ("Scanline strength", Range(0, 1)) = 0.1
        _ScanCount ("Scanlines across the icon", Float) = 46
        _Cells ("Pixel grid in a hit (cells across)", Float) = 30

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;
            float _Glitch, _Seed, _Fringe, _FringeHit, _Scan, _ScanCount, _Cells;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float Hash(float n) { return frac(sin(n * 12.9898 + 78.233) * 43758.5453); }

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float hit = saturate(_Glitch);

                // Slices: 7 bands per icon height (offset by the seed), about 40 % of them shift in a hit.
                float band = floor(uv.y * 7.0 + Hash(_Seed) * 7.0);
                float pick = Hash(band * 1.73 + _Seed * 3.11);
                float shift = pick > 0.6 ? (Hash(band * 2.39 + _Seed * 5.7) - 0.5) * 0.22 : 0.0;
                uv.x += shift * hit;
                // Coarse pixel grid in a hit.
                float cells = _Cells;
                float2 snapped = (floor(uv * cells) + 0.5) / cells;
                uv = lerp(uv, snapped, step(0.5, hit));

                float off = lerp(_Fringe, _FringeHit, hit);
                fixed4 c = tex2D(_MainTex, uv);
                fixed4 r = tex2D(_MainTex, uv + float2(off, 0));
                fixed4 b = tex2D(_MainTex, uv - float2(off, 0));
                // Straight-alpha art: premultiply each channel by its own sample, then re-join.
                half a = max(c.a, max(r.a, b.a));
                half3 pm = half3(r.r * r.a, c.g * c.a, b.b * b.a);
                // Where only a fringe sample is present, pull it toward the art's colour so the fringe stays soft.
                pm = lerp(pm, c.rgb * a, 0.45);

                // Fine scanlines tied to the icon (darker every other line), plus one dimmed slice in a hit.
                float scanRow = step(0.5, frac(i.uv.y * _ScanCount));
                half dim = 1.0 - _Scan * scanRow;
                dim *= 1.0 - 0.35 * hit * step(0.82, Hash(band * 3.7 + _Seed));
                pm *= dim;

                half4 col = half4(pm, a) * i.color;
                col.rgb *= i.color.a; // vertex alpha (card fades) on the premultiplied colour too
                #ifdef UNITY_UI_CLIP_RECT
                col *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
