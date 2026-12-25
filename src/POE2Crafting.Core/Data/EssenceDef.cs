using System.Text.Json.Serialization;

namespace POE2Crafting.Core.Data;

/// <summary>An essence, alloy or (synthetic) liquid emotion. Loaded from data/essences.json and data/alloys.json.</summary>
public sealed class EssenceDef
{
    public string Name { get; init; } = "";
    public string? Slug { get; init; }
    /// <summary>Lesser, Normal, Greater, Perfect, Corrupted, Alloy or Liquid (<see cref="EssenceTiers"/>).</summary>
    public string? Tier { get; init; }
    public bool RemovesRandomModifier { get; init; }
    /// <summary>The guaranteed modifier is a Fractured Crafted one (Essence of the Breach: "a new guaranteed Fractured Crafted modifier").</summary>
    public bool AddsFracturedMod { get; init; }
    public List<string> RarityIn { get; init; } = new();
    public List<string> Description { get; init; } = new();
    /// <summary>
    /// What the item text promises per item class ("Belt, Boots, Gloves or Helmet: +(80-89) to maximum Mana"). This decides which modifier an
    /// essence grants where: two essences can share one modifier (the Greater essence's line for gloves is the normal essence's line for helmets),
    /// so the modifier's own name does not tell. Empty for liquid emotions, which are resolved by name.
    /// </summary>
    public List<EssenceGrant> GuaranteedByClass { get; init; } = new();
    /// <summary>Liquid emotions come from currencies.json and keep its stack size.</summary>
    [JsonIgnore] public string? StackSize { get; init; }

    /// <summary>Perfect, Corrupted, Alloy and Liquid variants remove a mod and add a "Crafted" modifier; Lesser/Normal/Greater add a regular explicit mod.</summary>
    [JsonIgnore] public bool AddsCraftedMod => Tier is EssenceTiers.Perfect or EssenceTiers.Corrupted or EssenceTiers.Alloy or EssenceTiers.Liquid;

    /// <summary>Crystallisation omens apply to Alloys, Perfect and Corrupted essences ("your next Alloy, Perfect or Corrupted Essence").</summary>
    [JsonIgnore] public bool AcceptsCrystallisation => Tier is EssenceTiers.Perfect or EssenceTiers.Corrupted or EssenceTiers.Alloy;

    public override string ToString() => Name;
}

/// <summary>One line of an essence's item text: the item classes or groups it names and the modifier text they get.</summary>
public sealed class EssenceGrant
{
    public List<string> Targets { get; init; } = new();
    public string Text { get; init; } = "";
}

public static class EssenceTiers
{
    public const string Perfect = "Perfect", Corrupted = "Corrupted", Alloy = "Alloy";
    /// <summary>The essence-like Liquid Emotions used on jewels (built from currencies.json, see GameData).</summary>
    public const string Liquid = "Liquid";
}
