using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.World
{
    /// <summary>
    /// Colours and per-pixel styling of every hero figure (the HeroFigure shader's property block). Our own heroes in
    /// their hero colours (HeroInfo.Color) with hue-shifted darks (never black), the villain Cinderveil in plum
    /// charcoal with ember-red energy lines, and the young waving hero in any of the five hero colours.
    /// Face styles: 0 domino mask (white eyes), 1 domino mask with friendly pupils, 2 visor band, 3 helmet slits.
    /// Cowl: 0 none, 1 cowl with an open lower face, 2 full helmet. Torso: 0 plain, 1 yoke, 2 side panels, 3 glow lines.
    /// </summary>
    public static class HeroLooks
    {
        public static readonly int FlutterId = Shader.PropertyToID("_Flutter"), HandsId = Shader.PropertyToID("_Hands");
        static readonly int SuitId = Shader.PropertyToID("_ColSuit"), Suit2Id = Shader.PropertyToID("_ColSuit2"), SkinId = Shader.PropertyToID("_ColSkin");
        static readonly int MaskId = Shader.PropertyToID("_ColMask"), CowlId = Shader.PropertyToID("_ColCowl"), VisorId = Shader.PropertyToID("_ColVisor");
        static readonly int HairId = Shader.PropertyToID("_ColHair"), Hair2Id = Shader.PropertyToID("_ColHair2"), ExtraId = Shader.PropertyToID("_ColExtra");
        static readonly int GloveId = Shader.PropertyToID("_ColGlove"), BootId = Shader.PropertyToID("_ColBoot"), BeltId = Shader.PropertyToID("_ColBelt");
        static readonly int MetalId = Shader.PropertyToID("_ColMetal"), StripeColId = Shader.PropertyToID("_ColStripe");
        static readonly int CapeOutId = Shader.PropertyToID("_ColCapeOut"), CapeInId = Shader.PropertyToID("_ColCapeIn");
        static readonly int PlateId = Shader.PropertyToID("_ColPlate"), EmblemId = Shader.PropertyToID("_ColEmblem"), GlowId = Shader.PropertyToID("_ColGlow");
        static readonly int FaceId = Shader.PropertyToID("_Face"), TorsoId = Shader.PropertyToID("_Torso"), LimbId = Shader.PropertyToID("_Limb");
        static readonly int StripeId = Shader.PropertyToID("_Stripe"), CapeId = Shader.PropertyToID("_Cape"), HeadCId = Shader.PropertyToID("_HeadC");
        static readonly int MiscId = Shader.PropertyToID("_Misc");

        public static int EmblemOf(HeroId hero) => hero switch
        {
            HeroId.Ember => 1, HeroId.Tide => 2, HeroId.Grove => 3, HeroId.Spark => 4, _ => 0,
        };

        static Color H(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        sealed class P
        {
            public string suit, suit2, skin = "#C99068", mask, cowl, visor = "#E8F4F2", hair = "#4A3046", hair2, extra = "#E2AA48";
            public string glove, boot, belt, metal = "#B9BFD3", stripe = "#E2AA48", capeOut, capeIn, plate = "#F3E6C4", emblem, glow = "#FF5A3A";
            public Vector4 face = new(0, 0, 1, 0), torso = new(0, 1, 0, 0), limb = new(0.772f, 0.662f, 0, 0), stripeV = Vector4.zero, cape = Vector4.zero;
        }

        static P Palette(HeroLook look, HeroId hero)
        {
            switch (look)
            {
                case HeroLook.Ember:
                    return new P
                    {
                        suit = "#DE5937", suit2 = "#A8392E", skin = "#D9A07A", mask = "#7A2730", hair = "#4E2A30", hair2 = "#6E3438",
                        glove = "#F2B33D", boot = "#A8392E", belt = "#F2B33D", metal = "#F3E6C4", stripe = "#F2B33D",
                        capeOut = "#A8392E", capeIn = "#F2B33D", emblem = "#F7CE5A",
                        torso = new(0, 1, 1, 0), stripeV = new(1, 0.2f, 0.3f, 0),
                    };
                case HeroLook.Tide:
                    return new P
                    {
                        suit = "#3D80CC", suit2 = "#2A5C9C", skin = "#8E5B3E", cowl = "#2A5C9C", visor = "#DDF4F0", extra = "#8FE0E0",
                        glove = "#2A5C9C", boot = "#2A5C9C", belt = "#8FE0E0", stripe = "#8FE0E0", emblem = "#DDF0F7",
                        face = new(2, 1, 1, 0), torso = new(0, 1, 1, 0), limb = new(0.772f, 0.662f, 1, 0), stripeV = new(1, 0.16f, 0.35f, 0),
                    };
                case HeroLook.Grove:
                    return new P
                    {
                        suit = "#45AD53", suit2 = "#2F7D45", skin = "#E0AE88", mask = "#6A4024", hair = "#7A4A2A", hair2 = "#8C5A32", extra = "#93C65A",
                        glove = "#7A4A2A", boot = "#7A4A2A", belt = "#7A4A2A", metal = "#A9743F", stripe = "#93C65A",
                        capeOut = "#2F7D45", capeIn = "#93C65A", emblem = "#D7E89A", torso = new(1, 1, 0, 0),
                    };
                case HeroLook.Spark:
                    return new P
                    {
                        suit = "#F0C63E", suit2 = "#3E3A78", skin = "#C88E66", visor = "#3E3A78", hair = "#5A3A6A", hair2 = "#8C64A0",
                        glove = "#3E3A78", boot = "#3E3A78", belt = "#3E3A78", stripe = "#3E3A78", plate = "#3E3A78", emblem = "#F7E7A0",
                        face = new(2, 0, 1, 0), torso = new(1, 1, 0, 0), limb = new(0.772f, 0.662f, 1, 0), stripeV = new(1, 0.17f, 0.55f, 0),
                    };
                case HeroLook.Villain:
                    return new P
                    {
                        suit = "#5B4668", suit2 = "#46364F", skin = "#46364F", mask = "#46364F", cowl = "#4E3D5A", hair = "#46364F", extra = "#9A93A3",
                        glove = "#6E6476", boot = "#6E6476", belt = "#7B7284", metal = "#9A93A3", stripe = "#7B7284",
                        capeOut = "#857D8C", capeIn = "#A14A32", plate = "#7B7284", emblem = "#FF8A3C", glow = "#FF8A3C",
                        face = new(3, 2, 0, 0), torso = new(3, 1, 0, 0), limb = new(0.772f, 0.662f, 0, 1),
                    };                case HeroLook.Waver:
                {
                    string suit = "#" + ColorUtility.ToHtmlStringRGB(HeroInfo.Color(hero));
                    // dark = cape, mask, belt; trim = the hero's catalog trim (gloves, boots, collar, side band, badge).
                    (string dark, string trim, string skin, string badge) = hero switch
                    {
                        HeroId.Ember => ("#7A3B68", "#FBE3B4", "#D9A07A", "#FBE3B4"),
                        HeroId.Tide => ("#2A5C9C", "#DDF0F7", "#8E5B3E", "#DDF0F7"),
                        HeroId.Grove => ("#2F7D45", "#D7E89A", "#E0AE88", "#D7E89A"),
                        HeroId.Spark => ("#B5622F", "#3A3F7A", "#C88E66", "#3A3F7A"),
                        _ => ("#5B2C78", "#EFD27E", "#B9805A", "#EFD27E"),
                    };
                    // No round disc, no white gloves: the badge is the emblem itself. Spark's waver stays yellow + burnt orange
                    // (indigo only as the badge / band), never the yellow / blue / black split; Ember's is coral + plum + cream.
                    bool spark = hero == HeroId.Spark;
                    return new P
                    {
                        suit = suit, suit2 = dark, skin = skin, mask = dark, hair = "#9A4E2E", hair2 = "#C06C3C", extra = spark ? "#F3E6C4" : trim,
                        glove = spark ? "#F3E6C4" : trim, boot = spark ? "#F3E6C4" : trim,
                        belt = spark ? "#F3E6C4" : trim, metal = dark, stripe = spark ? "#F3E6C4" : trim,
                        capeOut = dark, capeIn = spark ? "#F3E6C4" : trim, plate = trim, emblem = hero == HeroId.Team ? dark : badge,
                        face = new(1, 0, 2, 0), torso = new(4, 1, 0, 0), limb = new(0.772f, 0.662f, 0, 0), cape = new(1, 0, 0, 0),
                    };
                }                default: // Team
                    return new P
                    {
                        suit = "#7E3F9E", suit2 = "#5B2C78", skin = "#B9805A", mask = "#4A2466", hair = "#4A3046", hair2 = "#5E3D58",
                        glove = "#5B2C78", boot = "#5B2C78", belt = "#E2AA48", metal = "#E2AA48", stripe = "#E2AA48",
                        capeOut = "#4B2E83", capeIn = "#E2AA48", plate = "#E2AA48", emblem = "#7E3F9E",
                        torso = new(1, 1, 0, 0), limb = new(0.772f, 0.662f, 1, 0), cape = new(1, 0, 0, 0),
                    };
            }
        }

        public static void Apply(MaterialPropertyBlock b, HeroLook look, HeroId hero, float scale)
        {
            P p = Palette(look, hero);
            b.SetColor(SuitId, H(p.suit));
            b.SetColor(Suit2Id, H(p.suit2));
            b.SetColor(SkinId, H(p.skin));
            b.SetColor(MaskId, H(p.mask ?? p.suit2));
            b.SetColor(CowlId, H(p.cowl ?? p.suit));
            b.SetColor(VisorId, H(p.visor));
            b.SetColor(HairId, H(p.hair));
            b.SetColor(Hair2Id, H(p.hair2 ?? p.hair));
            b.SetColor(ExtraId, H(p.extra));
            b.SetColor(GloveId, H(p.glove));
            b.SetColor(BootId, H(p.boot));
            b.SetColor(BeltId, H(p.belt));
            b.SetColor(MetalId, H(p.metal));
            b.SetColor(StripeColId, H(p.stripe));
            b.SetColor(CapeOutId, H(p.capeOut ?? p.suit2));
            b.SetColor(CapeInId, H(p.capeIn ?? p.suit));
            b.SetColor(PlateId, H(p.plate));
            b.SetColor(EmblemId, H(p.emblem ?? p.suit));
            b.SetColor(GlowId, H(p.glow));
            b.SetVector(FaceId, p.face);
            b.SetVector(TorsoId, p.torso);
            b.SetVector(LimbId, p.limb);
            b.SetVector(StripeId, p.stripeV);
            b.SetVector(CapeId, p.cape);
            float hs = look == HeroLook.Waver ? 1.5f : 1.42f; // HeroFigureBuilder.Style.head
            b.SetVector(HeadCId, new Vector4(0f, 1.475f + 0.105f * hs, 0f, hs));
            b.SetVector(FlutterId, new Vector4(0.015f, 5f, 0f, 0f));
            b.SetVector(MiscId, new Vector4(1.3f, 0.8f, 2.0f, 1.85f * scale));
        }
    }
}
