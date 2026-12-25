namespace POE2Crafting.Tests;

/// <summary>Forgemarks, Bloodmarks and the Reforging Bench: a chosen modifier gets a mark, the bench turns every mark into a fractured modifier.</summary>
public class ForgemarkTests
{
    /// <summary>A rare amulet within reach of a plain Forgemark (item level 64 at most).</summary>
    private static Item RareAmulet(int itemLevel = 60) => TestData.NewItem(TestBases.Amulet, Rarity.Rare, itemLevel).WithAffixes(2, 2);

    /// <summary>The lowest suffix of the item that has a higher tier within its item level.</summary>
    private static ModDef UpgradableSuffix(Item item) => TestData.Pool!.AllForBase(item, AffixType.Suffix)
        .Where(m => m.Level <= item.ItemLevel && TestData.Engine!.UpgradedTier(item, m) != null).MinBy(m => m.Level)!;

    private static int FirstIndex(Item item, AffixType type) => item.Mods.FindIndex(m => m.IsAffix && m.Affix == type);

    private static Item Mark(Item item, string currency, int index) => TestData.Apply(item, currency, new ManualChoice { RemoveIndices = { index } }).Item;

    private static List<ModCandidate> BenchOutcomes(Item item)
    {
        var bench = TestData.Engine!.Preview(item, TestData.Action("Reforging Bench"));
        Assert.True(bench.Applicability.Ok, bench.Applicability.Reason);
        return bench.Additions;
    }

    [DataFact]
    public void Forgemark_takes_the_chosen_modifier_and_the_bench_puts_a_fractured_modifier_of_its_type_there()
    {
        var item = RareAmulet();
        var index = FirstIndex(item, AffixType.Suffix);
        var marked = Mark(item, "Vermilion Gold", index);
        var mark = marked.Mods[index];
        Assert.True(mark.IsMarkPlaceholder);
        Assert.Equal((ForgeMarks.Forgemark, AffixType.Suffix), (mark.Mark, mark.Affix));
        Assert.Equal(4, marked.AffixCount); // the mark keeps the slot

        var outcomes = BenchOutcomes(marked);
        Assert.All(outcomes, a => Assert.Equal(AffixType.Suffix, a.Mod.AffixType));
        Assert.Equal(1, outcomes.Sum(a => a.Probability), 6);

        var reforged = TestData.Apply(marked, "Reforging Bench").Item;
        Assert.DoesNotContain(reforged.Mods, m => m.Mark != null);
        Assert.Equal((true, AffixType.Suffix), (reforged.Mods[index].Fractured, reforged.Mods[index].Affix));
        Assert.Contains(outcomes, a => a.Mod.Id == reforged.Mods[index].ModId);
    }

    [DataFact]
    public void Marks_also_work_on_magic_items_and_the_bench_leaves_them_magic()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Magic, itemLevel: 35).WithAffixes(1, 0);
        var low = UpgradableSuffix(item);
        var suffix = item.Mods.IndexOf(item.AddMod(low));
        var prefix = FirstIndex(item, AffixType.Prefix);

        var marked = Mark(Mark(item, "Vermilion Gold", prefix), "Sanguar Oil", suffix);
        Assert.True(marked.Mods[prefix].IsMarkPlaceholder);
        Assert.All(BenchOutcomes(marked), a => Assert.Equal(AffixType.Prefix, a.Mod.AffixType));

        var reforged = TestData.Apply(marked, "Reforging Bench").Item;
        Assert.Equal((Rarity.Magic, 2), (reforged.Rarity, reforged.AffixCount));
        Assert.Equal((true, AffixType.Prefix), (reforged.Mods[prefix].Fractured, reforged.Mods[prefix].Affix));
        Assert.Equal((TestData.Engine!.UpgradedTier(item, low)!.Id, true), (reforged.Mods[suffix].ModId, reforged.Mods[suffix].Fractured));

        // Greater and Perfect Forgemarks and the Bloodvials take a magic item as well; a normal item has no modifier to mark
        var magic = TestData.NewItem(TestBases.Amulet, Rarity.Magic, itemLevel: 65).WithAffixes(1, 1);
        Assert.All(new[] { "Auric Gold", "Eternal Gold", "Bloodvial of Rithva" }, currency =>
        {
            var check = TestData.Engine.Check(magic, TestData.Action(currency));
            Assert.True(check.Ok, check.Reason);
        });
        Assert.False(TestData.Engine.Check(TestData.NewItem(TestBases.Amulet, Rarity.Normal, itemLevel: 60), TestData.Action("Vermilion Gold")).Ok);
    }

    [DataFact]
    public void Several_forgemarks_are_resolved_together_at_the_bench()
    {
        var item = RareAmulet();
        var marked = Mark(Mark(item, "Vermilion Gold", FirstIndex(item, AffixType.Prefix)), "Vermilion Gold", FirstIndex(item, AffixType.Suffix));
        Assert.Equal(2, marked.Mods.Count(m => m.IsMarkPlaceholder));
        Assert.Equal(2, TestData.Engine!.Preview(marked, TestData.Action("Reforging Bench")).AddCount);

        var reforged = TestData.Apply(marked, "Reforging Bench").Item;
        Assert.Equal(2, reforged.Affixes.Count(m => m.Fractured));
        Assert.Equal(4, reforged.AffixCount);
    }

    [DataFact]
    public void Greater_and_perfect_forgemarks_leave_out_the_low_tiers()
    {
        var item = RareAmulet();
        var index = FirstIndex(item, AffixType.Prefix);
        var plain = BenchOutcomes(Mark(item, "Vermilion Gold", index));
        foreach (var currency in new[] { "Auric Gold", "Eternal Gold" })
        {
            var minLevel = TestData.Data!.Config.Assumptions.ForgemarkMinModLevel(TestData.Currency(currency).Mark!);
            Assert.True(minLevel > 0);
            var outcomes = BenchOutcomes(Mark(item, currency, index));
            Assert.True(outcomes.Count < plain.Count);
            // below the minimum only the best tier of a modifier type that has nothing higher (minimum modifier level rule)
            Assert.All(outcomes.Where(a => a.Mod.Level < minLevel), a =>
                Assert.DoesNotContain(plain, p => ModTiers.TierGroupKey(p.Mod) == ModTiers.TierGroupKey(a.Mod) && p.Mod.Level > a.Mod.Level));
        }
    }

    [DataFact]
    public void Upgrading_forgemark_raises_a_tier_within_the_item_level()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare, itemLevel: 35);
        var low = UpgradableSuffix(item);
        var index = item.Mods.IndexOf(item.AddMod(low));
        var reforged = TestData.Apply(Mark(item, "Sanguar Oil", index), "Reforging Bench").Item;
        Assert.Equal((TestData.Engine!.UpgradedTier(item, low)!.Id, true), (reforged.Mods[index].ModId, reforged.Mods[index].Fractured));

        // +1 to Level of all Melee Skills: the +2 tier needs item level 41
        var skills = TestData.NewItem(TestBases.Amulet, Rarity.Rare, itemLevel: 35);
        skills.AddMod(TestData.Pool!.AllForBase(skills, AffixType.Suffix).Single(m => m.Text == "+1 to Level of all Melee Skills"));
        Assert.Contains("higher tier", TestData.Engine.Check(skills, TestData.Action("Sanguar Oil")).Reason);
    }

    [DataFact]
    public void Forgemarks_work_up_to_item_level_64_and_upgrading_forgemarks_up_to_35()
    {
        Assert.True(TestData.Engine!.Check(RareAmulet(64), TestData.Action("Vermilion Gold")).Ok);
        Assert.Contains("up to item level 64", TestData.Engine.Check(RareAmulet(65), TestData.Action("Vermilion Gold")).Reason);
        // Greater, Perfect and Bloodvials have no cap
        Assert.True(TestData.Engine.Check(RareAmulet(Item.DefaultItemLevel), TestData.Action("Auric Gold")).Ok);

        var upgradable = TestData.NewItem(TestBases.Amulet, Rarity.Rare, itemLevel: 35);
        upgradable.AddMod(UpgradableSuffix(upgradable));
        Assert.True(TestData.Engine.Check(upgradable, TestData.Action("Sanguar Oil")).Ok);
        upgradable.ItemLevel = 36;
        Assert.Contains("up to item level 35", TestData.Engine.Check(upgradable, TestData.Action("Sanguar Oil")).Reason);
    }

    [DataFact]
    public void Bloodmark_goes_on_a_suffix_once_and_becomes_a_modifier_of_its_bloodline()
    {
        var item = RareAmulet(Item.DefaultItemLevel);
        var vial = TestData.Currency("Bloodvial of Rithva");
        var preview = TestData.Engine!.Preview(item, TestData.Action(vial.Name));
        Assert.True(preview.Applicability.Ok, preview.Applicability.Reason);
        Assert.All(preview.Removals, r => Assert.Equal(AffixType.Suffix, r.Mod.Affix));

        var marked = TestData.Apply(item, vial.Name).Item;
        Assert.Contains("one per item", TestData.Engine.Check(marked, TestData.Action("Bloodvial of Sevira")).Reason);

        var outcomes = BenchOutcomes(marked);
        Assert.NotEmpty(outcomes);
        Assert.All(outcomes, a => Assert.Equal((ModCategories.Bloodmark, AffixType.Suffix, true), (a.Mod.Category, a.Mod.AffixType, a.Mod.ModTags.Contains(vial.MarkPool!))));
        var reforged = TestData.Apply(marked, "Reforging Bench").Item;
        Assert.Single(reforged.Affixes, m => m.Fractured && m.Def?.Category == ModCategories.Bloodmark);
    }

    [DataFact]
    public void A_bloodvial_needs_item_level_65_because_every_bloodline_modifier_has_that_level()
    {
        Assert.All(TestData.Data!.Mods.Where(m => m.Category == ModCategories.Bloodmark), m => Assert.Equal(65, m.Level));
        Assert.Contains("can roll", TestData.Engine!.Check(RareAmulet(64), TestData.Action("Bloodvial of Rithva")).Reason);
        Assert.True(TestData.Engine.Check(RareAmulet(65), TestData.Action("Bloodvial of Rithva")).Ok);
    }

    [DataFact]
    public void Bloodvials_only_work_on_their_item_classes()
    {
        var ring = TestData.NewItem(TestBases.Ring, Rarity.Rare).WithAffixes(1, 2);
        Assert.False(TestData.Engine!.Check(ring, TestData.Action("Bloodvial of Komaki")).Ok); // weapons
        Assert.False(TestData.Engine.Check(ring, TestData.Action("Bloodvial of Sevira")).Ok); // amulets and belts
        Assert.True(TestData.Engine.Check(ring, TestData.Action("Bloodvial of Rithva")).Ok);
    }

    [DataFact]
    public void A_fractured_modifier_closes_the_item_to_marks_and_the_bench_needs_one()
    {
        var item = RareAmulet();
        Assert.Contains("no Forgemark", TestData.Engine!.Check(item, TestData.Action("Reforging Bench")).Reason);
        item.Affixes.First().Fractured = true;
        Assert.Contains("fractured", TestData.Engine.Check(item, TestData.Action("Vermilion Gold")).Reason);
        Assert.Contains("fractured", TestData.Engine.Check(item, TestData.Action("Bloodvial of Rithva")).Reason);
    }

    [DataFact]
    public void Every_mark_currency_names_its_mark_and_a_class_target()
    {
        var marks = TestData.Data!.CurrenciesOf(CurrencyOps.Forgemark).ToList();
        Assert.Equal(17, marks.Count);
        Assert.All(marks, c => Assert.True(c.Mark != null && c.ClassTarget != null, c.Name));
        Assert.All(marks.Where(c => c.Mark == ForgeMarks.Bloodmark), c => Assert.NotNull(c.MarkPool));
        // item level caps: plain Forgemarks 64 (Raw Bloodstone, the jewel mark, has none), Upgrading 35, the rest none
        Assert.All(marks, c => Assert.True(c.MaxItemLevel == (c.Mark, c.Name) switch
        {
            (ForgeMarks.Forgemark, not "Raw Bloodstone") => 64,
            (ForgeMarks.Upgrading, _) => 35,
            _ => (int?)null,
        }, c.Name));
        Assert.Single(TestData.Data.CurrenciesOf(CurrencyOps.Reforge));
    }
}
