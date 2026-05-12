namespace TreeResearcher.Services.IdentityResolution;

/// <summary>
/// Configurable weights for the identity resolution scoring algorithm.
/// All weights must sum to 1.0.
/// </summary>
public class ConfidenceWeights
{
    /// <summary>Weight for name similarity (Jaro-Winkler + phonetic matching)</summary>
    public double NameWeight { get; set; } = 0.30;

    /// <summary>Weight for date proximity scoring (birth/death year)</summary>
    public double DateWeight { get; set; } = 0.25;

    /// <summary>Weight for place name matching</summary>
    public double PlaceWeight { get; set; } = 0.20;

    /// <summary>Weight for shared family members co-occurrence</summary>
    public double FamilyWeight { get; set; } = 0.15;

    /// <summary>Weight for source trustworthiness</summary>
    public double SourceWeight { get; set; } = 0.10;

    /// <summary>Maximum year difference for partial date score (beyond this = 0)</summary>
    public int MaxYearDifference { get; set; } = 20;

    /// <summary>Minimum score threshold to include a candidate in results</summary>
    public double MinimumScore { get; set; } = 0.40;

    public static ConfidenceWeights Default => new();
}
