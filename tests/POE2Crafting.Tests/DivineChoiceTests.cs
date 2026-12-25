namespace POE2Crafting.Tests;

public class DivineChoiceTests
{
    [DataFact]
    public void Divine_preview_lists_the_rerolled_mods_and_applies_chosen_values()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare).WithAffixes(1, 1);
        item.Affixes.First().Fractured = true;
        var preview = TestData.Engine!.Preview(item, TestData.Action("Divine Orb"));

        var index = Assert.Single(preview.ValueRerolls).Index;
        var mod = item.Mods[index];
        Assert.False(mod.Fractured);

        var chosen = mod.Def!.Ranges.Select(r => ModText.Bounds(r).Hi).ToList();
        var result = TestData.Apply(item, "Divine Orb", new ManualChoice { Rerolls = new() { [index] = chosen } });
        Assert.Equal(chosen, result.Item.Mods[index].Values);
    }

    [DataFact]
    public void Divine_rejects_values_outside_the_range()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare).WithAffixes(1, 0);
        var index = item.Mods.FindIndex(m => m.IsAffix);
        var tooHigh = item.Mods[index].Def!.Ranges.Select(r => ModText.Bounds(r).Hi + 1000).ToList();

        Assert.Throws<InvalidChoiceException>(() => TestData.Apply(item, "Divine Orb", new ManualChoice { Rerolls = new() { [index] = tooHigh } }));
    }

    private const string Sanctification = "Omen of Sanctification";

    [Theory]
    [InlineData(50, 1.22, 40, 60, 61)]        // 61.00000000000001 is 61
    [InlineData(10, 0.78, 5, 15, 8)]          // 7.8 rounds up
    [InlineData(5.41, 1.22, 5, 5.9, 6.61)]    // fractional ranges keep two decimals: 6.6002 rounds up
    public void Sanctified_values_round_up(double value, double factor, double lo, double hi, double expected) =>
        Assert.Equal(expected, ModText.ScaleUp(value, factor, new[] { lo, hi }));

    [DataFact]
    public void Sanctification_multiplies_every_value_instead_of_rerolling_and_locks_the_item()
    {
        var item = TestData.NewItem(TestBases.Amulet, Rarity.Rare).WithAffixes(2, 2);
        item.Affixes.First().Fractured = true;
        var assumptions = TestData.Data!.Config.Assumptions;
        var preview = TestData.Engine!.Preview(item, TestData.Action("Divine Orb", Sanctification));
        Assert.True(preview.Applicability.Ok, preview.Applicability.Reason);

        // every explicit modifier with rolled values (the fractured one too): value × 78 % … 122 %, rounded up
        Assert.Equal(item.Mods.Select((m, i) => (m, i)).Where(x => x.m.IsAffix && x.m.Def!.Ranges.Count > 0).Select(x => x.i), preview.ValueRerolls.Select(r => r.Index));
        Assert.All(preview.ValueRerolls, reroll =>
        {
            var mod = item.Mods[reroll.Index];
            Assert.Equal(mod.Values.Select((v, r) => ModText.ScaleUp(v, assumptions.SanctifyMinFactor, mod.Def!.Ranges[r])), reroll.Ranges.Select(r => r[0]));
            Assert.Equal(mod.Values.Select((v, r) => ModText.ScaleUp(v, assumptions.SanctifyMaxFactor, mod.Def!.Ranges[r])), reroll.Ranges.Select(r => r[1]));
        });

        var factors = new HashSet<double>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var result = TestData.Apply(item, "Divine Orb", null, seed, Sanctification).Item;
            Assert.True(result.Sanctified);
            Assert.Equal(item.Mods.Select(m => m.ModId), result.Mods.Select(m => m.ModId));
            foreach (var reroll in preview.ValueRerolls)
                for (int r = 0; r < reroll.Ranges.Count; r++)
                {
                    Assert.InRange(result.Mods[reroll.Index].Values[r], reroll.Ranges[r][0], reroll.Ranges[r][1]);
                    factors.Add(result.Mods[reroll.Index].Values[r] / item.Mods[reroll.Index].Values[r]);
                }
        }
        Assert.Contains(factors, f => f < 1);
        Assert.Contains(factors, f => f > 1);

        // chosen values: inside the sanctified range, also beyond the tier range
        var first = preview.ValueRerolls[0];
        var highest = first.Ranges.Select(r => r[1]).ToList();
        var chosen = TestData.Apply(item, "Divine Orb", new ManualChoice { Rerolls = new() { [first.Index] = highest } }, 1, Sanctification).Item;
        Assert.Equal(highest, chosen.Mods[first.Index].Values);
        Assert.Throws<InvalidChoiceException>(() => TestData.Apply(item, "Divine Orb",
            new ManualChoice { Rerolls = new() { [first.Index] = highest.Select(v => v + 1000).ToList() } }, 1, Sanctification));

        // nothing works on the sanctified item any more
        Assert.All(new[] { "Divine Orb", "Chaos Orb", "Exalted Orb", "Orb of Annulment", "Vaal Orb", "Mirror of Kalandra", "Hinekora's Lock", "Fracturing Orb", "Preserved Collarbone", "Vermilion Gold" },
            name => Assert.Equal("Sanctified items cannot be modified.", TestData.Engine.Check(chosen, TestData.Action(name)).Reason));
        Assert.Contains("Sanctified", TestData.Engine.CheckInstill(chosen, TestData.Data.Instills[0]).Reason);
    }

    [DataFact]
    public void Sanctification_needs_a_rare_item_and_excludes_the_omen_of_the_blessed()
    {
        var magic = TestData.NewItem(TestBases.Amulet, Rarity.Magic).WithAffixes(1, 1);
        Assert.Contains("Rare", TestData.Engine!.Check(magic, TestData.Action("Divine Orb", Sanctification)).Reason);

        var rare = TestData.NewItem(TestBases.Amulet, Rarity.Rare).WithAffixes(1, 1);
        Assert.Contains("cannot be combined", TestData.Engine.Check(rare, TestData.Action("Divine Orb", Sanctification, "Omen of the Blessed")).Reason);
        rare.Corrupted = true;
        Assert.False(TestData.Engine.Check(rare, TestData.Action("Divine Orb", Sanctification)).Ok);
    }
}
