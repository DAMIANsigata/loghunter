using System.Reflection;

namespace LogHunter.Core;

/// <summary>Static product identity and version information.</summary>
public static class AppInfo
{
    public const string ProductName = "LogHunter";
    public const string Author = "Damian Gherman";
    public const string AuthorGitHubUrl = "https://github.com/DAMIANsigata";
    public const string AuthorLinkedInUrl = "https://www.linkedin.com/in/gherman-damian";
    public const string AuthorDiscord = "zwxde";
    public const string Company = "Damian Gherman";
    public const string Copyright = "Copyright (c) 2026 Damian Gherman";
    public const string Website = "https://damiansigata.github.io/loghunter/";
    public const string SupportEmail = "zozozwxde@gmail.com";
    public const string PricingUrl = "https://damiansigata.github.io/loghunter/#pricing";
    public const string PrivacyPolicyUrl = "https://damiansigata.github.io/loghunter/privacy.html";
    public const string TermsUrl = "https://damiansigata.github.io/loghunter/terms.html";
    public const string RefundPolicyUrl = "https://damiansigata.github.io/loghunter/refund.html";
    public const string GitHubUrl = "https://github.com/DAMIANsigata";
    public const string ReleasesUrl = "https://github.com/DAMIANsigata/loghunter/releases";
    public const string IssuesUrl = "https://github.com/DAMIANsigata/loghunter/issues";

    /// <summary>Semantic version of the running build (e.g. "1.0.0").</summary>
    public static string Version { get; } = ReadVersion();

    /// <summary>Version used by the MSIX package (4-part, numeric only).</summary>
    public static string PackageVersion { get; } = ReadPackageVersion();

    public static string UserAgent => $"{ProductName}/{Version} (Windows)";

    private static string ReadVersion()
    {
        var asm = typeof(AppInfo).Assembly;
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            var plus = info.IndexOf('+');
            return plus > 0 ? info[..plus] : info;
        }
        var v = asm.GetName().Version;
        return v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private static string ReadPackageVersion()
    {
        var v = typeof(AppInfo).Assembly.GetName().Version ?? new Version(1, 0, 0, 0);
        return $"{Math.Max(v.Major, 1)}.{Math.Max(v.Minor, 0)}.{Math.Max(v.Build, 0)}.{Math.Max(v.Revision, 0)}";
    }
}
