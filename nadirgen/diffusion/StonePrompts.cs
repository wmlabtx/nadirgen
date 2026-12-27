namespace nadirgen.diffusion;

/*
Stones (basic) to exclude:

jewelry: alexandrite, amethyst, chrysoberyl, citrine, diamond, garnet, hessonite, morganite, peridot, rubellite, ruby, sapphire, spinel,
tanzanite, tourmaline, tsavorite, wulfenite, zircon, aether crystal, amber resin 

flat pebbles: albite, amazonite, amber, amblygonite, anthracite coal, apatite, arsenopyrite, basalt, benitoite, bismuth, bumblebee stone,
carnelian, cassiterite, chrysanthemum stone, conglomerate, copper ore, diorite, dolostone, flint, forsterite, gabbro, hematite,
himalayan salt, hornfels, howlite, iolite, magnesite, moonstone, mudstone, opal, prehnite, pumice, pyrite, ruby in zoisite,
shungite, tetrahedrite, unakite, vesuvianite, abalone shell, ammonite suture shell, astral bismuth, cracked porcelain gold,
crystallized titanium, holographic bismuth weave, jet gemstone, tarnished pyrite, translucent ember amber


3D: bioluminescent crystal

"jet" is a jet, an airplane :)
"hawk's eye" is literally a hawk's eye :)
"native dendritic silver" - trees
"nebula glass" - cosmos
"stained cathedral glass" - mosaic

 */

public static class StonePrompts
{
    // what makes up the main texture: minerals and kinds of a surface
    public static readonly string[] Bases =
    [
        "achroite", "actinolite", "adamite", "aegirine", "agate", "ajoite", "alabaster", "amethyst geode", "ametrine",
        "ammolite", "amphibolite", "andalusite", "andesine", "andesite", "anglesite", "anhydrite", "annabergite",
        "anodized titanium with blue, violet and gold heat colors", "anorthosite", "anyolite", "aplite", "apophyllite",
        "aquamarine", "aquaprase", "aragonite", "arkose", "astrophyllite", "atacamite", "augite", "autunite",
        "aventurine", "axinite", "azurite", "azurmalachite", "banded chalcedony in pastel layers",
        "banded iron formation", "banded iron formation layers", "barite",
        "bark and leaf litter imprints in coal shale", "basalt flow with fine cracking", "beryl", "binghamite",
        "bioluminescent resin slate", "black opal", "bloodstone", "blueschist", "bornite", "botswana agate",
        "boulder opal", "bowenite", "brazilianite", "breccia", "breccia pernice", "brochantite", "bronzite", "brucite",
        "bustamite", "bytownite", "calcite", "carbonatite", "carved erosional channels", "cavansite",
        "cavernous weathered rock with scoured grooves", "celestial meteorite", "celestine", "cerussite", "chabazite",
        "chalcedony", "chalcocite", "chalcopyrite", "chalk", "charnockite", "charoite", "charred volcanic porcelain",
        "chert", "chiastolite", "chondrite meteorite", "chromite", "chrysocolla", "chrysoprase", "cinnabar",
        "claystone", "clinohumite", "cloudy banded jade", "coarse interlocking crystal grain",
        "columnar jointed cracking pattern", "compacted tuff in fine layers", "concentric agate banding",
        "conchoidal glassy fracture surface", "contorted banded gneiss", "contorted flow banding",
        "copper stain streaks", "coquina", "cordierite", "covellite", "cracked ceramic mercury",
        "cracked glassy surface with internal fractures", "crackled crazing network", "crazy lace swirling bands",
        "crocoite", "cross-bedded sandstone layers", "crystal-lined vein walls", "crystalline silk glass",
        "cubic galena crystals", "cuprite", "dacite", "dalmatian stone", "damascus steel", "danburite", "datolite",
        "delicate dendritic-free pale banding", "dense bed of countless ammonite imprints in grey limestone",
        "desert rose gypsum", "diatomite", "dichroic prism glass", "diopside", "dioptase", "dolomite",
        "drusy quartz crystal carpet", "dumortierite", "dunite", "eclogite", "eilat stone", "emerald", "enstatite",
        "epidote", "eroded sandstone with deep grooves", "erythrite", "etched circuit obsidian", "euclase",
        "eudialyte", "evaporite", "ferrofluid obsidian", "fine laminated shale layers", "fine layered siltstone",
        "fine porous grain", "fine ribboned amethyst banding", "fine speckled granite grain",
        "fine veined translucent alabaster", "flame opal", "flow-folded rhyolite bands",
        "flowing marbling with thick bands", "flowstone drapery bands", "fluorescent calcite", "fluorescent fluorite",
        "fluorescent mineral patches under ultraviolet", "fluorescent willemite", "fluorescent yooperlite", "fluorite",
        "folded and sheared layered rock", "folded mylonite ribbons", "fordite", "forged bronze slag",
        "fossil leaf imprints layered in dark shale", "fossilized coral", "fractured crystalline cleavage facets",
        "fractured stone with healed veins", "frost opal", "frosted aurora quartz", "frosted ice",
        "frozen lightning glass", "frozen mineral flow with glassy ripples", "frozen waves of banded stone",
        "fuchsite", "fulgurite", "fused glassy melt swirls", "galena",
        "galvanized zinc with frost-like spangle crystals", "gaspeite", "gem silica", "geode with a crystal rim",
        "geyserite", "glacial ice", "glassy flow ripples in dark stone", "glassy volcanic flow streaks", "gneiss",
        "gneiss banding with folded ribbons", "goethite", "gold kintsugi-like veins in cracked stone",
        "golden pyrite cubes", "golden sheen obsidian", "grandidierite", "granite", "granulite", "graphite",
        "greenschist", "grey native arsenic with botryoidal metallic crust", "greywacke", "gypsum", "hackmanite",
        "halite", "hammered brass", "hauyne", "hawk's eye quartz", "heliodor", "hemimorphite", "heulandite",
        "hiddenite", "hornblende", "hyalite opal", "hypersthene", "ignimbrite", "ilmenite", "indicolite",
        "ink diffusion clouds in translucent stone", "interlayered translucent and opaque bands",
        "iridescent liquid chrome", "iridescent oil-slick sheen on dark stone", "iridescent slag glass",
        "iron meteorite", "iron oxide staining bands", "ironstone", "jade", "jadeite", "jasper", "kambaba stone",
        "kammererite", "kimberlite", "komatiite", "kornerupine", "kunzite", "kyanite", "labradorite",
        "lace agate with fine looping bands", "laminated onyx", "lamprophyre", "lapis lazuli",
        "large crystals in a fine grained matrix", "larimar", "larvikite", "layered travertine banding",
        "layered tufa", "lazulite", "lepidolite", "liesegang rhythmic rings", "limestone", "liquid mercury basalt",
        "lumachella", "luminous amber", "luminous stained lacquer", "magma slag", "magnetite", "malachite",
        "manganese streaks in pale stone", "marble", "marble with dense veining", "marbled soapstone swirls",
        "marcasite", "maw-sit-sit", "merlinite", "metallic coral enamel", "microcline", "migmatite",
        "migmatite swirled melt folds", "milky layered calcite", "mimetite", "mineral crust peeling in thin flakes",
        "mineral deposits in thin sheets", "mineral spring deposits in banded layers",
        "moire interference bands in polished stone", "moldavite", "molten glow in deep crevices",
        "molten plasma slate", "molybdenite", "monzonite", "mookaite", "mottled marbled veins", "mylonite",
        "native copper", "native gold", "native silver", "native sulfur", "natrolite", "nepheline", "neptunite",
        "nested orbicular rings", "network of fine mineral veins", "norite", "nuummite", "obsidian",
        "obsidian flow bands", "ocean jasper orbicular swirls", "okenite", "olivenite", "onyx", "ophicalcite",
        "orpiment", "orthoclase", "oxidized layered crust", "oxidized patinated copper", "oxidized velvet copper",
        "pahoehoe lava", "painite", "pallasite meteorite", "peacock ore bornite", "pearlescent carbon slate",
        "pectolite", "pegmatite", "peridotite", "petoskey stone", "petrified palm wood", "petrified wood", "phenakite",
        "phonolite", "phosphorite", "phyllite", "phyllite silky sheen folds", "pietersite",
        "plume patterns in translucent stone", "polished fossil-free limestone with fine seams",
        "polished veined slab", "porphyry", "prase", "prismatic oil-slick titanium", "prismatic quartz", "proustite",
        "pyromorphite", "pyrrhotite", "quartz", "quartzite", "rainbow banding in a polished slab", "rainbow obsidian",
        "realgar", "rhodochrosite", "rhodonite", "rhyolite", "ribbon agate stripes", "ripple-marked layers",
        "rippling liquid-like stone flow", "rock crystal", "rock salt", "ropy cooled lava folds",
        "rough ore crust with iridescent tarnish", "ruby in fuchsite", "sandstone", "sardonyx", "scapolite",
        "scheelite", "schist", "schist foliation with glittering layers", "schlieren streaks in granite", "scolecite",
        "scoria", "scorodite", "selenite", "septarian cracks filled with crystal", "septarian nodule", "seraphinite",
        "serpentine", "serpentine veining in dark green stone", "serpentinite", "shale", "shattuckite",
        "sheared mylonite streaks", "siderite", "silky fibrous bands", "sillimanite", "siltstone",
        "silver sheen obsidian", "silvery cobaltite crystals with pink tarnish", "silvery metallic ribbons", "skarn",
        "slate", "slickensided polished fault surface", "smithsonite", "smoked nebula glass",
        "smoky cloudy mineral depths", "smooth polished flowing bands", "soapstone", "sodalite",
        "sparkling micro-facets", "spectrolite", "specular metallic sheen layers", "sphalerite",
        "spiral swirled banding", "stalagmite growth layers", "starlight quartz", "staurolite",
        "stepped iridescent bismuth hopper crystals", "stibnite", "stichtite", "stilbite",
        "streaked metallic ore texture", "streaked metamorphic banding", "stromatolite", "strontianite",
        "stylolite seams in limestone", "sugary quartzite grain", "sugilite", "sulfur crystalline crust", "sunstone",
        "swirled translucent onyx banding", "swirling chalcedony clouds", "swirling lava flow banding", "syenite",
        "taaffeite", "tarnished astral bronze", "tektite", "thick branching veins cutting through dark stone",
        "thick sedimentary layers with erosion grooves", "thin rusty veins across weathered rock",
        "thin section grains under polarized light", "thulite", "thunderegg", "tiffany stone", "tiger iron",
        "tiger stripe layers", "tiger's eye", "tight wavy lamination", "tightly folded strata", "titanite", "tonalite",
        "topaz", "torbernite", "trachyte", "travertine", "travertine pores and pale patches", "tremolite", "tufa",
        "tuff", "turbidite", "turquoise", "ulexite", "uvarovite", "vanadinite", "variscite",
        "varved fine layers of sediment", "verdite", "vitrified stardust basalt", "vivianite", "void obsidian",
        "watercolor-like bleeding mineral stains", "wavellite", "wavy ribbon banding", "weathered pitted surface",
        "white stone with a network of dark veins", "willemite", "wind-carved flowing contour lines", "witherite",
        "wolframite", "wollastonite", "zebra jasper", "zincite", "zoisite",
    ];

    private const int CodeLength = 4;
    private const double EffectChance = 0.7;
    private const double CoreEffectShare = 0.5;
    private const double LightChance = 0.25;
    private const double InlayChance = 0.5;
    private const double SingleShare = 0.5;
    private const double PairShare = 0.3;
    private const double ColorChance = 0.4;
    private const double PropertyChance = 0.2;

    public const string Head = "flat texture, ";
    public const string Tail = ", full frame, sharp focus";

    public static string Random(Random random, out string stone) =>
        Random(random, out stone, out _);

    public static string Random(Random random, out string stone, out string code)
    {
        // layers: one to three units, then an optional object set into them, then an optional effect
        var units = PickUnits(random, UnitCount(random));
        var texts = units.Select(unit => unit.Text).ToArray();
        var body = texts[0];
        var fragments = units.SelectMany(unit => unit.Parts).ToList();
        var names = units.Select(unit => unit.Text).ToList();
        if (units.Length > 1) {
            var mixes = units.Length == 2 ? PairMixes : TripleMixes;
            var mix = mixes[random.Next(mixes.Length)];
            body = string.Format(mix, texts);
            fragments.Insert(0, mix);
        }

        if (random.NextDouble() < InlayChance) {
            string item;
            do item = Objects[random.Next(Objects.Length)];
            while (units.Any(unit => unit.Base == item));

            var way = ObjectWays[random.Next(ObjectWays.Length)];
            body = string.Format(way, body, item);
            fragments.InsertRange(0, [way, item]);
            names.Add(item);
        }

        if (random.NextDouble() < EffectChance) {
            var effects = random.NextDouble() < CoreEffectShare ? CoreEffects : Effects;
            var effect = effects[random.Next(effects.Length)];
            body = string.Format(effect, body);
            fragments.Insert(0, effect);
        }

        if (random.NextDouble() < LightChance) {
            var light = Lights[random.Next(Lights.Length)];
            body = $"{body}, {light}";
            fragments.Insert(0, light);
        }

        stone = string.Join(" + ", names);
        code = string.Concat(fragments.Select(Code));
        return Single(body);
    }

    // a unit is a base, sometimes with its own color and property
    private readonly record struct Unit(string? Property, string? Color, string Base)
    {
        public IEnumerable<string> Parts => new[] { Property, Color, Base }.OfType<string>();

        public string Text => string.Join(' ', Parts);
    }

    // mixes are layered, so they are not wanted too often
    private static int UnitCount(Random random)
    {
        double roll = random.NextDouble();
        return roll < SingleShare ? 1 : roll < SingleShare + PairShare ? 2 : 3;
    }

    private static Unit[] PickUnits(Random random, int count)
    {
        var picked = new List<Unit>(count);
        while (picked.Count < count) {
            var name = Bases[random.Next(Bases.Length)];
            if (picked.Any(unit => unit.Base == name)) continue;

            var color = random.NextDouble() < ColorChance ? SurfaceColors[random.Next(SurfaceColors.Length)] : null;
            var property = random.NextDouble() < PropertyChance ? SurfaceProperties[random.Next(SurfaceProperties.Length)] : null;
            picked.Add(new Unit(property, color, name));
        }

        return [.. picked];
    }

    // a prompt which does not fit is thrown away, and a new one is made
    public static string Random(Random random, Func<string, bool> fits, out string stone, out string code)
    {
        string prompt;
        do prompt = Random(random, out stone, out code);
        while (!fits(prompt));
        return prompt;
    }

    // experimental: a volumetric side view which welcomes the depth of field, not used by Random
    public static string SideView(string material) =>
        $"side view of a rugged {material} rock outcrop, macro photography, deep 3d relief, shallow depth of field, soft bokeh";

    // experimental: a sharp close-up with volume, not used by Random
    public static string Relief(string material) =>
        $"{material} mineral surface filling the frame, sculpted relief, studio side lighting, focus stacked";

    // a unit gets a random property and a random color before its base
    public static readonly string[] SurfaceProperties =
    [
        "chatoyant", "cloudy", "crystalline", "dusty", "etched", "fibrous", "frosted", "glassy", "glossy", "grainy",
        "gritty", "honed", "iridescent", "lacquered", "lustrous", "matte", "metallic", "milky", "opalescent",
        "oxidized", "pearly", "polished", "porous", "resinous", "rough", "shimmering", "silky", "smoky", "sparkling",
        "speckled", "streaky", "sugary", "translucent", "vitreous",
    ];

    public static readonly string[] SurfaceColors =
    [
        "amber", "apricot", "aqua", "azure", "black and gold", "black and white", "blue and orange", "blue and white",
        "bone white", "bronze", "burgundy", "burnt orange", "cerulean", "charcoal black", "chartreuse",
        "chocolate brown", "cobalt blue", "copper", "coral", "cream", "crimson and cream", "crimson red", "cyan",
        "emerald and gold", "emerald green", "forest green", "fuchsia", "golden yellow", "green and gold",
        "green and pink", "gunmetal", "indigo", "ivory", "jade green", "lavender", "lemon yellow", "lilac",
        "lime green", "magenta", "maroon", "midnight black", "mint", "moss green", "mustard", "navy blue", "ochre",
        "olive green", "orange and teal", "orchid", "peach", "pearl white", "periwinkle", "pink and gray", "plum",
        "purple and gold", "raspberry", "red and black", "rose pink", "royal blue", "rust", "saffron", "sage green",
        "salmon", "scarlet", "sienna", "sky blue", "tangerine", "teal", "teal and rust", "terracotta",
        "turquoise and brown", "ultramarine", "vermilion", "violet", "wine red", "yellow and violet",
    ];

    // the text which goes to the model
    public static string Single(string material) => Head + material + Tail;

    // the effects which the model draws well, {0} is the material
    public static readonly string[] Effects =
    [
        "{0}, gold kintsugi-like metallic veins",
        "{0}, glassy internal fractures",
        "{0}, intense fiery glow",
        "{0}, iridescent oil-slick rainbow sheen",
        "{0}, fluorescent minerals under shortwave ultraviolet",
        "luminous amber light inside cracks of dark {0}",
        "glowing translucent crystals embedded in dark {0}, night",
        "glowing cyan crystal veins in dark {0}",
        "dark crystal prisms of {0}, internal fire and light dispersion",
        "{0}, columnar basalt-like cross-section",
        "{0}, labradorescent blue flash",
        "{0}, rough ore crust, peacock iridescent tarnish",
        "{0}, crumpled faceted molten surface",
        "{0}, thin rusty veins across weathered rock",
        "{0}, thin section under cross-polarized light",
        "{0}, septarian filled cracks",
        "{0}, plume agate inclusions",
        "{0}, jagged broken relief, even lighting",
        "{0}, fluorescent calcite and willemite patches, red and green glow",
        "{0}, neon magenta glow seeping from hairline cracks",
        "{0}, glowing ember-orange hot spots like cooling slag",
        "{0}, turquoise copper patina runs over bronze-brown metal",
        "{0}, fine gold flecks scattered across dark glass",
        "{0}, heat tint temper colors of gold, blue and violet",
        "{0}, white salt efflorescence crust in patches",
        "{0}, green verdigris patina blooming in patches",
        "backlit translucent slab of {0} glowing from behind",
        "{0}, botryoidal clusters of tiny rounded bubbles",
        "{0}, frozen gas bubbles and vesicles",
    ];

    // lighting, the model hears only these: the direction of the light (top, left, right) changes almost nothing
    public static readonly string[] Lights =
    [
        "strong backlighting glowing through translucent layers",
        "raking side light emphasizing deep micro-relief",
        "wet glistening",
    ];

    // the strongest effects, half of all the effects are taken from here
    public static readonly string[] CoreEffects =
    [
        "{0}, gold kintsugi-like metallic veins",
        "{0}, intense fiery glow",
        "{0}, iridescent oil-slick rainbow sheen",
        "luminous amber light inside cracks of dark {0}",
        "glowing translucent crystals embedded in dark {0}, night",
        "glowing cyan crystal veins in dark {0}",
        "dark crystal prisms of {0}, internal fire and light dispersion",
        "{0}, neon magenta glow seeping from hairline cracks",
        "{0}, glowing ember-orange hot spots like cooling slag",
        "backlit translucent slab of {0} glowing from behind",
    ];

    // ways to mix two materials so that both stay visible
    public static readonly string[] PairMixes =
    [
        "sedimentary cross-section, tightly folded strata of {0} and {1}",
        "blotchy mottled {0} and {1}",
        "concentric rings of {0} and {1}, agate-like cross-section",
        "speckled {0} with grains of {1}",
        "thick branching veins of {0} cutting through {1}",
        "{0} cracked, with {1} filling the cracks",
        "swirled marbling of {0} and {1}, thick flowing bands",
    ];

    // the same ways for three materials
    public static readonly string[] TripleMixes =
    [
        "sedimentary cross-section, tightly folded strata of {0}, {1} and {2}",
        "blotchy mottled {0}, {1} and {2}",
        "concentric rings of {0}, {1} and {2}, agate-like cross-section",
        "speckled {0} with grains of {1} and {2}",
        "thick branching veins of {0} and {1} cutting through {2}",
        "{0} cracked, with {1} and {2} filling the cracks",
        "swirled marbling of {0}, {1} and {2}, thick flowing bands",
    ];

    // not fit for a base (see the comment above), but their texture can grow into one
    public static readonly string[] Objects =
    [
        "abalone shell", "aether crystal", "albite", "alexandrite", "amazonite", "amber", "amber resin", "amblygonite",
        "amethyst", "anthracite coal", "apatite", "arsenopyrite", "astral bismuth", "basalt",
        "benitoite", "bioluminescent crystal", "bismuth", "bumblebee stone", "carnelian", "cassiterite",
        "chrysanthemum stone", "chrysoberyl", "citrine", "conglomerate", "copper ore", "cracked porcelain gold",
        "crystallized titanium", "diamond", "diorite", "dolostone", "flint", "forsterite", "gabbro", "garnet",
        "hematite", "hessonite", "himalayan salt", "holographic bismuth weave", "hornfels", "howlite", "iolite",
        "jet gemstone", "magnesite", "moonstone", "morganite", "mudstone", "native dendritic silver", "nebula glass",
        "opal", "peridot", "prehnite", "pumice", "pyrite", "rubellite", "ruby", "ruby in zoisite", "sapphire",
        "shungite", "spinel", "stained cathedral glass", "tanzanite", "tarnished pyrite", "tetrahedrite", "tourmaline",
        "translucent ember amber", "tsavorite", "unakite", "vesuvianite", "wulfenite", "zircon",
    ];

    // {0} is the base, {1} the object
    public static readonly string[] ObjectWays =
    [
        "{1} texture bleeding into {0} along natural fractures",
        "{0} with {1} texture filling its fissures across the whole surface",
        "molten {1} poured into the cracks of {0}",
        "{0} with glassy {1} droplets on the surface",
        "{0} with swirls of translucent {1} resin",
        "{1} crystal deep inside glassy {0}, refracting light from within",
    ];

    // the code lists the layers from the outer one: [light] [effect] [way item] [mix] units, a unit is property color base
    public static string Restore(string code)
    {
        var unknown = new ArgumentException($"Unknown code {code}", nameof(code));
        if (code.Length == 0 || code.Length % CodeLength != 0) throw unknown;

        var fragments = code.Chunk(CodeLength)
            .Select(chunk => Fragments.Value.TryGetValue(new string(chunk), out var fragment) ? fragment : throw unknown)
            .ToArray();
        try {
            int position = 0;
            string? light = Lights.Contains(fragments[0]) ? fragments[position++] : null;
            var body = Layer(fragments, ref position);
            if (light is not null) body = $"{body}, {light}";
            return position == fragments.Length ? Single(body) : throw unknown;
        }
        catch (IndexOutOfRangeException) {
            throw unknown;
        }
    }

    private static string Layer(string[] fragments, ref int position)
    {
        var head = fragments[position];
        if (Effects.Contains(head)) {
            position++;
            return string.Format(head, Layer(fragments, ref position));
        }

        if (ObjectWays.Contains(head)) {
            var item = fragments[position + 1];
            position += 2;
            return string.Format(head, Layer(fragments, ref position), item);
        }

        int count = PairMixes.Contains(head) ? 2 : TripleMixes.Contains(head) ? 3 : 0;
        if (count == 0) return UnitText(fragments, ref position);

        position++;
        var units = new object[count];
        for (int i = 0; i < count; i++) units[i] = UnitText(fragments, ref position);
        return string.Format(head, units);
    }

    // [property] [color] base: the lists do not overlap, so the parts are told apart by the lists
    private static string UnitText(string[] fragments, ref int position)
    {
        var parts = new List<string>(3);
        if (SurfaceProperties.Contains(fragments[position])) parts.Add(fragments[position++]);
        if (SurfaceColors.Contains(fragments[position])) parts.Add(fragments[position++]);
        parts.Add(fragments[position++]);
        return string.Join(' ', parts);
    }

    private static readonly Lazy<Dictionary<string, string>> Fragments =
        new(() => Bases.Concat(Effects).Concat(PairMixes).Concat(TripleMixes).Concat(Objects).Concat(ObjectWays).Concat(Lights).Concat(SurfaceProperties).Concat(SurfaceColors).Distinct().ToDictionary(Code));

    // FNV-1a of the text: adding or moving list items keeps the codes of the others
    private static string Code(string fragment)
    {
        const string alphabet = "0123456789abcdefghjkmnpqrstvwxyz"; // one case: the code goes into file names
        uint hash = 2166136261;
        foreach (char c in fragment) {
            hash = unchecked((hash ^ c) * 16777619);
        }

        return string.Create(CodeLength, hash, (chars, value) => {
            for (int i = 0; i < chars.Length; i++) {
                chars[i] = alphabet[(int)(value >> (27 - 5 * i) & 31)];
            }
        });
    }
}

// the full builder with effects and several materials, to be brought back step by step
/*
using System.Text.RegularExpressions;

public static class StonePrompts
{
    // base names: a base listed in Variants may get a color or a pattern
    public static readonly string[] Stones =
    [
        "achroite", "actinolite", "adamite", "aegirine", "agate", "alabaster", "albite", "alexandrite", "amazonite",
        "amber", "amblygonite", "amethyst", "ametrine", "ammolite", "andalusite", "andesine", "anhydrite", "anyolite",
        "apatite", "apophyllite", "aquamarine", "aquaprase", "aragonite", "astrophyllite", "atacamite", "aventurine",
        "axinite", "azurite", "azurmalachite", "barite", "benitoite", "beryl", "binghamite", "bismuth", "bloodstone",
        "bowenite", "brazilianite", "brochantite", "bronzite", "bumblebee stone", "bustamite", "bytownite", "calcite",
        "carnelian", "cavansite", "celestine", "chalcedony", "chalcopyrite", "charoite", "chiastolite",
        "chrysanthemum stone", "chrysoberyl", "chrysocolla", "chrysoprase", "cinnabar", "citrine", "clinohumite",
        "copper ore", "cordierite", "covellite", "crocoite", "cuprite", "dalmatian stone", "danburite", "datolite",
        "diopside", "diamond", "dioptase", "dolomite", "dumortierite", "eilat stone", "emerald", "epidote",
        "erythrite", "eudialyte", "flint", "fluorite", "fordite", "fuchsite", "galena", "garnet", "gaspeite",
        "gem silica", "goethite", "grandidierite", "gypsum", "hackmanite", "hauyne", "hawk's eye", "heliodor",
        "hematite", "hemimorphite", "hessonite", "hiddenite", "howlite", "hypersthene", "indicolite", "iolite", "jade",
        "jadeite", "jasper", "jet", "kambaba stone", "kammererite", "kunzite", "kyanite", "labradorite",
        "lapis lazuli", "larimar", "larvikite", "lazulite", "lepidolite", "lumachella", "malachite", "maw-sit-sit",
        "merlinite", "moldavite", "mookaite", "moonstone", "morganite", "mother of pearl", "nebula stone", "nuummite",
        "obsidian", "onyx", "opal", "orpiment", "pallasite meteorite", "peanut wood", "peridot", "petoskey stone",
        "petrified wood", "pietersite", "prase", "prehnite", "pyrite", "pyromorphite", "realgar", "rhodochrosite",
        "rhodonite", "rock crystal", "rubellite", "ruby", "ruby in zoisite", "ruby in fuchsite", "sapphire",
        "sardonyx", "scolecite", "selenite", "seraphinite", "serpentine", "shattuckite", "shungite", "smithsonite",
        "soapstone", "sodalite", "sphalerite", "spinel", "staurolite", "stibnite", "stichtite", "stromatolite",
        "sugilite", "sunstone", "tanzanite", "thulite", "tiffany stone", "tiger iron", "tiger's eye", "topaz",
        "tourmaline", "travertine", "tsavorite", "turquoise", "ulexite", "unakite", "uvarovite", "variscite",
        "verdite", "vesuvianite", "vivianite", "wavellite", "willemite", "wulfenite", "zincite", "zircon", "zoisite",
        "granite", "porphyry", "diorite", "gabbro", "anorthosite", "syenite", "pegmatite", "basalt", "andesite",
        "rhyolite", "tuff", "ignimbrite", "pumice", "dunite", "kimberlite", "eclogite", "gneiss", "migmatite",
        "schist", "phyllite", "slate", "quartzite", "marble", "serpentinite", "ophicalcite", "hornfels", "skarn",
        "amphibolite", "charnockite", "sandstone", "siltstone", "shale", "mudstone", "limestone", "chalk", "chert",
        "banded iron formation", "conglomerate", "breccia", "coquina", "diatomite", "evaporite", "rock salt",
        "himalayan salt", "iron meteorite", "breccia pernice", "quartz",

        "magnetite", "chromite", "ilmenite", "cassiterite", "molybdenite", "wolframite", "scheelite", "marcasite",
        "arsenopyrite", "pyrrhotite", "chalcocite", "tetrahedrite", "proustite", "native gold", "native silver",
        "native copper", "native sulfur", "graphite", "vanadinite", "mimetite", "cerussite", "anglesite", "siderite",
        "magnesite", "witherite", "strontianite", "halite", "torbernite", "autunite", "annabergite", "scorodite",
        "olivenite", "brucite", "desert rose gypsum", "titanite", "phenakite", "euclase", "kornerupine", "painite",
        "taaffeite", "sillimanite", "wollastonite", "tremolite", "augite", "hornblende", "enstatite", "forsterite",
        "orthoclase", "microcline", "nepheline", "scapolite", "stilbite", "heulandite", "natrolite", "okenite",
        "pectolite", "chabazite", "neptunite", "peridotite", "komatiite", "lamprophyre", "phonolite", "trachyte",
        "dacite", "scoria", "pahoehoe lava", "carbonatite", "aplite", "monzonite", "tonalite", "norite", "blueschist",
        "greenschist", "mylonite", "granulite", "arkose", "greywacke", "turbidite", "dolostone", "tufa", "geyserite",
        "claystone", "ironstone", "phosphorite", "anthracite coal", "fulgurite", "tektite", "chondrite meteorite",
        "septarian nodule", "thunderegg", "amethyst geode",
    ];

    private static readonly Dictionary<string, (bool Colored, string[] Patterns)> Variants = new() {
        ["agate"] = (true, ["lace", "crazy lace", "dendritic", "enhydro", "fire", "iris", "lake superior", "moss", "plume", "turritella"]),
        ["jasper"] = (true, ["imperial", "leopard skin", "ocean", "orbicular", "picture", "poppy", "rainforest", "zebra"]),
        ["marble"] = (true, ["calacatta", "carrara", "statuario", "nero marquina", "emperador", "portoro", "arabescato", "landscape", "zebra"]),
        ["granite"] = (true, ["labradorite", "black galaxy", "baltic brown", "kashmir white"]),
        ["obsidian"] = (true, ["fire", "mahogany", "rainbow", "snowflake"]),
        ["quartzite"] = (true, ["patagonia", "taj mahal", "fusion", "van gogh"]),
        ["onyx"] = (true, ["mexican"]),
        ["quartz"] = (true, ["rose", "smoky", "rutilated", "tourmalinated"]),
        ["garnet"] = (true, ["demantoid"]),
        ["opal"] = (true, ["boulder", "fire"]),
        ["tourmaline"] = (true, ["watermelon", "paraiba"]),
        ["jade"] = (true, ["nephrite"]),
        ["sapphire"] = (true, []),
        ["spinel"] = (true, []),
        ["topaz"] = (true, ["imperial"]),
        ["fluorite"] = (true, ["blue john"]),
        ["calcite"] = (true, []),
        ["beryl"] = (true, []),
        ["sandstone"] = (true, ["cross-bedded"]),
        ["limestone"] = (false, ["crinoidal", "orthoceras", "fossiliferous", "oolitic"]),
        ["gneiss"] = (false, ["augen"]),
        ["schist"] = (false, ["mica", "garnet"]),
        ["basalt"] = (false, ["vesicular"]),
        ["breccia"] = (false, ["jasper", "impact"]),
        ["diopside"] = (false, ["chrome"]),
    };

    private static readonly string[] Colors =
    [
        "red", "crimson", "pink", "orange", "golden", "yellow", "olive", "green", "teal", "blue", "violet", "lavender",
        "brown", "black", "white", "grey",
    ];

    private static readonly string[] Inclusions =
    [
        "pyrite cubes", "quartz points", "garnet dodecahedrons", "tourmaline needles", "rutile needles",
        "kyanite blades", "staurolite crosses", "feldspar phenocrysts", "amethyst clusters", "calcite rhombs",
        "olivine grains", "galena cubes", "cinnabar crystals", "wulfenite plates", "azurite rosettes",
        "hornblende prisms", "small ruby crystals", "sapphire grains", "emerald prisms", "tiny diamonds",
        "aquamarine prisms", "tanzanite crystals", "topaz crystals", "citrine points", "peridot grains",
        "spinel octahedrons", "morganite crystals", "kunzite blades", "tsavorite crystals", "heliodor prisms",
        "iolite grains", "alexandrite crystals", "zircon crystals", "watermelon tourmaline slices",
        "chrome diopside grains", "rhodochrosite nodules", "chrysoberyl crystals", "rounded jasper pebbles",
        "angular turquoise nuggets", "small agate nodules", "smooth quartz pebbles", "basalt clasts", "amber droplets",
        "tiny opal nodules", "lapis lazuli nuggets", "malachite nodules", "carnelian pebbles", "jade pebbles",
        "moonstone cabochons", "tiger's eye pebbles", "rose quartz pebbles", "chrysoprase nuggets",
        "bloodstone pebbles", "larimar pebbles", "sugilite patches", "pearls", "coral fragments", "mica flakes",
        "muscovite flakes", "copper flakes", "gold leaf flecks", "biotite flakes", "lepidolite scales",
        "graphite flakes", "fuchsite spangles", "sunstone flakes", "platinum flecks",

        "magnetite octahedrons", "hematite rosettes", "molybdenite flakes", "marcasite sprays", "native gold specks",
        "native silver wires", "titanite wedges", "apatite prisms", "epidote needles", "actinolite needles",
        "sillimanite fibers", "goethite needles", "hematite flakes", "ilmenite plates", "chlorite rosettes",
        "barite blades", "selenite needles", "celestine crystals", "fluorite cubes", "apophyllite crystals",
        "stilbite bowties", "dioptase crystals", "vanadinite prisms", "crocoite needles", "benitoite crystals",
        "andalusite crosses", "leucite spheres", "olivine xenoliths", "shell fragments", "ooids",

        "glass beads",
        "clear glass spheres",
        "trapped gas bubbles",
        "hollow glass bubbles",
        "mercury droplets",
        "water-filled vesicles",
        "opal spherules",
        "resin globules",
    ];

    private static readonly string[] MicroInclusions =
    [
        "tiny sapphire crystals", "tiny ruby specks", "tiny emerald needles", "tiny diamond sparks",
        "tiny garnet grains", "tiny spinel octahedrons", "tiny topaz prisms", "tiny zircon grains",
        "tiny pyrite cubes", "tiny gold specks", "tiny platinum grains", "tiny rutile hairs",
        "tiny tourmaline needles", "tiny peridot grains", "tiny opal chips", "tiny glass beads",
        "tiny gas bubbles", "tiny mica glitter",
    ];

    private static readonly string[] MicroPlacements =
    [
        "{0} peppered with {1}", "{0} sprinkled with {1}", "{0} holding countless {1}",
    ];

    private static readonly string[] Placements =
    [
        "{0} studded with {1}", "{0} with scattered {1}", "{0} with embedded {1}", "{0} speckled with {1}",
    ];

    // Base is what the codes and the exclusion of repeats go by
    private readonly record struct Part(string Text, string Code);

    private readonly record struct Material(Part Part, string Base, bool Colored = false, bool Organic = false)
    {
        public string Name => Part.Text;
    }

    private const int CodeLength = 4;

    private const string MirrorLuster = "metallic mirror luster";

    private const string Modified = "{0} {1}";

    private static readonly string[] ExoticMaterials =
    [
        "damascus steel", "oxidized patinated copper", "peacock ore bornite", "crystallized titanium",
        "native dendritic silver", "forged bronze slag", "abalone shell", "mother of pearl nacre",
        "fossilized coral", "ammonite suture shell", "amber resin", "glacial ice",
        "frosted ice", "iridescent slag glass", "stained cathedral glass", "dichroic prism glass",
        "petrified palm wood", "tarnished pyrite",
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
        "crustose lichen", "map lichen", "rock lichen", "lichen crust",
        "velvet moss", "dense moss", "dried moss", "algae patina",
        "mycelium threads", "ammonite shell fossils", "crinoid stem fossils", "fossilized fern imprints",
        "fossilized coral cells", "ancient shell imprints", "petrified root traces",

        "trilobite fossils", "belemnite fossils", "brachiopod shells", "sea urchin fossils", "foraminifera tests",
        "fossil shark teeth", "fossil leaf imprints", "worm burrow traces",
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
        "bioluminescent resin slate", "tarnished astral bronze",
        "vitrified stardust basalt", "cracked ceramic mercury", "crystalline silk glass", "metallic coral enamel",
        "translucent ember amber", "prismatic oil-slick titanium",
    ];

    private static readonly string[] Forms =
    [
        "wavy layered surface of {0}, thin flaking",
        "fine flowing contour layers of {0}, peeling mineral crust",
        "smooth polished surface of {0}, soft glare",
        "translucent surface of {0}, glassy depth",
        "backlit translucent {0}, thin glowing mineral layers",
        "crack network surface of {0}",
        "weathered surface of {0}, uneven relief",
        "cleavage texture of {0}, stepped flat relief",
        "honed flat surface of {0}, fine speckled grain",
        "sparkling crystalline surface of {0}, micro-facets",
        "polished geometric veined {0}, angular crystalline zones",
        "wall-to-wall botryoidal {0}, concentric rounded rings",
        "radiating fibrous starburst surface of {0}, fine needle texture",
        "stepped hopper crystal terraces of {0}, geometric labyrinth relief",
        "polygonal columnar mosaic of {0}, tight hexagonal joints",
        "polished concentric banded {0}, crystalline core rings",
        "angular breccia fragments of {0} cemented in dark matrix",
        "fibrous chatoyant silk texture of {0}, shimmering parallel threads",
        "cut porous volcanic {0}, dark mineral pores",
        "oolitic cross-section of {0}, fused grains",
        "polished dendritic surface of {0}, dark branching patterns",
        "concentric stalactite cross-section of {0}, rhythmic mineral rings",
        "dense carpet of geode crystals of {0}",
        "tightly folded strata of {0}",
        "layered sedimentary strata of {0}, graded beds",
        "ripple-marked bedding plane of {0}",
        "mud-cracked surface of {0}, polygonal plates",
        "liesegang banded section of {0}",
        "graphic granite texture of {0}, angular intergrowths",
        "porphyritic texture of {0}, large phenocrysts",
        "septarian cross-section of {0}, radiating filled cracks",
        "orbicular texture of {0}, concentric spheres",
    ];

    private static readonly string[] ExoticForms =
    [
        "etched flowing wave pattern of {0}, fine metallic grain",
        "oxidized weathered relief of {0}, layered patina crust",
        "iridescent layered sheen of {0}, organic rippling shimmer",
        "translucent crystalline {0} with trapped micro-bubbles",
        "shattered faceted mosaic of {0}, sharp prismatic reflections",
        "cellular fossil cross-section of {0}, geometric chambers",
        "hammered forged surface of {0}, micro-relief",
        "swirling melted slag texture of {0}, glassy flowing ridges",
        "geometric inlaid surface of {0}, crisp stepped bands",
        "wet rain-slicked surface of {0}, glossy specular highlights",

        "bubbled cross-section of {0}, clear glass spheres",
        "foamed surface of {0}, clustered hollow bubbles",
        "resin-cast {0} with suspended glass beads",
        "pearl-studded nodular surface of {0}",
        "spherulitic surface of {0}, packed radial globes",
        "cratered surface of {0}, popped gas vesicles",
        "mosaic of rounded glass pebbles and {0}",
        "millefiori cross-section of {0}, tiny ringed discs",
        "cloisonne surface of {0}, thin metal cells",
        "woven metallic meshwork filled with {0}",
        "frost-feathered surface of {0}, fern ice patterns",
        "salt-bloom surface of {0}, crusted efflorescence",
        "sandblasted relief of {0}, carved flowing ridges",
        "faceted tessellation of {0}, mirrored triangles",
        "acid-etched widmanstatten lattice on {0}",
        "coral-like branching growth across {0}",
    ];

    private static readonly string[] LuminousForms =
    [
        "{0} under ultraviolet, neon veins glowing in dark rock",
        "{0} in dark rock, vivid UV-fluorescent pockets",
        "flat cracked volcanic surface of {0} with glowing molten embers inside fissures",
        "polished translucent {0} with bioluminescent filaments glowing inside",
        "ethereal glowing crystalline surface of {0}, internal neon caustics",
        "polished obsidian-like surface of {0} laced with luminous plasma veins",
        "flat dichroic glass surface of {0}, prismatic reflections",
        "flat honeycomb mineral surface of {0}, softly illuminated hexagonal cells",
        "polished translucent surface of {0} with frozen cosmic dust and starlight flecks",
        "flat dark stone surface of {0} crossed by glowing crystalline fracture lines",
    ];

    private static readonly string[] FantasyForms =
    [
        "{0} with liquid mercury veins",
        "{0} with ferrofluid swirls",
        "cracked {0} with kintsugi seams",
        "{0} with circuit-like metal traces",
        "glazed {0} with iridescent scales",
        "resin cast of {0} with cosmic nebula",
        "vitrified {0} with lightning veins",
        "rippled liquid chrome {0}",
        "cracked lacquer over {0}, metallic underlayers",
        "stained-glass {0}, leaded seams",
        "{0} threaded with glowing mycelium",
        "damascus plate of {0}, folded bands",
        "enameled {0}, voronoi plates",
        "{0} dusted with stardust veins",

        "{0} filled with floating glass bubbles",
        "{0} studded with liquid mercury beads",
        "soap-film iridescence over {0}",
        "{0} with suspended glass marbles",
        "fizzing {0} with rising bubble trails",
        "{0} with miniature galaxies inside orbs",
        "{0} grown over with crystal caviar",
        "molten {0} with bursting bubbles",
        "{0} with dew drops frozen inside",
        "{0} webbed with spun silver filigree",
        "{0} with dragon-egg nodules",
        "{0} folded like marbled paper",
        "{0} with clockwork gear fossils",
        "{0} rippled like struck water",
        "{0} shattered and held by liquid gold",
        "{0} blooming with metallic oxide flowers",
    ];

    private static readonly string[] Pairs =
    [
        "{0} with veins of {1}", "{0} banded with layers of {1}", "{0} blending into patches of {1}",
        "{0} with {1} filling the cracks", "{0} with translucent seams of {1}", "{0} and {1} in swirling bands",
        "{0} encrusted with tiny {1} crystals", "{0} fractured and healed with {1}",

        "{0} with lenses of {1}", "{0} with rounded {1} nodules", "{0} cut by {1} veinlets",
        "{0} interlayered with {1}", "{0} with a {1} reaction rim",
    ];

    // moss or fossils make no veins, crystals or nodules
    private static readonly string[] OrganicPairs = ["{0} with patches of {1}", "{0} dotted with {1}"];

    private static readonly string[] OrganicTrios = ["{0} with patches of {1} and {2}", "{0} dotted with {1} and {2}"];

    private static readonly string[] Trios =
    [
        "{0} with veins of {1} and flecks of {2}",
        "{0} banded with {1} and encrusted with {2}",
        "{0} blending into {1} with {2} filling the cracks",
        "{0}, {1} and {2} in swirling bands",
        "{0} fractured with seams of {1} and pockets of {2}",
        "{0} with bands of {1} and seams of {2}",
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
        "fine fracture lines", "rusty seams", "iron oxide staining", "healed cracks", "shallow chip scars",
        "clear and cloudy zones", "grainy speckled patches", "thin translucent layers", "iridescent flashes",
        "glassy internal fractures", "mottled patches", "pitted texture", "sharp color boundaries",
        "gold kintsugi-like metallic veins", "verdigris patina", "trapped air bubbles", "glowing hairline cracks",
        "color zoning", "quartz veinlets", "calcite veinlets", "oxidation halos",
    ];

    private static readonly string[] Lighting =
    [
        "raking side light",
        "strong backlighting",
        "iridescent oil-slick rainbow sheen",
        "wet glistening",
        MirrorLuster,
        "internal caustics and subsurface scattering",
        "frosted matte velvet finish",
    ];

    private static readonly string[] LuminousLighting =
    [
        "under ultraviolet blacklight",
        "soft internal bioluminescent glow",
        "intense fiery glow",
        "holographic prismatic caustics",
        "subsurface neon scattering",
    ];

    private static readonly Regex Metal = new(
        @"\b(gold|silver|copper|bronze|steel|iron|titanium|bismuth|platinum|mercury|chrome|metallic|pyrite|marcasite|" +
        @"chalcopyrite|bornite|arsenopyrite|pyrrhotite|galena|hematite|magnetite|molybdenite)\b", RegexOptions.Compiled);

    // one idea is said once in a prompt
    private static readonly Regex[] Themes = [.. new[] {
        "crack|fracture", "layer|band|strata|lamina|bedding", "glow", "bioluminescent", "fluorescen",
        "iridescen|rainbow|dichroic|holographic|opalescent|schiller", "crystal", "bubble|sphere|bead", "tiny", "wet|rain-slicked", "dark", "neon", "ultraviolet",
    }.Select(pattern => new Regex(pattern, RegexOptions.Compiled))];

    public const string Head = "flat texture, ";
    public const string Tail = ", full frame, sharp focus";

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

    // rebuilds the prompt from the fragment codes, which are in the order of assembly
    public static string Restore(string code)
    {
        int at = 0;
        var text = Read().Text;
        while (at < code.Length) {
            text += ", " + Read().Text;
        }

        return Head + text + Tail;

        Part Read()
        {
            if (at + CodeLength > code.Length || !Fragments.Value.TryGetValue(code.Substring(at, CodeLength), out var template))
                throw new ArgumentException($"Unknown fragment at position {at} of {code}", nameof(code));

            at += CodeLength;
            var parts = new Part[Regex.Count(template, @"\{\d\}")];
            for (int i = 0; i < parts.Length; i++) {
                parts[i] = Read();
            }

            return Make(template, parts);
        }
    }

    private static readonly Lazy<Dictionary<string, string>> Fragments = new(() => new[] {
            Stones, Colors, [.. Variants.Values.SelectMany(variant => variant.Patterns)], Inclusions, Placements, MicroInclusions, MicroPlacements,
            ExoticMaterials, LuminousMaterials, FantasyMaterials, OrganicAccents, LuminousOrganics,
            Forms, ExoticForms, LuminousForms, FantasyForms, Pairs, Trios, OrganicPairs, OrganicTrios,
            Palettes, LuminousPalettes, Features, Lighting, LuminousLighting, [Modified],
        }
        .SelectMany(list => list)
        .Distinct()
        .ToDictionary(Code));

    // FNV-1a of the text: adding or moving list items keeps the codes of the others
    private static string Code(string fragment)
    {
        const string alphabet = "0123456789abcdefghjkmnpqrstvwxyz"; // one case: the code goes into file names
        uint hash = 2166136261;
        foreach (char c in fragment) {
            hash = unchecked((hash ^ c) * 16777619);
        }

        return string.Create(CodeLength, hash, (chars, value) => {
            for (int i = 0; i < chars.Length; i++) {
                chars[i] = alphabet[(int)(value >> (27 - 5 * i) & 31)];
            }
        });
    }

    private static Part Make(string template, params Part[] parts) => new(
        string.Format(template, [.. parts.Select(part => part.Text)]),
        Code(template) + string.Concat(parts.Select(part => part.Code)));

    private static Part Append(Part prompt, string fragment) =>
        new($"{prompt.Text}, {fragment}", prompt.Code + Code(fragment));

    private static string RandomClassic(Random random, out string stone, out string code)
    {
        var subject = CombineMaterials(random, PickStone(random), pairChance: 0.35, trioChance: 0.15,
            out stone, out bool isTrio, out bool colored);
        bool included = !isTrio && AppendInclusion(random, ref subject, chance: 0.5);

        var prompt = Make(Pick(random, Forms, subject.Text), subject);

        // a palette would argue with the color of a stone
        if (!colored && random.NextDouble() < 0.45) {
            prompt = Append(prompt, Pick(random, Palettes, prompt.Text));
        }

        if (!included) prompt = Append(prompt, Pick(random, Features, prompt.Text));

        if (random.NextDouble() < 0.5) {
            prompt = Append(prompt, PickLighting(random, prompt.Text, stone));
        }

        code = prompt.Code;
        return Head + prompt.Text + Tail;
    }

    private static string RandomExotic(Random random, out string stone, out string code)
    {
        var primary = ExoticMaterials[random.Next(ExoticMaterials.Length)];
        var subject = CombineMaterials(random, new(Make(primary), primary), pairChance: 0.30, trioChance: 0.12,
            out stone, out bool isTrio, out bool colored);
        bool included = !isTrio && AppendInclusion(random, ref subject, chance: 0.35);

        var prompt = Make(Pick(random, ExoticForms, subject.Text), subject);

        if (!colored && random.NextDouble() < 0.4) {
            prompt = Append(prompt, Pick(random, Palettes, prompt.Text));
        }

        if (!included) prompt = Append(prompt, Pick(random, Features, prompt.Text));

        if (random.NextDouble() < 0.6) {
            prompt = Append(prompt, PickLighting(random, prompt.Text, stone));
        }

        code = prompt.Code;
        return Head + prompt.Text + Tail;
    }

    private static string RandomLuminous(Random random, out string stone, out string code)
    {
        var primary = LuminousMaterials[random.Next(LuminousMaterials.Length)];
        var subject = CombineMaterials(random, new(Make(primary), primary), pairChance: 0.30, trioChance: 0.15,
            out stone, out bool isTrio, out bool colored, luminous: true);
        bool included = !isTrio && AppendInclusion(random, ref subject, chance: 0.25);

        var prompt = Make(Pick(random, LuminousForms, subject.Text), subject);

        if (!colored && random.NextDouble() < 0.6) {
            prompt = Append(prompt, Pick(random, LuminousPalettes, prompt.Text));
        }

        if (!included) prompt = Append(prompt, Pick(random, Features, prompt.Text));

        if (random.NextDouble() < 0.7) {
            prompt = Append(prompt, Pick(random, LuminousLighting, prompt.Text));
        }

        code = prompt.Code;
        return Head + prompt.Text + Tail;
    }

    private static string RandomFantasy(Random random, out string stone, out string code)
    {
        var primary = FantasyMaterials[random.Next(FantasyMaterials.Length)];
        var subject = CombineMaterials(random, new(Make(primary), primary), pairChance: 0.30, trioChance: 0.10,
            out stone, out bool isTrio, out bool colored, luminous: true);
        bool included = !isTrio && AppendInclusion(random, ref subject, chance: 0.25);

        var prompt = Make(Pick(random, FantasyForms, subject.Text), subject);

        double paletteRoll = colored ? 1 : random.NextDouble();
        if (paletteRoll < 0.45) {
            prompt = Append(prompt, Pick(random, LuminousPalettes, prompt.Text));
        }
        else if (paletteRoll < 0.70) {
            prompt = Append(prompt, Pick(random, Palettes, prompt.Text));
        }

        if (!included) prompt = Append(prompt, Pick(random, Features, prompt.Text));

        double lightRoll = random.NextDouble();
        if (lightRoll < 0.35) {
            prompt = Append(prompt, Pick(random, LuminousLighting, prompt.Text));
        }
        else if (lightRoll < 0.60) {
            prompt = Append(prompt, PickLighting(random, prompt.Text, stone));
        }

        code = prompt.Code;
        return Head + prompt.Text + Tail;
    }

    private static Part CombineMaterials(Random random, Material primary, double pairChance, double trioChance,
        out string stone, out bool isTrio, out bool colored, bool luminous = false)
    {
        stone = primary.Name;
        colored = primary.Colored;
        isTrio = false;
        double roll = random.NextDouble();

        if (roll < trioChance) {
            isTrio = true;
            var second = PickSecondary(random, luminous, primary.Base);
            var third = PickSecondary(random, luminous, primary.Base, second.Base);
            stone = $"{primary.Name} + {second.Name} + {third.Name}";
            colored |= second.Colored || third.Colored;
            var trios = second.Organic || third.Organic ? OrganicTrios : Trios;
            return Make(Pick(random, trios, stone), primary.Part, second.Part, third.Part);
        }

        if (roll < trioChance + pairChance) {
            var second = PickSecondary(random, luminous, primary.Base);
            stone = $"{primary.Name} + {second.Name}";
            colored |= second.Colored;
            return Make(Pick(random, second.Organic ? OrganicPairs : Pairs, stone), primary.Part, second.Part);
        }

        return primary.Part;
    }

    // a base with variants is taken as is, with a color or with a pattern, each kind equally often
    private static Material PickStone(Random random)
    {
        string name = Stones[random.Next(Stones.Length)];
        if (!Variants.TryGetValue(name, out var variant)) {
            return new(Make(name), name);
        }

        int colorKinds = variant.Colored ? 1 : 0;
        int kind = random.Next(1 + colorKinds + (variant.Patterns.Length > 0 ? 1 : 0));
        if (kind == 0) {
            return new(Make(name), name);
        }

        return kind <= colorKinds
            ? new(Make(Modified, Make(Colors[random.Next(Colors.Length)]), Make(name)), name, Colored: true)
            : new(Make(Modified, Make(variant.Patterns[random.Next(variant.Patterns.Length)]), Make(name)), name);
    }

    private static Material PickSecondary(Random random, bool luminous, string exclude1, string? exclude2 = null)
    {
        Material pick;
        do {
            double roll = random.NextDouble();
            if (luminous && roll < 0.15) {
                var organic = LuminousOrganics[random.Next(LuminousOrganics.Length)];
                pick = new(Make(organic), organic, Organic: true);
            }
            else if (roll < 0.25) {
                var organic = OrganicAccents[random.Next(OrganicAccents.Length)];
                pick = new(Make(organic), organic, Organic: true);
            }
            else {
                pick = PickStone(random);
            }
        }
        while (pick.Base.Equals(exclude1) || pick.Base.Equals(exclude2));
        return pick;
    }

    // goes right after the material, where the tokenizer never cuts it off
    private static bool AppendInclusion(Random random, ref Part subject, double chance)
    {
        if (random.NextDouble() >= chance) {
            return false;
        }

        bool micro = random.NextDouble() < 0.4;
        var inclusion = Make(Pick(random, micro ? MicroInclusions : Inclusions, subject.Text));
        var placements = micro ? MicroPlacements : Placements;
        subject = Make(placements[random.Next(placements.Length)], subject, inclusion);
        return true;
    }

    private static string PickLighting(Random random, string said, string stone) =>
        Pick(random, Metal.IsMatch(stone) ? Lighting : [.. Lighting.Where(light => light != MirrorLuster)], said);

    // falls back to any item when all of them would repeat something
    private static string Pick(Random random, string[] items, string said)
    {
        var themes = Themes.Where(theme => theme.IsMatch(said)).ToArray();
        var fresh = items.Where(item => !said.Contains(item) && !themes.Any(theme => theme.IsMatch(item))).ToArray();
        var pool = fresh.Length > 0 ? fresh : items;
        return pool[random.Next(pool.Length)];
    }
}
*/
