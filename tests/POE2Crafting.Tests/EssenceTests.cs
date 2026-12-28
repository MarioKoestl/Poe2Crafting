namespace POE2Crafting.Tests;

public class EssenceTests
{
    [DataFact]
    public void Greater_essence_turns_magic_into_rare_with_a_guaranteed_crafted_mod()
    {
        var item = TestData.NewItem(TestBases.Wand, Rarity.Magic);
        Assert.True(TestData.Engine!.Check(item, TestData.Action("Greater Essence of Sorcery")).Ok);
        var result = TestData.Apply(item, "Greater Essence of Sorcery", seed: 7);

        Assert.Equal(Rarity.Rare, result.Item.Rarity);
        var added = Assert.Single(result.Item.Affixes);
        Assert.Equal("(42-46)% more Spell Damage", added.Def!.Text);
        Assert.Equal(ModKind.Crafted, added.Kind);
        Assert.InRange(added.Values[0], 42, 46);
    }

    [DataFact]
    public void An_item_holds_one_crafted_modifier_whatever_essence_it_came_from()
    {
        // Mario in game: Greater Essence of Abrasion on a magic bow, then a Perfect Essence of Battle is refused
        var bow = TestData.NewItem(TestBases.Bow, Rarity.Magic, itemLevel: 81).WithAffixes(1, 1);
        bow = TestData.Apply(bow, "Greater Essence of Abrasion").Item;
        Assert.Equal(1, bow.Affixes.Count(m => m.Kind == ModKind.Crafted));
        Assert.All(new[] { "Perfect Essence of Battle", "Perfect Essence of Abrasion" }, essence =>
            Assert.Contains("crafted modifier", TestData.Engine!.Check(bow, TestData.Action(essence)).Reason));

        // a project saved while the Greater essence still added a plain explicit modifier
        var saved = bow.Clone();
        saved.Mods.Single(m => m.Kind == ModKind.Crafted).Kind = ModKind.Explicit;
        saved.Bind(TestData.Data!);
        Assert.Equal(1, saved.Affixes.Count(m => m.Kind == ModKind.Crafted));
    }

    /// <summary>The guaranteed line of an essence on the first base of an item class, or null when it has no effect there.</summary>
    private static string? LineOn(string essence, string itemClass)
    {
        var data = TestData.Data!;
        var mods = data.EssenceModsFor(data.FindCurrency(essence)!.Essence!, data.Bases.First(b => b.ItemClass == itemClass), itemClass);
        return mods.Count == 0 ? null : Assert.Single(mods).Text;
    }

    [DataTheory]
    // two essences share one modifier: the Greater essence's line for gloves is the normal essence's line for helmets
    [InlineData("Greater Essence of the Body", "Helmet", "+(120-139) to maximum Life")]
    [InlineData("Greater Essence of the Body", "Gloves", "+(100-119) to maximum Life")]
    [InlineData("Greater Essence of the Body", "Amulet", "+(100-119) to maximum Life")]
    [InlineData("Greater Essence of the Body", "Ring", null)]
    [InlineData("Essence of the Body", "Helmet", "+(100-119) to maximum Life")]
    [InlineData("Essence of the Body", "Amulet", "+(80-99) to maximum Life")]
    [InlineData("Essence of the Body", "Ring", "+(80-99) to maximum Life")]
    [InlineData("Greater Essence of the Mind", "Gloves", "+(80-89) to maximum Mana")]
    [InlineData("Greater Essence of the Mind", "Belt", "+(80-89) to maximum Mana")]
    [InlineData("Greater Essence of the Mind", "Ring", "+(90-104) to maximum Mana")]
    [InlineData("Essence of Haste", "Bow", "(11-13)% increased Attack Speed")]
    [InlineData("Essence of Haste", "Spear", "(17-19)% increased Attack Speed")]
    // "Jewellery" on an essence means rings and amulets; a belt is always named itself
    [InlineData("Essence of the Breach", "Belt", null)]
    [InlineData("Perfect Essence of the Mind", "Ring", "(4-6)% increased maximum Mana")]
    [InlineData("Perfect Essence of the Mind", "Amulet", null)]
    public void An_essence_grants_the_line_its_text_names_for_the_item_class(string essence, string itemClass, string? line) =>
        Assert.Equal(line, LineOn(essence, itemClass));

    [DataFact]
    public void Every_line_of_an_essence_text_resolves_to_a_modifier_and_no_class_gets_a_line_it_does_not_name()
    {
        var data = TestData.Data!;
        var essences = data.AllCurrencies.Select(c => c.Essence).Where(e => e is { GuaranteedByClass.Count: > 0 }).ToList();
        Assert.True(essences.Count > 90);
        foreach (var essence in essences)
        {
            var granted = new HashSet<string>();
            foreach (var baseItem in data.Bases)
            {
                var itemClass = data.FindItemClass(baseItem.ItemClass);
                if (itemClass == null) continue;
                var named = essence!.GuaranteedByClass.Where(g => g.Targets.Any(t => ClassTargets.TextNameCovers(t, itemClass)))
                    .Select(g => ModText.Compact(g.Text)).ToHashSet();
                var mods = data.EssenceModsFor(essence, baseItem, baseItem.ItemClass);
                Assert.All(mods, m => Assert.Contains(ModText.Compact(m.Text), named));
                // one line per item, except a modifier that exists as prefix and suffix (Mark of the Abyssal Lord)
                Assert.True(mods.Select(m => m.Text).Distinct().Count() <= 1, $"{essence.Name} on {baseItem.Name}: {string.Join(" | ", mods.Select(m => m.Text))}");
                granted.UnionWith(mods.Select(m => ModText.Compact(m.Text)));
            }
            Assert.All(essence!.GuaranteedByClass, g => Assert.True(granted.Contains(ModText.Compact(g.Text)), $"{essence.Name}: no base gets \"{g.Text}\""));
        }
    }

    [DataFact]
    public void Marios_full_gold_ring_takes_only_the_essences_that_name_rings_and_no_bone()
    {
        var ring = TestData.NewItem("Gold Ring", Rarity.Rare, itemLevel: 78).WithAffixes(3, 3);
        var usable = TestData.Data!.AllCurrencies
            .Where(c => c.Op is CurrencyOps.Essence or CurrencyOps.Desecrate && TestData.Engine!.Check(ring, CraftAction.Of(c)).Ok)
            .Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.Equal(new[]
        {
            "Essence of Hysteria", "Essence of the Abyss", "Essence of the Breach", "Perfect Essence of the Mind",
            "Runic Alloy", "Sovereign Alloy", "Swift Alloy",
        }, usable);
    }

    [DataFact]
    public void Essence_without_mod_for_the_class_is_not_applicable()
    {
        var check = TestData.Engine!.Check(TestData.NewItem(TestBases.Wand, Rarity.Magic), TestData.Action("Lesser Essence of the Body"));
        Assert.False(check.Ok);
        Assert.Contains("no effect", check.Reason);
    }

    [DataFact]
    public void Perfect_essence_removes_a_random_modifier_and_a_crystallisation_omen_picks_the_side()
    {
        // Mario in game: a Perfect Essence of Battle adds its suffix and removes a prefix or a suffix;
        // only with Omen of Dextral Crystallisation is the removed modifier a suffix for certain
        var engine = TestData.Engine!;
        var item = TestData.NewItem(TestBases.Wand, Rarity.Rare).WithAffixes(2, 1);
        var open = engine.Preview(item, TestData.Action("Perfect Essence of Alacrity")); // wand: mana cost efficiency (suffix)
        Assert.Equal(3, open.Removals.Count);
        Assert.All(open.Removals, r => Assert.Equal(1.0 / 3, r.Probability, 6));
        Assert.Equal(1, open.SuffixProbability, 6);

        var dextral = engine.Preview(item, TestData.Action("Perfect Essence of Alacrity", "Omen of Dextral Crystallisation"));
        Assert.Equal(AffixType.Suffix, Assert.Single(dextral.Removals).Mod.Affix);

        var sinistral = engine.Preview(item, TestData.Action("Perfect Essence of Alacrity", "Omen of Sinistral Crystallisation"));
        Assert.Equal(2, sinistral.Removals.Count);
        Assert.All(sinistral.Removals, r => Assert.Equal(AffixType.Prefix, r.Mod.Affix));
        var result = TestData.Apply(item, "Perfect Essence of Alacrity", omens: "Omen of Sinistral Crystallisation").Item;
        Assert.Equal((1, 2), (result.PrefixCount, result.SuffixCount)); // a prefix went, the suffix was added
    }

    [DataFact]
    public void Perfect_essence_replaces_a_suffix_when_suffixes_are_full_and_adds_a_crafted_mod()
    {
        // Mario in game: on three prefixes and one suffix the suffix essence took a prefix;
        // with the suffixes full it only ever takes a suffix and never touches the prefixes
        var engine = TestData.Engine!;
        var action = TestData.Action("Perfect Essence of Alacrity"); // wand: mana cost efficiency (suffix)
        var open = engine.Preview(TestData.NewItem(TestBases.Wand, Rarity.Rare).WithAffixes(3, 1), action);
        Assert.Equal(4, open.Removals.Count);
        Assert.Equal(0.75, open.Removals.Where(r => r.Mod.Affix == AffixType.Prefix).Sum(r => r.Probability), 6);
        Assert.DoesNotContain(open.Notes, n => n.Contains("slot is taken"));

        foreach (int prefixes in new[] { 1, 3 })
        {
            var item = TestData.NewItem(TestBases.Wand, Rarity.Rare).WithAffixes(prefixes, 3);
            var preview = engine.Preview(item, action);
            Assert.True(preview.Applicability.Ok, preview.Applicability.Reason);
            Assert.Equal(3, preview.Removals.Count);
            Assert.All(preview.Removals, r => Assert.Equal(AffixType.Suffix, r.Mod.Affix));
            Assert.Contains(preview.Notes, n => n.Contains("Every suffix slot is taken") && n.Contains("leaves the prefixes alone"));
            Assert.DoesNotContain(preview.Notes, n => n.Contains("Assumption"));

            var result = TestData.Apply(item, "Perfect Essence of Alacrity", seed: 3);
            Assert.Equal((prefixes, 3), (result.Item.PrefixCount, result.Item.SuffixCount));
            Assert.Contains(result.Item.Mods, m => m.Kind == ModKind.Crafted && m.SourceName == "Perfect Essence of Alacrity");
        }

        // full suffixes and an omen that only lets prefixes go: nothing can make room
        var blocked = engine.Check(TestData.NewItem(TestBases.Wand, Rarity.Rare).WithAffixes(3, 3), TestData.Action("Perfect Essence of Alacrity", "Omen of Sinistral Crystallisation"));
        Assert.False(blocked.Ok);
        Assert.Contains("No free suffix slot", blocked.Reason);
    }

    [DataFact]
    public void Crystallisation_omen_only_targets_perfect_and_corrupted_essences()
    {
        var check = TestData.Engine!.Check(TestData.NewItem(TestBases.Wand, Rarity.Magic), TestData.Action("Essence of Sorcery", "Omen of Dextral Crystallisation"));
        Assert.False(check.Ok);
        Assert.Contains("does not affect", check.Reason);
    }
}
