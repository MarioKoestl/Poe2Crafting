namespace POE2Crafting.Tests;

/// <summary>
/// The "+4 skills amulet" technique: a fractured +3 skills (Fracturing Orb with 4 fracturable modifiers; an Upgrading Forgemark stops at item
/// level 35, far below the +3 tier), Essence of the Breach for a fractured "+20% to Maximum Quality", then catalyst quality of 34% or more.
/// </summary>
public class PlusFourAmuletTechTests
{

    [DataFact]
    public void Abyss_essence_with_sinistral_crystallisation_puts_the_mark_on_a_prefix()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare).WithAffixes(2, 2);
        var preview = TestData.Engine!.Preview(item, TestData.Action("Essence of the Abyss", "Omen of Sinistral Crystallisation"));
        Assert.True(preview.Applicability.Ok, preview.Applicability.Reason);
        var addition = Assert.Single(preview.Additions);
        Assert.Equal(AffixType.Prefix, addition.Mod.AffixType);
        Assert.Equal(1.0, addition.Probability, 6);

        for (int seed = 0; seed < 5; seed++)
        {
            var marked = TestData.Apply(item, "Essence of the Abyss", seed: seed, omens: "Omen of Sinistral Crystallisation").Item;
            Assert.Equal(AffixType.Prefix, Assert.Single(marked.Affixes, m => m.Def?.Family == ModFamilies.AbyssMark).Affix);
            Assert.Equal(2, marked.PrefixCount);
        }
    }

    [DataFact]
    public void Fracturing_orb_needs_four_fracturable_mods_and_desecrated_mods_do_not_count()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare).WithAffixes(2, 1);
        item.Mods.Add(new ItemMod { Kind = ModKind.Desecrated, Affix = AffixType.Suffix, Unrevealed = true });
        var refused = TestData.Engine!.Check(item, TestData.Action("Fracturing Orb"));
        Assert.False(refused.Ok);
        Assert.Contains("at least 4 fracturable modifiers (has 3", refused.Reason);

        var four = TestData.NewItem(TestBases.Amulet, Rarity.Rare).WithAffixes(2, 2);
        four.Mods.Add(new ItemMod { Kind = ModKind.Desecrated, Affix = AffixType.Suffix, Unrevealed = true });
        var preview = TestData.Engine.Preview(four, TestData.Action("Fracturing Orb"));
        Assert.True(preview.Applicability.Ok, preview.Applicability.Reason);
        Assert.Equal(4, preview.Removals.Count);
        Assert.All(preview.Removals, r => Assert.Equal(0.25, r.Probability, 6));
        Assert.DoesNotContain(preview.Removals, r => r.Mod.Kind == ModKind.Desecrated);
    }

    [DataFact]
    public void Upgrading_forgemark_cannot_make_plus_three_skills_because_it_stops_at_item_level_35()
    {
        var silver = TestData.Currency("Sanguar Oil");
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare);
        var plusTwo = TestData.Pool!.AllForBase(item, AffixType.Suffix).Single(m => m.Text == "+2 to Level of all Melee Skills");
        item.AddMod(plusTwo);
        Assert.Contains($"up to item level {silver.MaxItemLevel}", TestData.Engine!.Check(item, TestData.Action(silver.Name)).Reason);

        // below the cap even the +2 tier is out of reach, let alone +3 (item level 75)
        var plusThree = TestData.Pool.AllForBase(item, AffixType.Suffix).Single(m => m.Text == "+3 to Level of all Melee Skills");
        Assert.True(plusTwo.Level > silver.MaxItemLevel && plusThree.Level > silver.MaxItemLevel);
    }

    [DataFact]
    public void Reaver_quality_of_34_percent_turns_plus_three_melee_skills_into_plus_four()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare);
        var melee = item.AddMod(TestData.BestMod(item, "Level of all Melee Skills"));
        item.QualityType = "Attack";
        item.Quality = 33;
        Assert.Equal("+3 to Level of all Melee Skills", item.EffectiveText(melee));
        item.Quality = 34;
        Assert.Equal("+4 to Level of all Melee Skills", item.EffectiveText(melee));
    }

    [DataFact]
    public void Breach_adds_a_fractured_maximum_quality_that_catalysts_fill_and_whittling_cannot_remove()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare);
        var spirit = TestData.BestMod(item, "to Spirit");
        item.AddMod(TestData.BestMod(item, "Level of all Melee Skills")).Fractured = true;
        item.AddMod(spirit);
        var dead = TestData.Pool!.AllForBase(item, AffixType.Prefix).First(m => m.Family != spirit.Family);
        item.AddMod(dead);

        // without an omen any unfractured modifier can go - here Spirit or the dead prefix; the fractured suffix is safe
        var engine = TestData.Engine!;
        Assert.Equal(2, engine.Preview(item, TestData.Action("Essence of the Breach")).Removals.Count);
        // Omen of Dextral Crystallisation: the only suffix is fractured, so nothing can go ...
        Assert.False(engine.Check(item, TestData.Action("Essence of the Breach", "Omen of Dextral Crystallisation")).Ok);
        // ... with a throwaway suffix that one goes for certain, and both prefixes stay
        var blocked = item.Clone();
        var blocker = blocked.AddMod(TestData.Pool.AllForBase(blocked, AffixType.Suffix).First(m => !blocked.HasFamily(m.Family)));
        var dextral = engine.Preview(blocked, TestData.Action("Essence of the Breach", "Omen of Dextral Crystallisation"));
        Assert.Same(blocker, Assert.Single(dextral.Removals).Mod);
        Assert.Equal(1, dextral.PrefixProbability, 6);

        // Essence of the Breach replaces the dead prefix with a fractured crafted +20% maximum quality
        var deadIndex = item.Mods.FindIndex(m => ReferenceEquals(m.Def, dead));
        var breach = TestData.Apply(item, "Essence of the Breach", new ManualChoice { RemoveIndices = { deadIndex } },
            omens: "Omen of Sinistral Crystallisation").Item;
        Assert.DoesNotContain(breach.Affixes, m => ReferenceEquals(m.Def, dead));
        Assert.Contains(breach.Affixes, m => ReferenceEquals(m.Def, spirit));
        var maximum = breach.Affixes.Single(m => m.Def?.Family == ModFamilies.MaximumQuality);
        Assert.Equal((ModKind.Crafted, true, AffixType.Prefix), (maximum.Kind, maximum.Fractured, maximum.Affix));
        Assert.Equal(40, breach.MaxQuality(TestData.Data!.Config.Assumptions.DefaultMaxQuality));

        var quality = breach;
        for (int i = 0; i < 8; i++) quality = TestData.Apply(quality, "Reaver Catalyst").Item;
        Assert.Equal(40, quality.Quality);
        Assert.Equal("+4 to Level of all Melee Skills", quality.EffectiveText(Melee(quality)));

        // whittling removes the lowest-level modifier that can go: never the fractured Breach modifier
        var whittle = TestData.Engine!.Preview(quality, TestData.Action("Greater Chaos Orb", "Omen of Whittling"));
        Assert.Equal(spirit, Assert.Single(whittle.Removals).Mod.Def);
        var whittled = TestData.Apply(quality, "Greater Chaos Orb", omens: "Omen of Whittling").Item;
        Assert.Contains(whittled.Affixes, m => m.Def?.Family == ModFamilies.MaximumQuality && m.Fractured);
        Assert.Equal("+4 to Level of all Melee Skills", whittled.EffectiveText(Melee(whittled)));
    }

    private static ItemMod Melee(Item item) => item.Affixes.Single(m => m.DisplayText().Contains("Melee Skills"));

    // ---- the planner finds the technique on its own

    /// <summary>Rare Gold Amulet: fractured +3 melee skills and spirit, plus the given extra mods; target: the same two with melee skills at +4.</summary>
    private static (Item Current, PlanResult Plan) PlanPlusFour(bool withDeadSuffix)
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare);
        var melee = TestData.BestMod(item, "Level of all Melee Skills");
        var spirit = TestData.BestMod(item, "to Spirit");
        item.AddMod(melee).Fractured = true;
        item.AddMod(spirit);
        if (withDeadSuffix) item.AddMod(TestData.Pool!.AllForBase(item, AffixType.Suffix).First(m => m.Text.Contains("Strength")));

        var spec = TestData.Spec(Rarity.Rare, new[] { melee, spirit });
        spec.TargetMods[0].MinValues = new List<double?> { 4 };
        return (item, TestData.Plan(item, spec));
    }

    /// <summary>The planned amulet: +4 melee skills and spirit, plus the fractured Breach modifier that stays.</summary>
    private static void AssertPlusFour(CraftingStrategy strategy)
    {
        var final = strategy.Steps.Last().Result!;
        Assert.Equal("+4 to Level of all Melee Skills", final.EffectiveText(Melee(final)));
        Assert.True(final.Affixes.Single(m => m.Def?.Family == ModFamilies.MaximumQuality).Fractured);
        Assert.Equal(3, final.AffixCount);
    }

    [DataFact]
    public void Planner_raises_maximum_quality_with_breach_and_applies_attack_catalysts()
    {
        var (_, plan) = PlanPlusFour(withDeadSuffix: true);

        Assert.True(plan.Strategies.Count > 0, string.Join(" / ", plan.Problems));
        var best = plan.Strategies[0];
        var names = best.Steps.Select(s => s.CurrencyName).ToList();
        int breach = names.FindIndex(n => n.Contains("Essence of the Breach"));
        int catalyst = names.FindIndex(n => n.Contains("Catalyst"));
        Assert.True(breach >= 0 && catalyst > breach, string.Join(" → ", names));
        Assert.True(best.Steps[catalyst].Result!.Quality >= 34);
        AssertPlusFour(best);
    }

    [DataFact]
    public void Planner_adds_a_blocker_when_the_breach_essence_has_no_mod_to_replace()
    {
        var (_, plan) = PlanPlusFour(withDeadSuffix: false);

        Assert.True(plan.Strategies.Count > 0, string.Join(" / ", plan.Problems));
        var best = plan.Strategies[0];
        var descriptions = best.Steps.Select(s => $"{s.CurrencyName}: {s.Description}").ToList();
        Assert.Contains(best.Steps, s => s.Description.Contains("blocker"));
        Assert.True(descriptions.FindIndex(d => d.Contains("blocker")) < descriptions.FindIndex(d => d.Contains("Essence of the Breach")), string.Join(" → ", descriptions));
        AssertPlusFour(best);
    }

    [DataFact]
    public void Planner_uses_catalysing_exaltation_when_catalyst_quality_favours_the_missing_mod()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare);
        var spirit = TestData.BestMod(item, "to Spirit");
        item.AddMod(spirit);
        var life = TestData.Pool!.AllForBase(item, AffixType.Prefix).Where(m => m.Text.Contains("to maximum Life")).MaxBy(m => m.Level)!;
        var spec = TestData.Spec(Rarity.Rare, new[] { spirit, life }, better: false);

        var plan = TestData.Plan(item, spec);
        var plain = plan.Strategies.Single(s => s.Id == "item-basic-currency");
        var best = plan.Strategies[0];
        Assert.Contains(best.Steps, s => s.CurrencyName == "Flesh Catalyst");
        Assert.Contains(best.Steps, s => s.CurrencyName.Contains("Omen of Catalysing Exaltation"));
        Assert.True(best.OverallProbability > plain.OverallProbability);
    }
}
