using POE2Crafting.Core.Data;
using POE2Crafting.Core.Items;

namespace POE2Crafting.Core.Engine.Operations;

/// <summary>
/// Essences, Alloys and Liquid Emotions on jewels (synthetic currencies with Op essence). Lesser/Normal/Greater: Magic → Rare with a guaranteed mod.
/// Perfect/Corrupted/Alloy/Liquid: remove a random mod (Sinistral/Dextral Crystallisation restrict it to one side) and add a guaranteed mod;
/// with the guaranteed mod's side full, only a mod of that side is removed.
/// Every guaranteed mod is a Crafted one, and an item holds one crafted mod (SimAssumptions.MaxCraftedMods) - so one essence per item.
/// Some grant one of several mods with equal chance (Potent Liquid Contempt: a prefix or a suffix); only options that fit the item can roll.
/// A mod that exists as prefix and suffix of one family (Essence of the Abyss: Mark of the Abyssal Lord) takes the removed mod's slot instead.
/// </summary>
internal sealed class EssenceOperation : CraftOperation
{
    public EssenceOperation(CraftingEngine engine) : base(engine, CurrencyOps.Essence) { }

    // "next Perfect or Corrupted Essence"
    public override bool AcceptsOmen(CraftContext ctx, OmenDef omen) => base.AcceptsOmen(ctx, omen) && ctx.Currency.Essence?.AcceptsCrystallisation == true;

    private IReadOnlyList<ModDef> GuaranteedMods(CraftContext ctx) => Engine.Data.EssenceModsFor(ctx.Currency, ctx.Item);

    /// <summary>
    /// The modifiers the essence can remove for <paramref name="mod"/> (seen in game by Mario, 27. and 28.12.2026). While a slot of the
    /// guaranteed modifier's type is free, a random one of either type: a Perfect Essence of Battle on three prefixes and one suffix adds its
    /// suffix and removes a prefix or a suffix. With that type full, only a modifier of that type: full suffixes keep the prefixes untouched.
    /// A Crystallisation omen narrows the removal to its side. Assumption: a modifier of the same family is the one that goes.
    /// </summary>
    private List<RemovalCandidate> Removals(Item item, ModDef mod, IReadOnlyList<OmenDef> omens)
    {
        var list = CraftingEngine.Removable(item, omens);
        if (item.HasFamily(mod.Family)) return RemovalCandidate.Uniform(list.Where(r => r.Mod.Def?.Family == mod.Family));
        return IsFull(item, mod) ? RemovalCandidate.Uniform(list.Where(r => r.Mod.Affix == mod.AffixType)) : list;
    }

    /// <summary>Why none of the item's modifiers can make way for <paramref name="mod"/>.</summary>
    private string NoRemovalReason(Item item, ModDef mod, IReadOnlyList<OmenDef> omens) =>
        CraftingEngine.Removable(item, omens).Count == 0 ? "No modifier can be removed (fractured modifiers and omens can block it)."
        : item.HasFamily(mod.Family) ? $"The item's modifier of the same family as \"{mod.Text}\" would have to be removed, and it cannot be."
        : $"No free {mod.AffixType.Lower()} slot for \"{mod.Text}\": only removing a {mod.AffixType.Lower()} modifier makes room, and none can be removed.";

    private bool IsFull(Item item, ModDef mod) => Engine.FreeSlots(item, mod.AffixType, Rarity.Rare) == 0;

    /// <summary>One possible result: the added mod, the mods that can be removed for it, and its chance.</summary>
    private sealed record Outcome(ModDef Mod, List<RemovalCandidate> Removals, double Chance);

    /// <summary>The same family as prefix and suffix (Mark of the Abyssal Lord): the added mod takes the slot of the removed one.</summary>
    private static bool TakesRemovedSlot(IReadOnlyList<ModDef> mods) =>
        mods.Count == 2 && mods[0].Family != null && mods[0].Family == mods[1].Family && mods[0].AffixType != mods[1].AffixType;

    /// <summary>All results the essence can have on <paramref name="item"/> (chances sum to 1; empty when it cannot be used).</summary>
    private List<Outcome> Outcomes(CraftContext ctx, Item item)
    {
        var mods = GuaranteedMods(ctx);
        var essence = ctx.Currency.Essence!;
        if (!essence.RemovesRandomModifier)
        {
            var fitting = mods.Where(m => !item.HasFamily(m.Family) && !IsFull(item, m)).ToList();
            return fitting.Select(m => new Outcome(m, new List<RemovalCandidate>(), 1.0 / fitting.Count)).ToList();
        }
        if (TakesRemovedSlot(mods))
        {
            var removable = CraftingEngine.Removable(item, ctx.Omens);
            return mods.Select(m => (Mod: m, Removals: removable.Where(r => r.Mod.Affix == m.AffixType).ToList()))
                .Where(x => x.Removals.Count > 0)
                .Select(x => new Outcome(x.Mod, RemovalCandidate.Uniform(x.Removals), (double)x.Removals.Count / removable.Count))
                .ToList();
        }
        var options = mods.Select(m => (Mod: m, Removals: Removals(item, m, ctx.Omens))).Where(x => x.Removals.Count > 0).ToList();
        return options.Select(x => new Outcome(x.Mod, x.Removals, 1.0 / options.Count)).ToList();
    }

    public override Applicability? Check(CraftContext ctx)
    {
        var essence = ctx.Currency.Essence;
        if (essence == null) return Applicability.No("Essence data missing.");
        var mods = GuaranteedMods(ctx);
        if (mods.Count == 0) return Applicability.No($"{essence.Name} has no effect on {ctx.Item.ItemClass}.");
        var item = ctx.Item;
        int crafted = item.Affixes.Count(m => m.Kind == ModKind.Crafted), maxCrafted = Assumptions.MaxCraftedMods(item);
        if (crafted >= maxCrafted)
            return Applicability.No(maxCrafted == 1
                ? "The item already has a crafted modifier (only one per item; Astrid's Creativity allows one more)."
                : $"The item already has {crafted} crafted modifiers (maximum {maxCrafted}).");

        var outcomes = Outcomes(ctx, item);
        if (outcomes.Count == 0)
        {
            var mod = mods[0];
            return Applicability.No(!essence.RemovesRandomModifier
                ? item.HasFamily(mod.Family) ? $"The item already has a modifier of the same family as \"{mod.Text}\"." : $"No free {mod.AffixType.Lower()} slot."
                : NoRemovalReason(item, mod, ctx.Omens));
        }
        if (outcomes.Any(o => o.Mod.Level > item.ItemLevel))
            ctx.Notes.Add($"A guaranteed modifier has level {outcomes.Max(o => o.Mod.Level)} above the item level {item.ItemLevel}; the simulator applies it anyway.");
        if (TakesRemovedSlot(mods))
            ctx.Notes.Add($"{mods[0].Text} takes the slot of the removed modifier (prefix or suffix).");
        else if (mods.Count > 1)
            ctx.Notes.Add(outcomes.Count < mods.Count
                ? $"Assumption: of {mods.Count} possible modifiers only those that fit the item can roll ({outcomes.Count}); each is equally likely."
                : $"One of {mods.Count} modifiers is added, each equally likely.");
        if (essence.RemovesRandomModifier && !TakesRemovedSlot(mods) && outcomes.Any(o => item.HasFamily(o.Mod.Family)))
            ctx.Notes.Add("Assumption: the existing modifier of the same family is the one that gets replaced.");
        else if (essence.RemovesRandomModifier && !TakesRemovedSlot(mods) && ctx.RestrictedType == null && outcomes.FirstOrDefault(o => IsFull(item, o.Mod)) is { } full)
            ctx.Notes.Add($"Every {full.Mod.AffixType.Lower()} slot is taken, so the essence removes a {full.Mod.AffixType.Lower()} modifier and leaves the {full.Mod.AffixType.Opposite().Lower()}es alone.");
        return null;
    }

    public override StepPreview Preview(CraftContext ctx, int? forcedRemovalIndex)
    {
        var essence = ctx.Currency.Essence!;
        var outcomes = Outcomes(ctx, ctx.Item);
        var removals = outcomes.SelectMany(o => o.Removals.Select(r => (Removal: r, Chance: r.Probability * o.Chance)))
            .GroupBy(x => x.Removal.Index)
            .Select(g => new RemovalCandidate { Index = g.Key, Mod = g.First().Removal.Mod, Probability = g.Sum(x => x.Chance) })
            .OrderBy(r => r.Index).ToList();
        return new StepPreview
        {
            RemoveCount = removals.Count > 0 ? 1 : 0,
            AddCount = 1,
            Removals = removals,
            Additions = outcomes.Select(o => new ModCandidate { Mod = o.Mod, Weight = 1, Probability = o.Chance }).ToList(),
            PrefixProbability = outcomes.Where(o => o.Mod.IsPrefix).Sum(o => o.Chance),
            SuffixProbability = outcomes.Where(o => o.Mod.IsSuffix).Sum(o => o.Chance),
            Notes = essence.AddsFracturedMod
                ? new List<string> { "The guaranteed modifier is fractured: it can no longer be removed or changed, and the item can no longer be fractured or reforged." }
                : essence.RemovesRandomModifier
                ? new List<string>()
                : new List<string> { "The item becomes Rare and gains the guaranteed modifier as a crafted one; its value is rolled inside the essence's range." },
        };
    }

    public override void Execute(ExecuteContext ctx)
    {
        var essence = ctx.Currency.Essence!;
        var outcomes = Outcomes(ctx, ctx.Result);
        var chosenRemoval = CraftingEngine.ChosenRemovals(ctx).FirstOrDefault();
        var chosenModId = ctx.Choice?.AddModIds.FirstOrDefault();
        Func<Outcome, bool>? isChosen = chosenModId != null ? o => o.Mod.Id == chosenModId
            : chosenRemoval != null ? o => o.Removals.Any(r => ReferenceEquals(r.Mod, chosenRemoval))
            : null;
        var outcome = CraftingEngine.Pick(ctx.Rng, outcomes, o => o.Chance, isChosen, "The chosen outcome is not possible with this essence.");
        if (essence.RemovesRandomModifier) Engine.RemoveOne(ctx, outcome.Removals, chosenRemoval);
        CraftingEngine.MakeRare(ctx.Result, ctx.Rng);
        var added = ctx.Result.AddMod(outcome.Mod, ModKind.Crafted, CraftingEngine.ValuesFor(ctx.Choice, outcome.Mod, ctx.Rng), essence.Name);
        added.Fractured = essence.AddsFracturedMod;
        ctx.Details.Add($"Added {(added.Fractured ? "fractured " : "")}{Engine.Describe(added, ctx.Result)} (from {essence.Name})");
    }
}
