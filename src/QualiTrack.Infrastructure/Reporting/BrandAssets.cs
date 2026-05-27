namespace QualiTrack.Infrastructure.Reporting;

/// <summary>
/// Single source of truth for branding asset paths.  Both the Excel and
/// PDF builders pull from here so a future swap to a different customer
/// logo only touches one constant.
/// </summary>
internal static class BrandAssets
{
    /// <summary>
    /// Absolute path to the factory logo PNG, or <c>null</c> if the file
    /// is missing from the deployment (in which case callers should
    /// silently skip the logo).
    /// </summary>
    public static string? FactoryLogoPath
    {
        get
        {
            var p = Path.Combine(AppContext.BaseDirectory, "Assets", "beycelik.png");
            return File.Exists(p) ? p : null;
        }
    }
}
