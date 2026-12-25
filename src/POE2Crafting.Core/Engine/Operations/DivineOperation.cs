using POE2Crafting.Core.Data;
using POE2Crafting.Core.Items;

namespace POE2Crafting.Core.Engine.Operations;

/// <summary>
/// Divine Orb: reroll the values of all non-fractured mods inside their ranges (fractured mods keep their values;
/// Omen of the Blessed: implicits only).
/// With the Omen of Sanctification it rerolls nothing: every explicit modifier value of a rare is multiplied by a random factor of its own
/// (config sanctifyMinFactor to sanctifyMaxFactor, in steps of 0.01) and rounded up, and the item is Sanctified — no currency works on it
/// any more (the generic check of the engine). ASSUMPTION: fractured modifiers are multiplied too, fixed values (no range) are not.
/// </summary>
internal sealed class DivineOperation : CraftOperation
{
    private const double SanctifyFactorStep = 0.01;

    public DivineOperation(CraftingEngine engine) : base(engine, CurrencyOps.Divine) { }

    /// <summary>A mod whose values a Divine Orb rerolls.</summary>
    internal static bool Rerollable(ItemMod mod) => mod.IsAffix && !mod.Fractured && mod.Def?.Ranges.Count > 0;

    /// <summary>A mod whose values sanctifying multiplies: every explicit modifier with rolled values.</summary>
    private static bool Sanctifiable(ItemMod mod) => mod.IsAffix && mod.Def?.Ranges.Count > 0 && mod.Values.Count == mod.Def.Ranges.Count;

    /// <summary>The values the mod can have once sanctified: each current value times the smallest and the largest factor.</summary>
    private List<double[]> SanctifiedRanges(ItemMod mod) => mod.Values.Select((value, r) => new[]
    {
        ModText.ScaleUp(value, Assumptions.SanctifyMinFactor, mod.Def!.Ranges[r]),
        ModText.ScaleUp(value, Assumptions.SanctifyMaxFactor, mod.Def.Ranges[r]),
    }).ToList();

    /// <summary>One random factor for the whole modifier, applied to each of its values.</summary>
    private List<double> SanctifiedRoll(ItemMod mod, Rng rng)
    {
        int steps = (int)Math.Round((Assumptions.SanctifyMaxFactor - Assumptions.SanctifyMinFactor) / SanctifyFactorStep);
        double factor = Assumptions.SanctifyMinFactor + rng.Next(steps + 1) * SanctifyFactorStep;
        return mod.Values.Select((value, r) => ModText.ScaleUp(value, factor, mod.Def!.Ranges[r])).ToList();
    }

    private static IEnumerable<(ItemMod Mod, int Index)> Indexed(Item item, Func<ItemMod, bool> filter) =>
        item.Mods.Select((m, i) => (Mod: m, Index: i)).Where(x => filter(x.Mod));

    public override Applicability? Check(CraftContext ctx)
    {
        if (ctx.Omens.WithEffect(OmenEffects.Sanctify) is { } sanctification)
        {
            if (ctx.Item.Rarity != Rarity.Rare) return Applicability.No($"{sanctification.Name} only works on a Rare item.");
            return ctx.Item.Mods.Any(Sanctifiable) ? null : Applicability.No("No modifier value to multiply.");
        }
        if (!ctx.OmenIs(OmenEffects.ImplicitsOnly) && !ctx.Item.Affixes.Any(Rerollable))
            return Applicability.No("No modifier with a value range to reroll (fractured modifiers keep their values).");
        if (ctx.Item.Affixes.Any(m => m.Fractured)) ctx.Notes.Add("Fractured modifiers keep their values.");
        if (ctx.OmenIs(OmenEffects.ImplicitsOnly)) ctx.Notes.Add("Implicit values are not tracked numerically; the omen only prevents explicit rerolls.");
        return null;
    }

    public override StepPreview Preview(CraftContext ctx, int? forcedRemovalIndex)
    {
        if (ctx.OmenIs(OmenEffects.Sanctify))
            return new StepPreview
            {
                Notes =
                {
                    $"Nothing is rerolled: every explicit modifier value is multiplied by a random factor of its own from {Assumptions.SanctifyMinFactor:P0} to {Assumptions.SanctifyMaxFactor:P0} and rounded up.",
                    "The item becomes Sanctified: no currency works on it afterwards.",
                    "Assumption: fractured modifiers are multiplied as well, fixed values without a range are not.",
                },
                ValueRerolls = Indexed(ctx.Item, Sanctifiable).Select(x => new ValueReroll(x.Index, x.Mod.Def!, SanctifiedRanges(x.Mod))).ToList(),
            };
        return new StepPreview
        {
            Notes = { "Every modifier value is rerolled uniformly inside its tier range." },
            ValueRerolls = ctx.OmenIs(OmenEffects.ImplicitsOnly) ? new()
                : Indexed(ctx.Item, Rerollable).Select(x => new ValueReroll(x.Index, x.Mod.Def!)).ToList(),
        };
    }

    public override void Execute(ExecuteContext ctx)
    {
        bool sanctify = ctx.OmenIs(OmenEffects.Sanctify);
        if (!sanctify && ctx.OmenIs(OmenEffects.ImplicitsOnly))
        {
            ctx.Details.Add("Implicit modifier values rerolled (not tracked numerically).");
            return;
        }
        foreach (var (mod, index) in Indexed(ctx.Result, sanctify ? Sanctifiable : Rerollable).ToList())
        {
            var before = mod.DisplayText();
            mod.Values = sanctify
                ? CraftingEngine.ChosenRerollValues(ctx, index, mod.Def!, SanctifiedRanges(mod)) ?? SanctifiedRoll(mod, ctx.Rng)
                : CraftingEngine.RerolledValues(ctx, index, mod.Def!);
            ctx.Details.Add($"{before}  ->  {mod.DisplayText()}");
        }
        if (sanctify) { ctx.Result.Sanctified = true; ctx.Details.Add("Item is now Sanctified."); }
    }
}
