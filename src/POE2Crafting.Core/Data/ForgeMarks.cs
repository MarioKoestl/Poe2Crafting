namespace POE2Crafting.Core.Data;

/// <summary>
/// Forgemarks and Bloodmarks (Conquerors of Wraeclast): a currency marks a modifier of the player's choice (<see cref="CurrencyDef.Mark"/>),
/// the Reforging Bench later turns every mark on the item into a new Fractured modifier. All ids the rules refer to live here.
/// </summary>
public static class ForgeMarks
{
    public const string Forgemark = "forgemark", Greater = "greater_forgemark", Perfect = "perfect_forgemark";
    /// <summary>Stays on its modifier and raises it by one tier at the bench.</summary>
    public const string Upgrading = "upgrading_forgemark";
    /// <summary>Takes the place of a suffix; the bench replaces it with a modifier of the Bloodvial's bloodline pool (one per item).</summary>
    public const string Bloodmark = "bloodmark";

    /// <summary>Mod id of the placeholder a replacing mark leaves in the slot of the modifier it took.</summary>
    public const string PlaceholderId = "forgemark";

    /// <summary>Whether the mark takes the place of its modifier ("in place of a modifier of your choice"), i.e. all but the Upgrading Forgemark.</summary>
    public static bool ReplacesModifier(string mark) => mark != Upgrading;

    public static string DisplayName(string mark) => mark switch
    {
        Forgemark => "Forgemark",
        Greater => "Greater Forgemark",
        Perfect => "Perfect Forgemark",
        Upgrading => "Upgrading Forgemark",
        Bloodmark => "Bloodmark",
        _ => mark,
    };
}
