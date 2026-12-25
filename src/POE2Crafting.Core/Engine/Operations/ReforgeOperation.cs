using POE2Crafting.Core.Data;
using POE2Crafting.Core.Items;

namespace POE2Crafting.Core.Engine.Operations;

/// <summary>
/// Reforging Bench (synthetic currency, <see cref="GameData.ReforgingBench"/>): every mark on the item is resolved at once and the result is fractured.
/// A Forgemark becomes a random modifier of its slot's affix type from the item's pool (Greater/Perfect: a minimum modifier level, config
/// forgemarkMinModLevels), a Bloodmark a random suffix of its Bloodvial's bloodline pool, an Upgrading Forgemark lifts its modifier one tier.
/// The marks are resolved in item order (family exclusivity counts the ones already resolved); a manual choice picks each result in turn.
/// The item keeps its rarity: a magic item stays magic.
/// </summary>
internal sealed class ReforgeOperation : CraftOperation
{
    public ReforgeOperation(CraftingEngine engine) : base(engine, CurrencyOps.Reforge) { }

    public override bool AddsRandomModifiers => true;

    private static List<int> MarkIndices(Item item) => item.Mods.Select((m, i) => (m, i)).Where(x => x.m.Mark != null).Select(x => x.i).ToList();

    /// <summary>The next tier of the modifier's tier group on this base that the item level allows (one tier up), or null; only for rolled categories.</summary>
    internal ModDef? UpgradedTier(Item item, ModDef mod)
    {
        if (!ModCategories.IsRolled(mod.Category)) return null;
        var group = ModTiers.TierGroupKey(mod);
        return Engine.Pool.AllForBaseByCategory(item, mod.Category, mod.AffixType)
            .Where(m => ModTiers.TierGroupKey(m) == group && m.Level > mod.Level && m.Level <= item.ItemLevel)
            .MinBy(m => m.Level);
    }

    /// <summary>The bloodline suffixes of a Bloodvial's pool (mod tag) that can roll on the item, equally likely.</summary>
    internal List<ModCandidate> BloodlinePool(Item item, string? pool) =>
        pool == null ? new() : Engine.Pool.Candidates(item, AffixType.Suffix, 0, m => m.ModTags.Contains(pool), ModCategories.Bloodmark);

    /// <summary>What the mark at <paramref name="index"/> can become on the item as it is now.</summary>
    private List<ModCandidate> Outcomes(Item item, int index)
    {
        var marked = item.Mods[index];
        if (marked.Mark == ForgeMarks.Upgrading)
            return marked.Def != null && UpgradedTier(item, marked.Def) is { } upgraded
                ? new() { new ModCandidate { Mod = upgraded, Weight = 1, Probability = 1 } }
                : new();
        var free = item.Clone();
        free.Mods.RemoveAt(index);
        if (marked.Mark == ForgeMarks.Bloodmark) return BloodlinePool(free, marked.MarkPool);
        var (prefixes, suffixes) = Engine.AdditionCandidates(free, Assumptions.ForgemarkMinModLevel(marked.Mark!), OmenEffects.None, item.Rarity);
        return marked.Affix == AffixType.Prefix ? prefixes : suffixes;
    }

    private static string Label(ItemMod marked) =>
        marked.IsMarkPlaceholder ? marked.DisplayText() : $"{ForgeMarks.DisplayName(marked.Mark!)}: {marked.DisplayText()}";

    /// <summary>Resolve the mark at <paramref name="index"/> with <paramref name="mod"/>: the new modifier is fractured.</summary>
    private static ItemMod Resolve(Item item, int index, ModDef mod, List<double>? values)
    {
        var marked = item.Mods[index];
        var kind = marked.Mark == ForgeMarks.Upgrading ? marked.Kind : ModKind.Explicit;
        var resolved = item.ReplaceMod(index, mod, kind, values, marked.SourceName);
        resolved.Fractured = true;
        return resolved;
    }

    public override Applicability? Check(CraftContext ctx)
    {
        var marks = MarkIndices(ctx.Item);
        if (marks.Count == 0) return Applicability.No("The item has no Forgemark or Bloodmark.");
        if (marks.Where(i => Outcomes(ctx.Item, i).Count == 0).Select(i => ctx.Item.Mods[i]).FirstOrDefault() is { } stuck)
            return Applicability.No($"Nothing can replace {Label(stuck)} on this item.");
        ForgemarkOperation.AddMinimumLevelNotes(Assumptions, marks.Select(i => ctx.Item.Mods[i].Mark!), ctx.Notes);
        return null;
    }

    public override StepPreview Preview(CraftContext ctx, int? forcedRemovalIndex)
    {
        var marks = MarkIndices(ctx.Item);
        var preview = new StepPreview
        {
            AddCount = marks.Count,
            Additions = Outcomes(ctx.Item, marks[0]),
            AdditionLabel = Label(ctx.Item.Mods[marks[0]]),
            Notes = { "Every mark is resolved at once; each new modifier is fractured." },
        };
        if (marks.Count > 1) preview.Notes.Add("Resolved in this order: " + string.Join(", ", marks.Select(i => Label(ctx.Item.Mods[i]))) + ".");
        return preview;
    }

    /// <summary>The candidates of the next mark once the first ones are resolved with the chosen modifiers.</summary>
    public override List<ModCandidate> NextAdditions(CraftContext ctx, IReadOnlyList<string> chosenModIds)
    {
        var item = ctx.Item.Clone();
        var marks = MarkIndices(item);
        for (int k = 0; k < chosenModIds.Count && k < marks.Count; k++)
        {
            var mod = Engine.Data.FindMod(chosenModIds[k]) ?? throw new InvalidChoiceException($"Unknown modifier {chosenModIds[k]}.");
            Resolve(item, marks[k], mod, values: null);
        }
        return chosenModIds.Count < marks.Count ? Outcomes(item, marks[chosenModIds.Count]) : new();
    }

    public override void Execute(ExecuteContext ctx)
    {
        var marks = MarkIndices(ctx.Result);
        for (int k = 0; k < marks.Count; k++)
        {
            int index = marks[k];
            var before = Label(ctx.Result.Mods[index]);
            var choice = CraftingEngine.ChoiceAt(ctx.Choice, k);
            var chosenId = choice?.AddModIds.FirstOrDefault();
            var pick = CraftingEngine.Pick(ctx.Rng, Outcomes(ctx.Result, index), c => c.Probability, chosenId != null ? c => c.Mod.Id == chosenId : null,
                $"The chosen modifier cannot replace {before}.");
            var resolved = Resolve(ctx.Result, index, pick.Mod, CraftingEngine.ValuesFor(choice, pick.Mod, ctx.Rng));
            ctx.Details.Add($"{before} → fractured {Engine.Describe(resolved, ctx.Result)}");
        }
    }
}
