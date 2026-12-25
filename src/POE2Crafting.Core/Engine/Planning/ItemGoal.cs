using POE2Crafting.Core.Data;
using POE2Crafting.Core.Items;

namespace POE2Crafting.Core.Engine.Planning;

/// <summary>
/// The difference between an item and a target: which affixes stay (matching a target mod), which have to go
/// (unwanted, or a too-low tier of a target family), which target mods are missing, which kept mods miss their value targets,
/// how far the rarity is from the target rarity, and the deterministic finishing work (quality, sockets, augments, instill).
/// </summary>
public sealed class ItemGoal
{
    public List<(int Index, ItemMod Mod, TargetMod Target)> Kept { get; } = new();
    public List<(int Index, ItemMod Mod)> ToRemove { get; } = new();
    public List<TargetMod> Missing { get; } = new();
    public List<(int Index, ItemMod Mod, TargetMod Target)> ValuesUnmet { get; } = new();
    public int RarityGap { get; private set; }
    /// <summary>The item is already above the target rarity (rarity cannot be lowered).</summary>
    public bool RarityImpossible { get; private set; }
    public bool QualityUnmet { get; private set; }
    /// <summary>The quality target is above the item's maximum quality: a "+% to Maximum Quality" modifier has to come (and go) first.</summary>
    public bool MaximumQualityMissing { get; private set; }
    /// <summary>Augment sockets that still have to be added for the wanted augments.</summary>
    public int SocketsMissing { get; private set; }
    public List<AugmentTarget> AugmentsMissing { get; } = new();
    public bool InstillMissing { get; private set; }
    /// <summary>A kept mod the target wants fractured is not fractured yet (and the item has no other fractured modifier).</summary>
    public (int Index, ItemMod Mod, TargetMod Target)? FractureMissing { get; private set; }
    /// <summary>The target wants a fractured mod, but another modifier is fractured (only one per item, fractures can't be undone).</summary>
    public bool FractureImpossible { get; private set; }

    private readonly HashSet<int> _keptIndices = new();
    private readonly HashSet<int> _removeIndices = new();

    /// <summary>Everything about prefixes and suffixes is done (only values, quality and finishing work may be left).</summary>
    public bool AffixesDone => Missing.Count == 0 && ToRemove.Count == 0 && RarityGap == 0 && FractureMissing == null;

    /// <summary>States the target can never be reached from: rarity above the target, or the wrong modifier fractured.</summary>
    public bool Impossible => RarityImpossible || FractureImpossible;

    /// <summary>
    /// Remaining work: removals + additions + rarity steps + one value reroll if any value target is unmet + finishing steps; a quality target above
    /// the maximum quality adds the "+% to Maximum Quality" modifier and its removal, so adding that modifier counts as progress.
    /// </summary>
    public int Distance => ToRemove.Count + Missing.Count + RarityGap + (ValuesUnmet.Count > 0 ? 1 : 0) + (FractureMissing != null ? 1 : 0)
                           + (QualityUnmet ? 1 : 0) + (MaximumQualityMissing ? 2 : 0) + SocketsMissing + AugmentsMissing.Count + (InstillMissing ? 1 : 0);
    public bool Reached => Distance == 0;

    public bool IsKept(int index) => _keptIndices.Contains(index);
    public bool IsToRemove(int index) => _removeIndices.Contains(index);

    /// <summary>The mod occupies the family of a missing target, so the target cannot roll until it is removed.</summary>
    public bool Blocks(ItemMod mod) => Missing.Any(t => t.Family == mod.Def?.Family);

    /// <summary>Whether the item's quality meets the target (amount and, for catalysts, type).</summary>
    public static bool QualityMet(Item item, TargetItemSpec target) =>
        item.Quality >= (target.MinQuality ?? 0) && (target.QualityType == null || item.QualityType == target.QualityType && item.Quality > 0);

    /// <param name="defaultMaxQuality">Maximum quality of bases without their own (config defaultMaxQuality).</param>
    public static ItemGoal Compare(Item item, TargetItemSpec target, int defaultMaxQuality)
    {
        var goal = new ItemGoal();
        // targets that want a fractured mod first, so an already fractured modifier is matched to them
        var open = target.TargetMods.Where(t => t.ResolvedMod != null || t.Unrevealed).OrderByDescending(t => t.Fractured).ToList();
        for (int i = 0; i < item.Mods.Count; i++)
        {
            var mod = item.Mods[i];
            if (!mod.IsAffix) continue;
            var match = open.FirstOrDefault(t => t.Matches(mod));
            // a fractured "+% to Maximum Quality" (Essence of the Breach) is the means of a quality or value target: it can't go, and it only adds quality
            if (match == null && mod.Fractured && mod.Def?.Family == ModFamilies.MaximumQuality) continue;
            if (match == null)
            {
                goal.ToRemove.Add((i, mod));
                goal._removeIndices.Add(i);
                continue;
            }
            open.Remove(match);
            goal.Kept.Add((i, mod, match));
            goal._keptIndices.Add(i);
            if (!match.ValuesSatisfiedBy(item, mod)) goal.ValuesUnmet.Add((i, mod, match));
        }
        goal.Missing.AddRange(open);
        if (goal.Kept.FirstOrDefault(k => k.Target.Fractured) is { Mod: not null } wantsFracture && !wantsFracture.Mod.Fractured)
        {
            if (item.Affixes.Any(m => m.Fractured)) goal.FractureImpossible = true;
            else goal.FractureMissing = wantsFracture;
        }
        else if (target.TargetMods.Any(t => t.Fractured) && goal.Kept.All(k => !k.Target.Fractured) && item.Affixes.Any(m => m.Fractured))
            goal.FractureImpossible = true; // the wanted mod is still missing, but the one fracture is already used
        goal.RarityImpossible = item.Rarity > target.TargetRarity;
        goal.RarityGap = Math.Max(0, (int)target.TargetRarity - (int)item.Rarity);
        goal.QualityUnmet = !QualityMet(item, target);
        goal.MaximumQualityMissing = goal.QualityUnmet && target.MinQuality > item.MaxQuality(defaultMaxQuality);

        var socketed = item.Runes.ToList();
        foreach (var augment in target.Augments)
            if (!socketed.Remove(augment.EffectText ?? augment.Name)) goal.AugmentsMissing.Add(augment);
        goal.SocketsMissing = Math.Max(0, target.Augments.Count - item.Sockets);
        goal.InstillMissing = target.InstillNotable != null && item.InstilledNotableName != target.InstillNotable;
        return goal;
    }
}
