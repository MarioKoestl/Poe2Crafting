using POE2Crafting.Core.Data;
using POE2Crafting.Core.Items;

namespace POE2Crafting.Core.Engine.Operations;

/// <summary>
/// Conquerors of Wraeclast marks (Crimson Iron, Scarlet Hide, Vermilion Gold, Raw Bloodstone and their Greater/Perfect/Upgrading versions, the Bloodvials):
/// mark a modifier of the player's choice on a magic or rare item. Forgemarks and Bloodmarks take its place, an Upgrading Forgemark stays on it; nothing else
/// happens until the Reforging Bench (<see cref="ReforgeOperation"/>) turns the marks into Fractured modifiers.
/// Several Forgemarks fit on one item, a Bloodmark only on a suffix and only one per item; a fractured modifier closes the item to reforging.
/// Item level caps are currency data (maxItemLevel, checked by CraftingEngine.Check): Forgemark 64, Upgrading Forgemark 35, the others none.
/// </summary>
internal sealed class ForgemarkOperation : CraftOperation
{
    public ForgemarkOperation(CraftingEngine engine) : base(engine, CurrencyOps.Forgemark) { }

    /// <summary>The modifiers the currency can mark.</summary>
    private List<RemovalCandidate> Targets(Item item, CurrencyDef currency) => RemovalCandidate.UniformOf(item, m =>
        m.IsAffix && m.Mark == null && !m.Unrevealed
        && (currency.Mark != ForgeMarks.Bloodmark || m.Affix == AffixType.Suffix)
        && (currency.Mark != ForgeMarks.Upgrading || m.Def != null && Engine.UpgradedTier(item, m.Def) != null));

    public override Applicability? Check(CraftContext ctx)
    {
        var (item, currency) = (ctx.Item, ctx.Currency);
        if (currency.Mark == null) return Applicability.No("Mark type missing in the data.");
        if (item.Affixes.Any(m => m.Fractured)) return Applicability.No("The item has a fractured modifier and can no longer be reforged.");
        if (currency.Mark == ForgeMarks.Bloodmark)
        {
            if (item.Mods.Any(m => m.Mark == ForgeMarks.Bloodmark)) return Applicability.No("The item already has a Bloodmark (one per item).");
            if (Engine.BloodlinePool(item, currency.MarkPool).Count == 0) return Applicability.No($"No {currency.Name} modifier can roll on this item.");
        }
        if (Targets(item, currency).Count == 0)
            return Applicability.No(currency.Mark switch
            {
                ForgeMarks.Bloodmark => "No suffix modifier can be marked.",
                ForgeMarks.Upgrading => "No modifier has a higher tier the item level allows.",
                _ => "No modifier can be marked.",
            });
        AddMinimumLevelNotes(Assumptions, new[] { currency.Mark }, ctx.Notes);
        return null;
    }

    /// <summary>
    /// Notes for marks that the bench resolves with a minimum modifier level (Greater 35, seen in game; Perfect 50, an assumption flagged by the
    /// config note). Shared with <see cref="ReforgeOperation"/>.
    /// </summary>
    internal static void AddMinimumLevelNotes(SimAssumptions assumptions, IEnumerable<string> marks, List<string> notes)
    {
        var distinct = marks.Distinct().ToList();
        foreach (var mark in distinct)
            if (assumptions.ForgemarkMinModLevel(mark) is > 0 and var level)
                notes.Add($"Minimum Modifier Level {level}: a {ForgeMarks.DisplayName(mark)} becomes a modifier tier with level {level} or higher.");
        if (distinct.Contains(ForgeMarks.Perfect) && assumptions.ForgemarkMinModLevelNote is { } note) notes.Add(note);
    }

    public override StepPreview Preview(CraftContext ctx, int? forcedRemovalIndex)
    {
        var mark = ctx.Currency.Mark!;
        return new StepPreview
        {
            Removals = Targets(ctx.Item, ctx.Currency),
            RemovalLabel = ForgeMarks.ReplacesModifier(mark) ? $"Modifier to replace with a {ForgeMarks.DisplayName(mark)}" : "Modifier to upgrade",
            Notes =
            {
                ForgeMarks.ReplacesModifier(mark)
                    ? $"The {ForgeMarks.DisplayName(mark)} takes the chosen modifier's place; the Reforging Bench turns it into a new fractured {(mark == ForgeMarks.Bloodmark ? "Bloodline suffix" : "modifier of the same type")}."
                    : "The Reforging Bench raises the chosen modifier by one tier and fractures it.",
            },
        };
    }

    public override void Execute(ExecuteContext ctx)
    {
        var chosen = CraftingEngine.ChosenRemovals(ctx).FirstOrDefault();
        var pick = CraftingEngine.Pick(ctx.Rng, Targets(ctx.Result, ctx.Currency), c => c.Probability, chosen != null ? c => ReferenceEquals(c.Mod, chosen) : null,
            "The chosen modifier cannot be marked.");
        var before = pick.Mod.DisplayText();
        pick.Mod.MarkForReforge(ctx.Currency.Mark!, ctx.Currency.MarkPool, ctx.Currency.Name);
        ctx.Details.Add($"{ForgeMarks.DisplayName(ctx.Currency.Mark!)} on {pick.Mod.Affix.Lower()}: {before}");
    }
}
