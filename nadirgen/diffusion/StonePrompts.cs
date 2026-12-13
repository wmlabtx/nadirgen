namespace nadirgen.diffusion;

public static class StonePrompts
{
    public static readonly string[] Stones =
    [
        "achroite", "actinolite", "adamite", "aegirine", "agate", "alabaster", "albite", "alexandrite", "almandine garnet",
        "amazonite", "amber", "amblygonite", "amethyst", "ametrine", "ammolite", "andalusite", "andesine", "andradite garnet",
        "anhydrite", "anyolite", "apatite", "apophyllite", "aquamarine", "aquaprase", "aragonite", "astrophyllite",
        "atacamite", "aventurine", "axinite", "azurite", "azurmalachite", "barite", "benitoite", "beryl", "binghamite",
        "bismuth", "black opal", "bloodstone", "blue john fluorite", "blue lace agate", "boulder opal", "bowenite",
        "brazilianite", "brochantite", "bronzite", "bumblebee stone", "bustamite", "bytownite", "calcite", "carnelian",
        "cavansite", "celestine", "chalcedony", "chalcopyrite", "charoite", "chiastolite", "chrome diopside",
        "chrysanthemum stone", "chrysoberyl", "chrysocolla", "chrysoprase", "cinnabar", "citrine", "clinohumite",
        "cobaltoan calcite", "copper ore", "cordierite", "covellite", "crazy lace agate", "crinoidal limestone",
        "crocoite", "cuprite", "dalmatian stone", "danburite", "datolite", "demantoid garnet", "dendritic agate", "diopside",
        "diamond", "dioptase", "dolomite", "dravite tourmaline", "dumortierite", "eilat stone", "emerald", "enhydro agate", "epidote",
        "erythrite", "eudialyte", "fire agate", "fire obsidian", "fire opal", "flint", "fluorite", "fordite", "fuchsite",
        "galena", "garnet", "gaspeite", "gem silica", "goethite", "golden sheen obsidian", "grandidierite", "grossular garnet",
        "gypsum", "hackmanite", "hauyne", "hawk's eye", "heliodor", "hematite", "hemimorphite", "hessonite", "hiddenite",
        "howlite", "hypersthene", "imperial jasper", "imperial topaz", "indicolite", "iolite", "iris agate", "jade",
        "jadeite", "jasper", "jet", "kambaba stone", "kammererite", "kunzite", "kyanite", "labradorite",
        "lake superior agate", "landscape marble", "lapis lazuli", "larimar", "larvikite", "lavender jadeite", "lazulite",
        "lepidolite", "leopard skin jasper", "lumachella", "mahogany obsidian", "malachite", "maw-sit-sit", "merlinite",
        "mexican onyx", "moldavite", "mookaite", "moonstone", "morganite", "moss agate", "mother of pearl", "nebula stone",
        "nephrite jade", "nuummite", "obsidian", "ocean jasper", "onyx", "opal", "orbicular jasper", "orpiment",
        "orthoceras limestone", "padparadscha sapphire", "pallasite meteorite", "paraiba tourmaline", "peanut wood", "peridot",
        "petoskey stone", "petrified wood",
        "picture jasper", "pietersite", "plume agate", "poppy jasper", "prase", "prehnite", "pyrite", "pyromorphite",
        "rainbow obsidian", "rainforest jasper", "realgar", "red beryl", "rhodochrosite", "rhodolite garnet", "rhodonite",
        "rock crystal", "rose quartz", "rubellite", "ruby", "ruby in zoisite", "ruby in fuchsite", "rutilated quartz",
        "sapphire", "sardonyx", "scolecite", "selenite", "seraphinite", "serpentine", "shattuckite",
        "shungite", "smithsonite", "smoky quartz", "snowflake obsidian", "soapstone", "sodalite", "spessartine garnet",
        "sphalerite", "spinel", "staurolite", "stibnite", "stichtite", "stromatolite", "sugilite",
        "sunstone", "tanzanite", "thulite", "tiffany stone", "tiger iron", "tiger's eye", "topaz",
        "tourmalinated quartz", "tourmaline", "travertine", "tsavorite", "turquoise", "turritella agate", "ulexite",
        "unakite", "uvarovite", "variscite", "verdite", "vesuvianite", "vivianite", "watermelon tourmaline", "wavellite",
        "willemite", "wulfenite", "zebra jasper", "zebra marble", "zincite", "zircon", "zoisite",

        "granite", "pink granite", "porphyry", "diorite", "gabbro", "anorthosite", "syenite", "pegmatite", "basalt",
        "vesicular basalt", "andesite", "rhyolite", "tuff", "ignimbrite", "pumice", "dunite", "kimberlite", "eclogite",
        "gneiss", "augen gneiss", "migmatite", "schist", "mica schist", "garnet schist", "phyllite", "slate", "quartzite",
        "marble", "serpentinite", "ophicalcite", "hornfels", "skarn", "amphibolite", "charnockite", "sandstone",
        "red sandstone", "cross-bedded sandstone", "siltstone", "shale", "mudstone", "limestone", "fossiliferous limestone",
        "oolitic limestone", "chalk", "chert", "banded iron formation", "conglomerate", "breccia", "jasper breccia",
        "coquina", "diatomite", "evaporite", "rock salt", "himalayan salt", "impact breccia",
        "iron meteorite with widmanstatten pattern",

        "calacatta marble", "carrara marble", "statuario marble", "nero marquina marble", "emperador marble",
        "rosso levanto marble", "verde guatemala marble", "portoro marble", "breccia pernice", "arabescato marble",
        "blue bahia granite", "labradorite granite", "baltic brown granite", "kashmir white granite", "black galaxy granite",
        "blue onyx", "green onyx", "honey onyx", "patagonia quartzite", "taj mahal quartzite", "azul macaubas quartzite",
        "fusion quartzite", "van gogh quartzite", "sodalite blue granite", "amazonite slab", "petrified wood slab",
    ];

    private static readonly string[] ExoticMaterials =
    [
        "damascus steel", "oxidized patinated copper", "peacock ore bornite", "crystallized titanium",
        "native dendritic silver", "forged bronze slag", "abalone shell", "mother of pearl nacre",
        "fossilized coral", "ammonite suture shell", "amber resin slab", "glacial blue ice",
        "frosted glacial ice slab", "iridescent slag glass", "stained cathedral glass", "dichroic prism glass",
        "petrified palm wood", "tarnished rainbow pyrite",
    ];

    private static readonly string[] LuminousMaterials =
    [
        "fluorescent yooperlite", "fluorescent fluorite", "fluorescent willemite", "fluorescent calcite",
        "hyalite opal", "hackmanite", "aether crystal", "void obsidian", "starlight quartz",
        "nebula glass", "frost opal", "magma slag", "astral bismuth", "celestial meteorite",
        "dragonscale jasper", "bioluminescent crystal", "luminous amber", "prismatic quartz",
    ];

    private static readonly string[] OrganicAccents =
    [
        "crustose yellow lichen", "green map lichen", "rust-orange rock lichen", "silver-grey lichen crust",
        "velvet green moss", "dark emerald moss", "dried golden moss", "blue-green algae patina",
        "pale mycelium threads", "ammonite shell fossils", "crinoid stem fossils", "fossilized fern imprints",
        "fossilized coral cells", "ancient shell imprints", "petrified root traces",
    ];

    private static readonly string[] LuminousOrganics =
    [
        "bioluminescent lichen", "glowing moss filaments", "luminous mycelium veins",
    ];

    private static readonly string[] FantasyMaterials =
    [
        "liquid mercury basalt", "ferrofluid obsidian", "smoked nebula glass", "cracked porcelain gold",
        "iridescent liquid chrome", "opalescent dragon-scale enamel", "charred volcanic porcelain",
        "holographic bismuth weave", "molten plasma slate", "frosted aurora quartz", "etched circuit obsidian",
        "oxidized velvet copper", "luminous stained lacquer", "pearlescent carbon slate", "frozen lightning glass",
        "bioluminescent resin slate", "iridescent beetle-shell enamel", "tarnished astral bronze",
        "vitrified stardust basalt", "cracked ceramic mercury", "crystalline silk glass", "metallic coral enamel",
        "translucent ember amber", "prismatic oil-slick titanium",
    ];

    private static readonly (string Code, string Text)[] Forms =
    [
        ("Wv", "wavy layered surface of {0}, thin flaking laminae"),
        ("Cn", "fine flowing contour layers of {0}, peeling mineral crust"),
        ("Pl", "smooth polished surface of {0}, soft glare"),
        ("Tr", "translucent surface of {0}, glassy depth"),
        ("Bk", "backlit translucent slab of {0}, thin glowing mineral layers"),
        ("Fr", "fractured surface of {0}, fine crack network"),
        ("Wt", "weathered surface of {0}, uneven relief"),
        ("Cl", "cleavage texture of {0}, stepped flat relief"),
        ("Hn", "honed flat surface of {0}, fine speckled grain"),
        ("Dr", "flat sparkling crystalline surface of {0}, fine glittering micro-facets"),
        ("Pr", "polished geometric veined slab of {0}, angular crystalline zones"),
        ("Bo", "polished botryoidal cross-section of {0}, concentric rounded rings"),
        ("Ac", "radiating fibrous starburst surface of {0}, fine needle texture"),
        ("Hp", "stepped hopper crystal terraces of {0}, geometric labyrinth relief"),
        ("Hx", "polygonal columnar mosaic of {0}, tight hexagonal joints"),
        ("Ge", "polished concentric banded slab of {0}, crystalline core rings"),
        ("Br", "angular breccia fragments of {0} cemented in dark matrix"),
        ("Ch", "fibrous chatoyant silk texture of {0}, shimmering parallel threads"),
        ("Vs", "cut porous volcanic slab of {0}, flat surface with dark mineral pores"),
        ("Oo", "oolitic stone slab cross-section of {0}, tightly fused mineral grains"),
        ("Dn", "polished dendritic slab surface of {0}, dark branching mineral patterns"),
        ("St", "concentric stalactite cross-section of {0}, rhythmic mineral rings"),
    ];

    private static readonly (string Code, string Text)[] ExoticForms =
    [
        ("Et", "etched flowing wave pattern of {0}, fine metallic grain"),
        ("Ox", "oxidized weathered relief of {0}, layered patina crust"),
        ("Ir", "iridescent layered sheen of {0}, organic rippling shimmer"),
        ("Lt", "translucent crystalline slab of {0} with trapped micro-bubbles"),
        ("Sh", "shattered faceted mosaic of {0}, sharp prismatic reflections"),
        ("Fs", "cellular fossil cross-section of {0}, intricate geometric chambers"),
        ("Hm", "hammered forged surface of {0}, rich micro-textured relief"),
        ("Sl", "swirling melted slag texture of {0}, glassy flowing ridges"),
        ("Tc", "geometric inlaid slab surface of {0}, crisp stepped mineral bands"),
        ("Rn", "wet rain-slicked surface of {0}, glossy specular highlights"),
    ];

    private static readonly (string Code, string Text)[] LuminousForms =
    [
        ("Uv", "ultraviolet fluorescent {0} slab glowing with neon veins in dark rock"),
        ("Up", "flat dark rock slab of {0} lit by vivid UV-fluorescent glowing pockets"),
        ("Lv", "flat cracked volcanic surface of {0} with glowing molten embers inside fissures"),
        ("Bi", "polished translucent slab of {0} with bioluminescent filaments glowing inside"),
        ("Gl", "ethereal glowing crystalline surface of {0}, internal neon caustics"),
        ("Ps", "polished obsidian-like surface of {0} laced with luminous plasma veins"),
        ("Dc", "flat dichroic glass surface of {0}, holographic prismatic reflections"),
        ("Hc", "flat honeycomb mineral surface of {0}, softly illuminated hexagonal cells"),
        ("Nb", "polished translucent surface of {0} with frozen cosmic dust and starlight flecks"),
        ("Rf", "flat dark stone surface of {0} crossed by glowing crystalline fracture lines"),
    ];

    private static readonly (string Code, string Text)[] FantasyForms =
    [
        ("Mr", "polished matte slab of {0} laced with frozen liquid mercury veins"),
        ("Ff", "flat dark slab of {0} patterned with frozen magnetic ferrofluid swirls"),
        ("Kn", "cracked porcelain-like slab of {0} repaired with glowing kintsugi seams"),
        ("Cr", "etched flat plate of {0} inlaid with circuit-like metallic traces"),
        ("Sc", "glazed flat surface of {0} with iridescent overlapping scale cells"),
        ("Nb", "translucent polished resin slab of {0} with swirling cosmic nebula clouds"),
        ("Lg", "dark vitrified slab of {0} split by frozen branching lightning veins"),
        ("Ch", "liquid chrome rippled surface of {0}, mirror-smooth frozen waves"),
        ("Lq", "layered cracked lacquer surface of {0} revealing luminous metallic underlayers"),
        ("Gl", "fused stained-glass slab of {0}, dark leaded seams and glowing panes"),
        ("My", "translucent dark slab of {0} threaded with glowing bioluminescent mycelium"),
        ("Dm", "forged iridescent damascus plate of {0}, hypnotic folded rainbow bands"),
        ("Vr", "flat enameled slab of {0} divided into glowing cellular voronoi plates"),
        ("Sp", "matte dark stone slab of {0} dusted with iridescent metallic stardust veins"),
    ];

    private static readonly string[] Pairs =
    [
        "{0} with veins of {1}", "{0} banded with layers of {1}", "{0} blending into patches of {1}",
        "{0} with {1} filling the cracks", "{0} with translucent seams of {1}", "{0} and {1} in swirling bands",
        "{0} encrusted with tiny {1} crystals", "{0} fractured and healed with {1}",
    ];

    private static readonly string[] Trios =
    [
        "{0} with veins of {1} and flecks of {2}",
        "{0} banded with {1} and encrusted with {2}",
        "{0} blending into {1} with {2} filling the cracks",
        "{0}, {1} and {2} in swirling bands",
        "{0} fractured with seams of {1} and pockets of {2}",
        "{0} slab with bands of {1} and seams of {2}",
    ];

    private static readonly string[] Palettes =
    [
        "pale blue-grey and mustard yellow", "deep cobalt blue and cyan", "teal and rust orange",
        "cream, ochre and brown", "charcoal grey and silver white", "olive and moss green",
        "burgundy red and pink", "violet and smoky grey", "honey amber and white", "black with golden brown",
        "salmon pink and slate grey", "emerald green and ivory",
    ];

    private static readonly string[] LuminousPalettes =
    [
        "electric cyan and deep indigo", "neon magenta and obsidian black", "molten orange and charcoal ash",
        "acid green and ultraviolet purple", "bioluminescent teal and midnight blue", "golden plasma and dark basalt",
        "crimson ember and smoky violet", "glacial ice blue and silver white",
    ];

    private static readonly string[] Features =
    [
        "fine white fracture lines", "rusty seams", "iron oxide staining", "healed cracks", "shallow chip scars",
        "clear and cloudy zones", "grainy speckled patches", "thin translucent layers", "iridescent flashes",
        "fine banding", "concentric bands", "glassy internal fractures", "mottled patches", "pitted texture",
        "sharp color boundaries", "embedded golden pyrite cubes", "gold kintsugi-like metallic veins",
        "copper-green verdigris patina", "trapped air bubbles and phantom layers", "sparkling mica flakes",
        "glowing hairline cracks", "dendritic fern-like branches", "voronoi crack cells",
        "rainbow dichroic reflections", "fossilized spiral inclusions",
    ];

    private static readonly (string Code, string Text)[] Lighting =
    [
        ("Rk", "raking side light emphasizing deep micro-relief"),
        ("Bl", "strong backlighting glowing through translucent layers"),
        ("Ir", "iridescent oil-slick rainbow sheen"),
        ("Wt", "wet glistening rain-slicked surface"),
        ("Mt", "metallic mirror luster"),
        ("Cs", "internal caustics and subsurface scattering"),
        ("Mf", "frosted matte velvet finish"),
    ];

    private static readonly (string Code, string Text)[] LuminousLighting =
    [
        ("Uv", "under ultraviolet blacklight"),
        ("Bi", "soft internal bioluminescent glow"),
        ("Fi", "intense fiery glow radiating from deep cracks"),
        ("Hl", "holographic prismatic caustics"),
        ("Sn", "subsurface neon scattering in dark stone"),
    ];

    public const string Tail = ", edge-to-edge full frame slab texture, sharp focus";

    public static string Random(Random random, out string stone) =>
        Random(random, out stone, out _);

    public static string Random(Random random, out string stone, out string code)
    {
        double roll = random.NextDouble();
        if (roll < 0.45) {
            return RandomClassic(random, out stone, out code);
        }

        if (roll < 0.62) {
            return RandomExotic(random, out stone, out code);
        }

        if (roll < 0.80) {
            return RandomLuminous(random, out stone, out code);
        }

        return RandomFantasy(random, out stone, out code);
    }

    private static string RandomClassic(Random random, out string stone, out string code)
    {
        stone = Stones[random.Next(Stones.Length)];
        string subject = CombineMaterials(random, ref stone, pairChance: 0.35, trioChance: 0.15, out string stoneCode, out bool isTrio);

        var form = Forms[random.Next(Forms.Length)];
        string text = string.Format(form.Text, subject);

        if (random.NextDouble() < 0.45) {
            text += ", " + Palettes[random.Next(Palettes.Length)];
        }

        AppendFeatures(random, ref text, allowSecond: !isTrio);

        string lightCode = string.Empty;
        if (random.NextDouble() < 0.5) {
            var light = Lighting[random.Next(Lighting.Length)];
            text += ", " + light.Text;
            lightCode = light.Code;
        }

        code = $"C{form.Code}{stoneCode}{lightCode}";
        return text + Tail;
    }

    private static string RandomExotic(Random random, out string stone, out string code)
    {
        stone = ExoticMaterials[random.Next(ExoticMaterials.Length)];
        string subject = CombineMaterials(random, ref stone, pairChance: 0.30, trioChance: 0.12, out string stoneCode, out _);

        var form = ExoticForms[random.Next(ExoticForms.Length)];
        string text = string.Format(form.Text, subject);

        if (random.NextDouble() < 0.4) {
            text += ", " + Palettes[random.Next(Palettes.Length)];
        }

        AppendFeatures(random, ref text, allowSecond: false);

        string lightCode = string.Empty;
        if (random.NextDouble() < 0.6) {
            var light = Lighting[random.Next(Lighting.Length)];
            text += ", " + light.Text;
            lightCode = light.Code;
        }

        code = $"E{form.Code}{stoneCode}{lightCode}";
        return text + Tail;
    }

    private static string RandomLuminous(Random random, out string stone, out string code)
    {
        stone = LuminousMaterials[random.Next(LuminousMaterials.Length)];
        string subject = CombineMaterials(random, ref stone, pairChance: 0.30, trioChance: 0.15, out string stoneCode, out _, luminous: true);

        var form = LuminousForms[random.Next(LuminousForms.Length)];
        string text = string.Format(form.Text, subject);

        if (random.NextDouble() < 0.6) {
            text += ", " + LuminousPalettes[random.Next(LuminousPalettes.Length)];
        }

        AppendFeatures(random, ref text, allowSecond: false);

        string lightCode = string.Empty;
        if (random.NextDouble() < 0.7) {
            var light = LuminousLighting[random.Next(LuminousLighting.Length)];
            text += ", " + light.Text;
            lightCode = light.Code;
        }

        code = $"L{form.Code}{stoneCode}{lightCode}";
        return text + Tail;
    }

    private static string RandomFantasy(Random random, out string stone, out string code)
    {
        stone = FantasyMaterials[random.Next(FantasyMaterials.Length)];
        string subject = CombineMaterials(random, ref stone, pairChance: 0.30, trioChance: 0.10, out string stoneCode, out _, luminous: true);

        var form = FantasyForms[random.Next(FantasyForms.Length)];
        string text = string.Format(form.Text, subject);

        double paletteRoll = random.NextDouble();
        if (paletteRoll < 0.45) {
            text += ", " + LuminousPalettes[random.Next(LuminousPalettes.Length)];
        }
        else if (paletteRoll < 0.70) {
            text += ", " + Palettes[random.Next(Palettes.Length)];
        }

        AppendFeatures(random, ref text, allowSecond: false);

        string lightCode = string.Empty;
        double lightRoll = random.NextDouble();
        if (lightRoll < 0.35) {
            var light = LuminousLighting[random.Next(LuminousLighting.Length)];
            text += ", " + light.Text;
            lightCode = light.Code;
        }
        else if (lightRoll < 0.60) {
            var light = Lighting[random.Next(Lighting.Length)];
            text += ", " + light.Text;
            lightCode = light.Code;
        }

        code = $"F{form.Code}{stoneCode}{lightCode}";
        return text + Tail;
    }

    private static string CombineMaterials(Random random, ref string stone, double pairChance, double trioChance, out string stoneCode, out bool isTrio, bool luminous = false)
    {
        string primary = stone;
        stoneCode = MaterialCode(primary);
        isTrio = false;
        double roll = random.NextDouble();

        if (roll < trioChance) {
            isTrio = true;
            string second = PickSecondary(random, luminous, primary);
            string third = PickSecondary(random, luminous, primary, second);
            stone = $"{primary} + {second} + {third}";
            stoneCode += MaterialCode(second) + MaterialCode(third);
            return string.Format(Trios[random.Next(Trios.Length)], primary, second, third);
        }

        if (roll < trioChance + pairChance) {
            string second = PickSecondary(random, luminous, primary);
            stone = $"{primary} + {second}";
            stoneCode += MaterialCode(second);
            return string.Format(Pairs[random.Next(Pairs.Length)], primary, second);
        }

        return primary;
    }

    private static string PickSecondary(Random random, bool luminous, string exclude1, string? exclude2 = null)
    {
        string pick;
        do {
            double roll = random.NextDouble();
            if (luminous && roll < 0.15) {
                pick = LuminousOrganics[random.Next(LuminousOrganics.Length)];
            }
            else if (roll < 0.25) {
                pick = OrganicAccents[random.Next(OrganicAccents.Length)];
            }
            else {
                pick = Stones[random.Next(Stones.Length)];
            }
        }
        while (pick.Equals(exclude1) || pick.Equals(exclude2));
        return pick;
    }

    private static void AppendFeatures(Random random, ref string text, bool allowSecond)
    {
        int first = random.Next(Features.Length);
        text += ", " + Features[first];
        if (allowSecond && random.NextDouble() < 0.45) {
            int second = (first + 1 + random.Next(Features.Length - 1)) % Features.Length;
            text += ", " + Features[second];
        }
    }

    private static string MaterialCode(string material)
    {
        const string fluorescentPrefix = "fluorescent ";
        var span = material.AsSpan();
        if (span.StartsWith(fluorescentPrefix, StringComparison.OrdinalIgnoreCase)) {
            span = span[fluorescentPrefix.Length..];
        }

        Span<char> chars = stackalloc char[2];
        int count = 0;
        foreach (char c in span) {
            if (char.IsLetter(c)) {
                chars[count++] = count == 1 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c);
                if (count == 2) break;
            }
        }

        return new string(chars[..count]);
    }
}
