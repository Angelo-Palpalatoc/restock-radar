using RestockRadar.Domain.Reviews;

namespace RestockRadar.Domain.Tests;

public sealed class ReviewThemeAnalyzerTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Analyze_GroupsNegativeReviewsByTheme_AndIgnoresPositiveReviews()
    {
        var reviews = new List<ReviewRecord>
        {
            new("GG-MAT-2436", "Amazon US", 5, "Love it", "Never slips and zero smell.", Now),
            new("GG-MAT-2436", "Amazon US", 2, "Slides on tile", "The backing slips on hardwood and tile floors.", Now),
            new("GG-MAT-2436", "Amazon US", 1, "Dangerous", "Keeps sliding around in the kitchen.", Now),
            new("GG-MAT-2436", "Amazon US", 2, "Edges won't lay flat", "Corners curl up right out of the box.", Now),
            new("GG-MAT-2436", "Amazon US", 3, "Strong chemical odor", "Had a rubber smell for three days.", Now),
        };

        var analyzer = new DeterministicReviewThemeAnalyzer();
        var summary = analyzer.Analyze(reviews);

        Assert.Equal("Deterministic", summary.AnalyzerMode);
        Assert.Equal(5, summary.TotalReviewsAnalyzed);
        Assert.Equal(4, summary.NegativeReviewsCount);
        Assert.Equal("Slipping / Grip Failure", summary.Themes[0].Theme);
        Assert.Equal(2, summary.Themes[0].MentionCount);
        Assert.Equal(0.50m, summary.Themes[0].ShareOfNegativeReviews);
        Assert.Contains(summary.Themes, t => t.Theme == "Edge Curling / Warping" && t.MentionCount == 1);
        Assert.Contains(summary.Themes, t => t.Theme == "Odor / Off-Gassing" && t.MentionCount == 1);
        // "out of the box" must NOT false-positive as Packaging / Damage
        Assert.DoesNotContain(summary.Themes, t => t.Theme == "Packaging / Damage");
    }

    [Fact]
    public void Analyze_DoesNotFalsePositiveOnSubstringsLikeNothingOrBenefit()
    {
        var reviews = new List<ReviewRecord>
        {
            new("GG-MAT-2436", "Amazon US", 2, "Nothing special", "No real benefit over cheaper mats right out of the box.", Now),
        };

        var analyzer = new DeterministicReviewThemeAnalyzer();
        var summary = analyzer.Analyze(reviews);

        var cluster = Assert.Single(summary.Themes);
        Assert.Equal("Other Quality Issue", cluster.Theme);
    }

    [Fact]
    public void Analyze_ReturnsEmptyThemes_WhenAllReviewsArePositive()
    {
        var reviews = new List<ReviewRecord>
        {
            new("GG-BOWL-LG", "Amazon US", 5, "Great bowl", "Heavy stainless steel, doesn't move.", Now),
            new("GG-BOWL-LG", "Amazon US", 4, "Solid", "Good value for the price.", Now),
        };

        var analyzer = new DeterministicReviewThemeAnalyzer();
        var summary = analyzer.Analyze(reviews);

        Assert.Equal(2, summary.TotalReviewsAnalyzed);
        Assert.Equal(0, summary.NegativeReviewsCount);
        Assert.Empty(summary.Themes);
    }
}
