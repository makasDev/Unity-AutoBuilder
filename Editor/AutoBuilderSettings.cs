using UnityEngine;

public class AutoBuilderSettings : ScriptableObject
{
    [Header("Keystore Configuration")]
    public string keystorePath = "";
    public string keystorePassword = "";
    public string keyAlias = "";
    public string keyPassword = "";

    [Header("Google Play API")]
    public string packageName = "";
    public string serviceAccountJsonPath = "";
    public string track = "internal";

    [Header("Build Output Directory")]
    public string buildOutputFolder = "";
    public string buildBaseName = "";

    [Header("Per-machine Path Overrides")]
    [Tooltip("Optional. Used instead of Keystore Path when building on Windows. Leave empty to use the shared value.")]
    public string keystorePathWindows = "";
    [Tooltip("Optional. Used instead of Service Account Json Path when building on Windows. Leave empty to use the shared value.")]
    public string serviceAccountJsonPathWindows = "";
    [Tooltip("Optional. Used instead of Build Output Folder when building on Windows. Leave empty to use the shared value.")]
    public string buildOutputFolderWindows = "";

    [Tooltip("Optional. Used instead of Keystore Path when building on Linux. Leave empty to use the shared value.")]
    public string keystorePathLinux = "";
    [Tooltip("Optional. Used instead of Service Account Json Path when building on Linux. Leave empty to use the shared value.")]
    public string serviceAccountJsonPathLinux = "";
    [Tooltip("Optional. Used instead of Build Output Folder when building on Linux. Leave empty to use the shared value.")]
    public string buildOutputFolderLinux = "";

    [Header("Version Management")]
    public int fileBuildNumber = 0;
    public int testPatchNumber = 0;
    public int playVersionCode = 0;
    public string lastBuildDate = "";

    [Header("Production Build")]
    [Tooltip("Prefilled release notes for the next production build. Also uploaded to Google Play with the draft release.")]
    public string productionReleaseNotes = "";

    /// <summary>True when the Editor is running on Windows.</summary>
    public static bool IsWindowsEditor
    {
        get { return Application.platform == RuntimePlatform.WindowsEditor; }
    }

    /// <summary>
    /// True when the Editor is running on Linux. macOS uses the Linux fields too,
    /// since those are the two platforms that build Android on a non-Windows host.
    /// </summary>
    public static bool IsLinuxOrMacOSEditor
    {
        get { return !IsWindowsEditor; }
    }

    /// <summary>Keystore path for the platform this Editor is running on.</summary>
    public string ResolveKeystorePath()
    {
        return Pick(keystorePathWindows, keystorePathLinux, keystorePath);
    }

    /// <summary>Service-account JSON path for the platform this Editor is running on.</summary>
    public string ResolveServiceAccountJsonPath()
    {
        return Pick(serviceAccountJsonPathWindows, serviceAccountJsonPathLinux, serviceAccountJsonPath);
    }

    /// <summary>Output folder for the platform this Editor is running on.</summary>
    public string ResolveBuildOutputFolder()
    {
        return Pick(buildOutputFolderWindows, buildOutputFolderLinux, buildOutputFolder);
    }

    private static string Pick(string windowsValue, string linuxValue, string fallback)
    {
        string preferred = IsWindowsEditor ? windowsValue : linuxValue;
        return string.IsNullOrEmpty(preferred) ? fallback : preferred;
    }
}