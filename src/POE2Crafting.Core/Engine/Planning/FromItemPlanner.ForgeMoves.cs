using POE2Crafting.Core.Data;
using POE2Crafting.Core.Items;

namespace POE2Crafting.Core.Engine.Planning;

/// <summary>
/// Moves with Forgemarks: an Upgrading Forgemark on a modifier whose next tier is wanted, then the Reforging Bench. Random marks (Forgemark,
/// Bloodmark) are not planned — their fractured result can neither be chosen nor taken back.
/// </summary>
internal sealed partial class FromItemPlanner
{
    /// <summary>
    /// An Upgrading Forgemark on a modifier whose next tier is a target: the modifier the target wants fractured, or an unwanted lower tier of a
    /// missing target. The bench result is certain; the fracture comes with it.
    /// </summary>
    private IEnumerable<Move> UpgradeMoves(Item item, ItemGoal goal)
    {
        foreach (var (action, preview) in Actions(item, CurrencyOps.Forgemark, Tools.Basic, c => c.Mark == ForgeMarks.Upgrading))
            foreach (var candidate in preview.Removals)
            {
                if (candidate.Mod.Def is not { } def || _engine.UpgradedTier(item, def) is not { } upgraded) continue;
                bool useful = goal.FractureMissing is { } wanted && wanted.Index == candidate.Index && wanted.Target.Matches(upgraded)
                              || goal.IsToRemove(candidate.Index) && goal.Missing.Any(t => t.Matches(upgraded));
                if (!useful || Simulate(item, action, new ManualChoice { RemoveIndices = { candidate.Index } }) is not { } marked) continue;
                yield return new Move(action, 1, 0, marked, $"marks {candidate.Mod.DisplayText()} to become {TargetName(goal, upgraded)}",
                    Note: "The Reforging Bench raises the marked modifier one tier and fractures it.");
            }
    }

    /// <summary>
    /// A marked item goes to the Reforging Bench next. The plan only places Upgrading Forgemarks, so every result is the next tier (minimum values).
    /// </summary>
    private IEnumerable<Move> ReforgeMoves(Item item)
    {
        if (item.Mods.Any(m => m.Mark is not (null or ForgeMarks.Upgrading))) yield break;
        foreach (var (action, preview) in Actions(item, CurrencyOps.Reforge, Tools.Basic))
        {
            var choice = new ManualChoice();
            for (var next = preview.Additions; next.Count == 1; next = _engine.NextAdditions(item, action, choice.AddModIds))
            {
                choice.AddModIds.Add(next[0].Mod.Id);
                choice.Values.Add(WorstValues(next[0].Mod));
            }
            if (choice.AddModIds.Count != preview.AddCount || Simulate(item, action, choice) is not { } reforged) continue;
            yield return new Move(action, 1, 0, reforged, "upgrades the marked modifier one tier and fractures it");
        }
    }
}
