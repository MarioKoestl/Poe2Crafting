using POE2Crafting.Core.Data;
using POE2Crafting.Core.Items;

namespace POE2Crafting.Core.Engine.Operations;

/// <summary>
/// Fracturing Orb: lock one random mod on a rare with at least 4 Fracturable modifiers; an item can only hold one fractured modifier.
/// Desecrated mods (revealed or not) cannot be fractured and do not count towards the 4 ("at least 4 Fracturable modifiers").
/// </summary>
internal sealed class FractureOperation : CraftOperation
{
    public FractureOperation(CraftingEngine engine) : base(engine, CurrencyOps.Fracture) { }

    private static List<RemovalCandidate> Fracturable(Item item) =>
        RemovalCandidate.UniformOf(item, m => m.IsAffix && !m.Fractured && m.Kind != ModKind.Desecrated && !m.IsMarkPlaceholder);

    public override Applicability? Check(CraftContext ctx)
    {
        int minMods = ctx.Currency.MinMods ?? Assumptions.FractureMinMods;
        if (ctx.Item.Affixes.Any(m => m.Fractured)) return Applicability.No("The item already has a fractured modifier (only one per item).");
        int fracturable = Fracturable(ctx.Item).Count;
        if (fracturable < minMods)
            return Applicability.No($"Fracturing Orb needs at least {minMods} fracturable modifiers (has {fracturable}; desecrated modifiers and implicits don't count).");
        return null;
    }

    public override StepPreview Preview(CraftContext ctx, int? forcedRemovalIndex) => new()
    {
        Removals = Fracturable(ctx.Item),
        RemovalLabel = "Fracture Target",
        Notes = { "One random (non-fractured) modifier becomes fractured and can no longer be removed or changed." },
    };

    public override void Execute(ExecuteContext ctx)
    {
        var chosen = CraftingEngine.ChosenRemovals(ctx).FirstOrDefault();
        var pick = CraftingEngine.Pick(ctx.Rng, Fracturable(ctx.Result), c => c.Probability, chosen != null ? c => ReferenceEquals(c.Mod, chosen) : null,
            "The chosen modifier cannot be fractured.");
        pick.Mod.Fractured = true;
        ctx.Details.Add($"Fractured: {pick.Mod.DisplayText()}");
    }
}
