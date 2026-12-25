namespace POE2Crafting.Tests;

/// <summary>
/// What the data update to 1.0 must keep working: the split shield classes, renamed bases, modifier ids that changed, modifiers that no longer
/// roll, and the rules that changed with it.
/// </summary>
public class DataUpdateTests
{
    [DataTheory]
    [InlineData("Tower Shield", "Tower_Shields_str")]
    [InlineData("Targe", "Targes_str_dex")]
    [InlineData("Crest Shield", "Tower_Shields_str_int")]
    [InlineData("Buckler", "Bucklers")]
    public void Each_shield_class_has_its_own_bases_and_modifier_pool(string itemClass, string page)
    {
        var data = TestData.Data!;
        Assert.Null(data.FindItemClass("Shield"));
        var bases = data.Bases.Where(b => b.ItemClass == itemClass && !b.Hidden).ToList();
        Assert.NotEmpty(bases);
        Assert.All(bases, b => Assert.Equal(page, b.ModPage));
        var item = TestData.NewItem(bases[0].Name, Rarity.Rare);
        Assert.NotEmpty(TestData.Pool!.AllForBase(item, AffixType.Prefix));
        Assert.NotEmpty(TestData.Pool.AllForBase(item, AffixType.Suffix));
    }

    [DataFact]
    public void Bases_have_one_entry_per_name()
    {
        var names = TestData.Data!.Bases.Select(b => b.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [DataFact]
    public void A_renamed_base_is_found_by_its_former_name()
    {
        var data = TestData.Data!;
        var renamed = data.Bases.First(b => b.FormerNames.Count > 0);
        Assert.Same(renamed, data.FindBase(renamed.FormerNames[0]));
        Assert.Same(renamed, data.FindBase(renamed.Name));
        Assert.Equal("Adorned Coat", data.FindBase("Armoured Vest")?.Name);
    }

    [DataFact]
    public void Old_modifier_ids_resolve_to_the_current_or_the_retired_modifier()
    {
        var data = TestData.Data!;
        var current = data.Mods.Select(m => m.Id).ToHashSet();
        var retired = Assert.IsAssignableFrom<ModDef>(data.RetiredMods.First());
        Assert.DoesNotContain(retired.Id, current);
        Assert.Same(retired, data.FindMod(retired.Id));
        Assert.True(data.IsRetired(retired));

        // an alias leads to a current modifier (or to a retired one an old id of it maps to)
        var aliasFile = Path.Combine(data.DataFolder, "mod_aliases.json");
        var aliases = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(aliasFile))!;
        Assert.NotEmpty(aliases);
        Assert.All(aliases.Take(200), alias => Assert.NotNull(data.FindMod(alias.Key)));
        var (oldId, newId) = aliases.First(a => current.Contains(a.Value));
        Assert.Equal(newId, data.FindMod(oldId)!.Id);
        Assert.False(data.IsRetired(data.FindMod(oldId)!));
    }

    [DataFact]
    public void Retired_modifiers_never_roll()
    {
        var staff = TestData.NewItem(TestBases.Staff, Rarity.Rare).WithAffixes(1, 1);
        var additions = TestData.Engine!.Preview(staff, TestData.Action("Exalted Orb")).Additions;
        Assert.NotEmpty(additions);
        Assert.DoesNotContain(additions, a => TestData.Data!.IsRetired(a.Mod));
    }

    [DataFact]
    public void Crystallisation_omens_also_work_with_alloys()
    {
        var engine = TestData.Engine!;
        var (action, item) = TestData.Data!.AllCurrencies.Where(c => c.Essence?.Tier == EssenceTiers.Alloy)
            .SelectMany(c => new[] { TestBases.Ring, TestBases.Amulet, TestBases.Wand, TestBases.Staff, TestBases.Boots }
                .Select(b => (Action: CraftAction.Of(c), Item: TestData.NewItem(b, Rarity.Rare).WithAffixes(2, 2))))
            .First(x => engine.Check(x.Item, x.Action).Ok);
        var type = TestData.Data.EssenceModsFor(action.Currency, item).First().AffixType;
        var omen = type == AffixType.Prefix ? "Omen of Sinistral Crystallisation" : "Omen of Dextral Crystallisation";

        var preview = engine.Preview(item, TestData.Action(action.Currency.Name, omen));
        Assert.True(preview.Applicability.Ok, preview.Applicability.Reason);
        Assert.All(preview.Removals, r => Assert.Equal(type, r.Mod.Affix));
    }

    [DataFact]
    public void Essence_of_the_breach_adds_its_modifier_fractured()
    {
        var amulet = TestData.NewItem(TestBases.Amulet, Rarity.Rare).WithAffixes(2, 2);
        var result = TestData.Apply(amulet, "Essence of the Breach").Item;
        var breach = result.Affixes.Single(m => m.Def?.Family == ModFamilies.MaximumQuality);
        Assert.Equal((ModKind.Crafted, true), (breach.Kind, breach.Fractured));
        Assert.Contains("fractured", string.Join(" ", TestData.Engine!.Preview(amulet, TestData.Action("Essence of the Breach")).Notes));
    }
}
