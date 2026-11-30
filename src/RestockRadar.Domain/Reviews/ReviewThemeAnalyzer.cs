using System.Text.RegularExpressions;

namespace RestockRadar.Domain.Reviews;

public sealed record ReviewRecord(
    string SkuCode,
    string Channel,
    int Rating,
    string Title,
    string Body,
    DateTime ReviewedAtUtc);

public sealed record ReviewThemeCluster(
    string Theme,
    int MentionCount,
    decimal ShareOfNegativeReviews,
    IReadOnlyList<string> SampleExcerpts);

public sealed record ReviewThemeSummary(
    string AnalyzerMode,
    int TotalReviewsAnalyzed,
    int NegativeReviewsCount,
    IReadOnlyList<ReviewThemeCluster> Themes);

public interface IReviewThemeAnalyzer
{
    ReviewThemeSummary Analyze(IReadOnlyList<ReviewRecord> reviews);
}

public sealed class DeterministicReviewThemeAnalyzer : IReviewThemeAnalyzer
{
    private const int NegativeRatingCutoff = 3;
    private const int MaxExcerptsPerTheme = 3;

    // Word-boundary regex patterns prevent false positives (e.g., "out of the box", "nothing", "benefit").
    private static readonly (string Theme, Regex Pattern)[] ThemeRules =
    [
        ("Slipping / Grip Failure", BuildPattern("slip", "slips", "slippery", "slide", "slides", "sliding", "grip", "moves around", "doesn't stay")),
        ("Edge Curling / Warping", BuildPattern("curl", "curls", "curling", "warp", "warped", "lay flat", "lie flat", "corners lift", "wrinkle")),
        ("Odor / Off-Gassing", BuildPattern("odor", "smell", "chemical", "fumes", "stink", "rubber smell", "plastic smell")),
        ("Sizing / Fit Mismatch", BuildPattern("too small", "too big", "sizing", "shorter than", "smaller than", "dimensions", "size feels", "doesn't fit", "didn't fit")),
        ("Durability / Stitching", BuildPattern("peel", "peeling", "peeled", "tear", "tearing", "torn", "fray", "fraying", "stitch", "stitching", "fell apart", "cracked")),
        ("Packaging / Damage", BuildPattern("damaged", "crushed", "bent", "creased", "creases", "packaging", "ripped open", "stained", "damaged box", "box was damaged")),
    ];

    public ReviewThemeSummary Analyze(IReadOnlyList<ReviewRecord> reviews)
    {
        ArgumentNullException.ThrowIfNull(reviews);

        var negativeReviews = reviews.Where(r => r.Rating <= NegativeRatingCutoff).ToList();
        if (negativeReviews.Count == 0)
        {
            return new ReviewThemeSummary(
                AnalyzerMode: "Deterministic",
                TotalReviewsAnalyzed: reviews.Count,
                NegativeReviewsCount: 0,
                Themes: []);
        }

        var buckets = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var review in negativeReviews)
        {
            var searchableText = $"{review.Title} {review.Body}";
            var matchedAny = false;

            foreach (var (theme, pattern) in ThemeRules)
            {
                if (pattern.IsMatch(searchableText))
                {
                    AddExcerpt(buckets, theme, FormatExcerpt(review));
                    matchedAny = true;
                }
            }

            if (!matchedAny)
            {
                AddExcerpt(buckets, "Other Quality Issue", FormatExcerpt(review));
            }
        }

        var clusters = buckets
            .Select(kvp => new ReviewThemeCluster(
                Theme: kvp.Key,
                MentionCount: kvp.Value.Count,
                ShareOfNegativeReviews: Math.Round((decimal)kvp.Value.Count / negativeReviews.Count, 2, MidpointRounding.AwayFromZero),
                SampleExcerpts: kvp.Value.Take(MaxExcerptsPerTheme).ToList()))
            .OrderByDescending(c => c.MentionCount)
            .ThenBy(c => c.Theme, StringComparer.Ordinal)
            .ToList();

        return new ReviewThemeSummary(
            AnalyzerMode: "Deterministic",
            TotalReviewsAnalyzed: reviews.Count,
            NegativeReviewsCount: negativeReviews.Count,
            Themes: clusters);
    }

    private static Regex BuildPattern(params string[] terms)
    {
        var alternation = string.Join("|", terms.Select(Regex.Escape));
        return new Regex($@"\b(?:{alternation})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    }

    private static void AddExcerpt(Dictionary<string, List<string>> buckets, string theme, string excerpt)
    {
        if (!buckets.TryGetValue(theme, out var list))
        {
            list = [];
            buckets[theme] = list;
        }

        list.Add(excerpt);
    }

    private static string FormatExcerpt(ReviewRecord review)
    {
        var combined = string.IsNullOrWhiteSpace(review.Title)
            ? review.Body.Trim()
            : $"{review.Title.Trim()}: {review.Body.Trim()}";

        return combined.Length <= 140 ? combined : $"{combined[..137]}...";
    }
}
