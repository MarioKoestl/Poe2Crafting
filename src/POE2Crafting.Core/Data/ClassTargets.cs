namespace POE2Crafting.Core.Data;

/// <summary>
/// Item class groups used by currency targets (currencies.json Target/QualityTarget) and engine rules. The only place that knows which
/// classes a group contains: everything else refers to the group by its key.
/// </summary>
public static class ClassTargets
{
    public const string WeaponOrQuiver = "weapon_or_quiver", MartialWeapon = "martial_weapon", CasterWeapon = "caster_weapon";
    public const string Armour = "armour", Jewellery = "jewellery", RingOrAmulet = "ring_or_amulet", Jewel = "jewel", Flask = "flask";
    /// <summary>Artificer's Orb: "Martial Weapon, wand, staff or Armour".</summary>
    public const string Socketable = "socketable";
    /// <summary>Vaal Orb outcome groups: extra socket vs. extra quality.</summary>
    public const string MartialWeaponOrArmour = "martial_weapon_or_armour", WandOrStaff = "wand_or_staff";
    public const string Equipment = "equipment", EquipmentOrJewel = "equipment_or_jewel";
    /// <summary>Forgemark and Bloodvial targets (Conquerors of Wraeclast currencies).</summary>
    public const string Weapon = "weapon", ArmourOrBelt = "armour_or_belt", AmuletOrBelt = "amulet_or_belt";
    /// <summary>Liquid Emotions can only instill notables on this class.</summary>
    public const string InstillClass = "Amulet";

    private sealed record Group(string DisplayName, Func<ItemClassDef, bool> Matches);

    private static readonly Dictionary<string, Group> Groups = new()
    {
        [WeaponOrQuiver] = new("Weapons or Quivers", c => c.Group.EndsWith("Weapon", StringComparison.Ordinal) || c.Name == "Quiver"),
        [MartialWeapon] = new("Martial Weapons", c => c.Group == "Martial Weapon"),
        [CasterWeapon] = new("Wands, Staves or Sceptres", c => c.Group == "Caster Weapon"),
        [Armour] = new("Armour", c => c.Group == "Armour" || c.Name == "Focus"),
        [Jewellery] = new("Amulets, Rings or Belts", c => c.Group == "Jewellery"),
        [RingOrAmulet] = new("Rings or Amulets", c => c.Name is "Ring" or "Amulet"),
        [Jewel] = new("Jewels", c => c.Group == "Jewel"),
        [Flask] = new("Flasks", c => c.Name.EndsWith("Flask", StringComparison.Ordinal)),
        [Socketable] = new("Martial Weapons, Wands, Staves or Armour", c => c.Group is "Martial Weapon" or "Armour" || c.Name is "Wand" or "Staff" or "Focus"),
        [MartialWeaponOrArmour] = new("Martial Weapons or Armour", c => c.Group is "Martial Weapon" or "Armour" || c.Name == "Focus"),
        [WandOrStaff] = new("Wands or Staves", c => c.Name is "Wand" or "Staff"),
        [Equipment] = new("Equipment", c => c.Group is not ("Flask" or "Jewel")),
        [EquipmentOrJewel] = new("Equipment or Jewels", c => c.Group != "Flask"),
        [Weapon] = new("Weapons", c => c.Group.EndsWith("Weapon", StringComparison.Ordinal)),
        [ArmourOrBelt] = new("Armour or Belts", c => c.Group == "Armour" || c.Name is "Focus" or "Belt"),
        [AmuletOrBelt] = new("Amulets or Belts", c => c.Name is "Amulet" or "Belt"),
    };

    /// <summary>Whether the class belongs to the group; no target = any class, an unknown class or group = no.</summary>
    public static bool Contains(string? target, ItemClassDef? itemClass) =>
        target == null || itemClass != null && Groups.TryGetValue(target, out var group) && group.Matches(itemClass);

    /// <summary>
    /// The class names and groups as the item texts of essences and alloys write them ("Jewellery or Belt", "Martial Weapon"). They differ from the
    /// currency groups above: "Jewellery" there means rings and amulets, belts are always named separately. One and two handed melee weapons are
    /// one entry each way, because which of the two lines a class gets is decided by its modifier pages (a Talisman takes the two handed line).
    /// </summary>
    private static readonly Dictionary<string, Func<ItemClassDef, bool>> TextNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Equipment"] = Groups[Equipment].Matches,
        ["Armour"] = Groups[Armour].Matches,
        ["Shield"] = c => c.Name is "Tower Shield" or "Targe" or "Crest Shield" or "Buckler",
        ["Jewellery"] = Groups[RingOrAmulet].Matches,
        ["Weapons"] = Groups[Weapon].Matches,
        ["Martial Weapon"] = Groups[MartialWeapon].Matches,
        ["Caster Weapon"] = Groups[CasterWeapon].Matches,
        ["Melee Weapon"] = IsMelee,
        ["One Handed Melee Weapon"] = IsMelee,
        ["Two Handed Melee Weapon"] = IsMelee,
        ["Ranged Weapon"] = IsRanged,
        ["Mace"] = c => c.Name is "One Hand Mace" or "Two Hand Mace",
    };

    private static bool IsRanged(ItemClassDef c) => c.Name is "Bow" or "Crossbow";
    private static bool IsMelee(ItemClassDef c) => Groups[MartialWeapon].Matches(c) && !IsRanged(c) && c.Name != "Trap";

    /// <summary>Whether an item text's class word ("Ring", "Jewellery", "Martial Weapon") covers the class; an unknown word covers nothing.</summary>
    public static bool TextNameCovers(string name, ItemClassDef itemClass) =>
        TextNames.TryGetValue(name.Trim(), out var matches) ? matches(itemClass) : string.Equals(name.Trim(), itemClass.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Human readable name of a group.</summary>
    public static string DisplayName(string? target) => target != null && Groups.TryGetValue(target, out var g) ? g.DisplayName : "any item";
}
