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
    public ReviewThemeSummary Analyze(IReadOnlyList<ReviewRecord> reviews)
    {
        throw new NotImplementedException();
    }
}
