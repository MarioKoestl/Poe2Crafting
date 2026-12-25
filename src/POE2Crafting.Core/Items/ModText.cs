using System.Globalization;
using System.Text.RegularExpressions;
using POE2Crafting.Core.Data;

namespace POE2Crafting.Core.Items;

/// <summary>
/// All handling of numbers inside modifier texts: templates ("(105-119)% increased Spell Damage"),
/// rolled item lines ("112(105-119)% increased Spell Damage") and plain lines ("112% increased Spell Damage"),
/// plus the rules for rolling and scaling values inside a range.
/// </summary>
public static class ModText
{
    private const string Num = @"-?\d+(?:\.\d+)?";
    private const string Unsigned = @"\d+(?:\.\d+)?";
    /// <summary>"(a-b)" with capture groups a and b.</summary>
    private const string Range = $@"\((?<a>{Num})\s*-\s*(?<b>{Num})\)";

    /// <summary>"(105-119)" in a template.</summary>
    private static readonly Regex RangeRx = new(Range, RegexOptions.Compiled);
    /// <summary>"112(105-119)" or "112" in an item line.</summary>
    private static readonly Regex RolledRx = new($@"(?<v>{Num})(?:{Range})?", RegexOptions.Compiled);
    /// <summary>A range or a fixed number in a template.</summary>
    private static readonly Regex TemplateTokenRx = new($@"{Range}|(?<v>{Num})", RegexOptions.Compiled);
    /// <summary>Any number representation: rolled value with range, bare range, bare number (the sign stays in the text: "+#").</summary>
    private static readonly Regex AnyNumberRx = new($@"{Num}{Range}|{Range}|{Unsigned}", RegexOptions.Compiled);
    /// <summary>A bare number without sign.</summary>
    private static readonly Regex PlainNumberRx = new(Unsigned, RegexOptions.Compiled);
    private static readonly Regex WhitespaceRx = new(@"\s+", RegexOptions.Compiled);

    public readonly record struct RolledToken(double Value, double[]? Range);

    /// <summary>Replace each "(a-b)" range with the corresponding rolled value. Missing values keep the range text.</summary>
    public static string Render(string template, IReadOnlyList<double> values)
    {
        int i = 0;
        return RangeRx.Replace(template, m => i < values.Count ? FormatValue(values[i++]) : m.Value);
    }

    /// <summary>The roll ranges of a tier as text ("41–45", several joined by " / "), or null when the tier has no range (fixed values).</summary>
    public static string? RangesText(IReadOnlyList<double[]> ranges)
    {
        var rolled = ranges.Select(Bounds).Where(b => b.Lo != b.Hi).Select(b => $"{FormatValue(b.Lo)}–{FormatValue(b.Hi)}").ToList();
        return rolled.Count > 0 ? string.Join(" / ", rolled) : null;
    }

    /// <summary>Like <see cref="Render"/>, but each value keeps its range as the advanced item text shows it: "+74(71-79) to maximum Energy Shield".</summary>
    public static string RenderWithRanges(string template, IReadOnlyList<double> values)
    {
        int i = 0;
        return RangeRx.Replace(template, m => i < values.Count ? FormatValue(values[i++]) + m.Value : m.Value);
    }

    public static string FormatValue(double v) =>
        v == Math.Floor(v) ? ((long)v).ToString(CultureInfo.InvariantCulture) : v.ToString("0.##", CultureInfo.InvariantCulture);

    public static List<double[]> ParseRanges(string template) =>
        RangeRx.Matches(template).Select(m => new[] { ParseNumber(m.Groups["a"].Value), ParseNumber(m.Groups["b"].Value) }).ToList();

    /// <summary>All numbers of an item text in order, each with its "(min-max)" range when the advanced item text shows one.</summary>
    public static List<RolledToken> RolledTokens(string text) =>
        RolledRx.Matches(text).Select(m => new RolledToken(
            ParseNumber(m.Groups["v"].Value),
            m.Groups["a"].Success ? new[] { ParseNumber(m.Groups["a"].Value), ParseNumber(m.Groups["b"].Value) } : null)).ToList();

    /// <summary>
    /// Each number of a template in order: with its range when it is rollable ("(41-45)"), otherwise with the fixed value the tier always
    /// grants ("+3 to Level", "20% increased Movement Speed").
    /// </summary>
    public static List<RolledToken> TemplateTokens(string template) =>
        TemplateTokenRx.Matches(template).Select(m => m.Groups["a"].Success
            ? new RolledToken(ParseNumber(m.Groups["a"].Value), new[] { ParseNumber(m.Groups["a"].Value), ParseNumber(m.Groups["b"].Value) })
            : new RolledToken(ParseNumber(m.Groups["v"].Value), null)).ToList();

    /// <summary>For each number in a template: true for a rollable range, false for a fixed number.</summary>
    public static List<bool> TemplateTokenIsRange(string template) => TemplateTokens(template).Select(t => t.Range != null).ToList();

    /// <summary>"+(209-248) to maximum Mana", "+238(209-248) to maximum Mana" and "+238 to maximum Mana" all become "+# to maximum Mana".</summary>
    public static string StripNumbers(string text) => WhitespaceRx.Replace(AnyNumberRx.Replace(text, "#"), " ").Trim();

    /// <summary>
    /// The stat a mod grants with all numbers removed, lower-cased, e.g. "+# to level of all physical spell skills".
    /// Used to match item lines to templates, and for tiers: one family can hold several stats (Physical/Fire/... Spell Skill levels).
    /// </summary>
    public static string StatSignature(string text) => StripNumbers(text).ToLowerInvariant();

    /// <summary>
    /// A modifier text reduced to its letters and digits: equal for the same line written with different spacing, dashes or line breaks
    /// ("+(80 – 89) to maximum Mana" on an essence, "+(80-89) to maximum Mana" in the modifier data).
    /// </summary>
    public static string Compact(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    // ------------------------------------------------------------------ ranges and rolls

    public static bool IsIntegerRange(double min, double max) => min == Math.Floor(min) && max == Math.Floor(max);

    /// <summary>The range with its bounds in ascending order (negative ranges are stored as "(-10--20)").</summary>
    public static (double Lo, double Hi) Bounds(double[] range) => (Math.Min(range[0], range[1]), Math.Max(range[0], range[1]));

    /// <summary>A value rounded like rolls of the range: integer ranges give integers (away from zero), fractional ranges two decimals.</summary>
    private static double RoundForRange(double v, double[] range) =>
        IsIntegerRange(range[0], range[1]) ? Math.Round(v, MidpointRounding.AwayFromZero) : Math.Round(v, 2);

    /// <summary>
    /// A value multiplied by <paramref name="factor"/> and rounded UP like rolls of the range (Omen of Sanctification): integer ranges to
    /// whole numbers, fractional ranges to two decimals.
    /// </summary>
    public static double ScaleUp(double value, double factor, double[] range)
    {
        double unit = IsIntegerRange(range[0], range[1]) ? 1 : 100;
        return Math.Ceiling(Math.Round(value * factor * unit, 6)) / unit; // the inner rounding drops floating point noise (50 × 1.22 = 61.00000000000001)
    }

    /// <summary>Middle of a range, rounded like its rolls.</summary>
    public static double MidValue(double[] range) => RoundForRange((range[0] + range[1]) / 2, range);

    /// <summary>The value at the same relative position of another range (e.g. 60% of the way from min to max stays 60%), rounded like that range.</summary>
    public static double SamePosition(double value, double[] from, double[] to)
    {
        var (lo, hi) = Bounds(from);
        var (newLo, newHi) = Bounds(to);
        double position = hi > lo ? Math.Clamp((value - lo) / (hi - lo), 0, 1) : 0.5;
        return RoundForRange(newLo + position * (newHi - newLo), to);
    }

    /// <summary>Every value a roll of the range can have, ascending: whole numbers, or hundredths for fractional ranges.</summary>
    public static IEnumerable<double> PossibleRolls(double[] range)
    {
        var (lo, hi) = Bounds(range);
        double step = IsIntegerRange(lo, hi) ? 1 : 0.01;
        for (int k = 0; lo + k * step <= hi + 1e-9; k++) yield return Math.Round(lo + k * step, 2);
    }

    /// <summary>Chance that a uniform roll in the range is at least <paramref name="min"/> (integer ranges roll whole numbers).</summary>
    public static double ChanceAtLeast(double[] range, double min)
    {
        var (lo, hi) = Bounds(range);
        if (min <= lo) return 1;
        if (min > hi) return 0;
        return IsIntegerRange(lo, hi) ? (hi - Math.Ceiling(min) + 1) / (hi - lo + 1) : (hi - min) / (hi - lo);
    }

    /// <summary>A template with every range replaced by its middle value (e.g. a base implicit for display).</summary>
    public static string RenderMid(string template) => Render(template, ParseRanges(template).Select(MidValue).ToList());

    // ------------------------------------------------------------------ catalyst scaling

    /// <summary>
    /// Every number of a rendered line multiplied by <paramref name="factor"/> (catalyst quality: "+3 to Level of all Melee Skills" at 34% → +4).
    /// Whole numbers round down (3 × 1.33 = 3.99 stays 3, 3 × 1.34 = 4.02 becomes 4), fractions keep two decimals.
    /// </summary>
    public static string ScaleNumbers(string text, double factor) =>
        PlainNumberRx.Replace(text, m => FormatValue(ScaleValue(ParseNumber(m.Value), factor)));

    /// <summary>Values multiplied by <paramref name="factor"/> with the rounding of <see cref="ScaleNumbers"/>.</summary>
    public static List<double> ScaleValues(IEnumerable<double> values, double factor) => values.Select(v => ScaleValue(v, factor)).ToList();

    private static double ScaleValue(double value, double factor)
    {
        double v = Math.Round(value * factor, 6);
        return value == Math.Floor(value) ? Math.Floor(v) : Math.Floor(v * 100) / 100;
    }

    // ------------------------------------------------------------------ special lines

    /// <summary>"+1 Suffix Modifier allowed" (Potent Liquid Contempt).</summary>
    private static readonly Regex ExtraAffixRx = new(@"^\+(?<n>\d+) (?<type>Prefix|Suffix) Modifiers? allowed$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Extra affix slots of <paramref name="type"/> that a mod line grants ("+1 Suffix Modifier allowed" → 1 for suffixes).</summary>
    public static int ExtraAffixesAllowed(string text, AffixType type) =>
        ExtraAffixRx.Match(text.Trim()) is { Success: true } m && m.Groups["type"].Value.Equals(type.ToString(), StringComparison.OrdinalIgnoreCase)
            ? int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture)
            : 0;

    private static readonly Regex ExtraCraftedRx = new(@"Can have (?<n>\d+) additional Crafted Modifiers?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Additional crafted modifiers a line allows ("Can have 1 additional Crafted Modifiers", Astrid's Creativity), 0 for other lines.</summary>
    public static int ExtraCraftedAllowed(string text) =>
        ExtraCraftedRx.Match(text) is { Success: true } m ? int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) : 0;

    private static double ParseNumber(string s) => double.Parse(s, CultureInfo.InvariantCulture);
}
