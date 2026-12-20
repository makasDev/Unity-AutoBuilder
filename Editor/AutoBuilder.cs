using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class AutoBuilder
{
    [MenuItem("Build Tools/Build & Upload to Play Store")]
    public static void BuildAndUpload()
    {
        AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

        if (!EnsurePasswords(settings)) return;

        PrepareBuild(settings);

        string releaseTitle = BuildTestReleaseTitle(settings);
        Debug.Log($"[AutoBuilder] Building '{releaseTitle}' | File Name: {settings.buildBaseName}{settings.fileBuildNumber}.aab | Version Code: {settings.playVersionCode}");

        string outputPath = BuildAAB(settings);
        if (outputPath != null)
        {
            Debug.Log($"[AutoBuilder] AAB Build succeeded! Saved to: {outputPath}");
            RunPythonUploadScript(settings, outputPath, releaseTitle, settings.track);
        }
    }

    [MenuItem("Build Tools/Build & Upload to Production")]
    public static void BuildAndUploadProduction()
    {
        AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

        if (!EnsurePasswords(settings)) return;

        string notes = ProductionReleaseNotesPrompt.ShowDialog(settings.productionReleaseNotes);
        if (notes == null) // User cancelled
        {
            Debug.Log("[AutoBuilder] Production build cancelled by user.");
            return;
        }

        settings.productionReleaseNotes = notes;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();

        PrepareBuild(settings);

        string releaseTitle = $"Release {settings.fileBuildNumber}";
        Debug.Log($"[AutoBuilder] Building PRODUCTION '{releaseTitle}' | File Name: {settings.buildBaseName}{settings.fileBuildNumber}.aab | Version Code: {settings.playVersionCode}");

        string outputPath = BuildAAB(settings);
        if (outputPath == null) return;

        Debug.Log($"[AutoBuilder] PRODUCTION AAB Build succeeded! Saved to: {outputPath}");
        RunPythonUploadScript(settings, outputPath, releaseTitle, "production", "draft", notes);

        EditorUtility.DisplayDialog(
            "Production Build Uploaded",
            $"Build '{releaseTitle}' has been uploaded to the Production track as a DRAFT release.\n\n" +
            "IMPORTANT: You must now go to Google Play Console → Testing & releases → Production → " +
            "Edit release → Review and rollout to publish this build to users.",
            "OK"
        );
    }

    [MenuItem("Build Tools/Build Only")]
    public static void BuildOnly()
    {
        AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

        if (!EnsurePasswords(settings)) return;

        PrepareBuild(settings);

        string releaseTitle = BuildTestReleaseTitle(settings);
        Debug.Log($"[AutoBuilder] Building '{releaseTitle}' | File Name: {settings.buildBaseName}{settings.fileBuildNumber}.aab | Version Code: {settings.playVersionCode}");

        string outputPath = BuildAAB(settings);
        if (outputPath != null)
        {
            Debug.Log($"[AutoBuilder] Build succeeded! Saved to: {outputPath}");
        }
    }

    [MenuItem("Build Tools/Upload Only")]
    public static void UploadOnly()
    {
        AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

        string buildPath = Path.Combine(settings.ResolveBuildOutputFolder(), $"{settings.buildBaseName}{settings.fileBuildNumber}.aab");
        if (!File.Exists(buildPath))
        {
            Debug.LogError($"[AutoBuilder] No AAB found at: {buildPath}. Build first or check Build Output Directory.");
            return;
        }

        RunPythonUploadScript(settings, buildPath, BuildTestReleaseTitle(settings), settings.track);
    }

    // --- Development builds (makasdev/ideas#254) ------------------------------
    //
    // The same three actions as the release items above, but every build is a
    // Unity development build (BuildOptions.Development): debuggable, with
    // DEVELOPMENT_BUILD defined — so device logging stays on (PerformanceManager
    // only mutes it in release builds) and AnalyticsManager validates event
    // names — and without R8 minification.
    //
    // Dev bundles are named {base}{fileBuildNumber}Dev.aab so they never
    // overwrite the release bundle of the same build number, and uploaded dev
    // builds carry a "DEV" suffix in the Play release name so testers can tell
    // them apart on the track.
    //
    // Version codes: every dev build attempt increments playVersionCode exactly
    // like a release build, so Upload Development Only never re-uploads a code
    // Play has already seen. Upload dev builds to testing tracks only — the
    // production item stays release-only on purpose.

    [MenuItem("Build Tools/Build & Upload Development to Play Store")]
    public static void BuildAndUploadDevelopment()
    {
        AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

        if (!EnsurePasswords(settings)) return;

        PrepareBuild(settings);

        string releaseTitle = BuildTestReleaseTitle(settings) + " DEV";
        Debug.Log($"[AutoBuilder] Building DEVELOPMENT '{releaseTitle}' | File Name: {settings.buildBaseName}{settings.fileBuildNumber}Dev.aab | Version Code: {settings.playVersionCode}");

        string outputPath = BuildAAB(settings, development: true);
        if (outputPath != null)
        {
            Debug.Log($"[AutoBuilder] Development AAB Build succeeded! Saved to: {outputPath}");
            RunPythonUploadScript(settings, outputPath, releaseTitle, settings.track);
        }
    }

    [MenuItem("Build Tools/Build Development Only")]
    public static void BuildDevelopmentOnly()
    {
        AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

        if (!EnsurePasswords(settings)) return;

        PrepareBuild(settings);

        string releaseTitle = BuildTestReleaseTitle(settings) + " DEV";
        Debug.Log($"[AutoBuilder] Building DEVELOPMENT '{releaseTitle}' | File Name: {settings.buildBaseName}{settings.fileBuildNumber}Dev.aab | Version Code: {settings.playVersionCode}");

        string outputPath = BuildAAB(settings, development: true);
        if (outputPath != null)
        {
            Debug.Log($"[AutoBuilder] Development Build succeeded! Saved to: {outputPath}");
        }
    }

    [MenuItem("Build Tools/Upload Development Only")]
    public static void UploadDevelopmentOnly()
    {
        AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

        string buildPath = Path.Combine(settings.ResolveBuildOutputFolder(), $"{settings.buildBaseName}{settings.fileBuildNumber}Dev.aab");
        if (!File.Exists(buildPath))
        {
            Debug.LogError($"[AutoBuilder] No development AAB found at: {buildPath}. Build one first (Build Tools/Build Development Only) or check Build Output Directory.");
            return;
        }

        RunPythonUploadScript(settings, buildPath, BuildTestReleaseTitle(settings) + " DEV", settings.track);
    }

    private static string BuildTestReleaseTitle(AutoBuilderSettings settings)
    {
        return $"Release {settings.fileBuildNumber} TEST {settings.testPatchNumber}";
    }

    private static bool EnsurePasswords(AutoBuilderSettings settings)
    {
        if (string.IsNullOrEmpty(settings.keystorePassword) || string.IsNullOrEmpty(settings.keyPassword))
        {
            Debug.LogWarning("[AutoBuilder] First-time run or missing passwords! Opening setup window...");
            AutoBuilderWindow.ShowWindow();
            return false;
        }
        return true;
    }

    private static void PrepareBuild(AutoBuilderSettings settings)
    {
        ConfigureKeystore(settings);
        UpdateBuildNumbers(settings);
        PlayerSettings.Android.bundleVersionCode = settings.playVersionCode;
    }

    private static void ConfigureKeystore(AutoBuilderSettings settings)
    {
        PlayerSettings.Android.useCustomKeystore = true;
        string keystorePath = settings.ResolveKeystorePath();
        if (!string.IsNullOrEmpty(keystorePath))
        {
            PlayerSettings.Android.keystoreName = keystorePath;
        }
        PlayerSettings.Android.keystorePass = settings.keystorePassword;
        PlayerSettings.Android.keyaliasName = settings.keyAlias;
        PlayerSettings.Android.keyaliasPass = settings.keyPassword;
    }

    private static string BuildAAB(AutoBuilderSettings settings)
    {
        return BuildAAB(settings, development: false);
    }

    /// <summary>
    /// Builds the signed .aab. With <paramref name="development"/> true this is
    /// a Unity development build (BuildOptions.Development): debuggable, with
    /// DEVELOPMENT_BUILD defined and no R8 minification. The dev bundle carries
    /// a "Dev" suffix in the file name so it never overwrites the release
    /// bundle of the same build number.
    /// </summary>
    private static string BuildAAB(AutoBuilderSettings settings, bool development)
    {
        EditorUserBuildSettings.buildAppBundle = true;
        EditorUserBuildSettings.development = development;

        string outputFolder = settings.ResolveBuildOutputFolder();

        if (!Directory.Exists(outputFolder))
        {
            Directory.CreateDirectory(outputFolder);
        }

        string fileName = development
            ? $"{settings.buildBaseName}{settings.fileBuildNumber}Dev.aab"
            : $"{settings.buildBaseName}{settings.fileBuildNumber}.aab";
        string outputPath = Path.Combine(outputFolder, fileName);

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Debug.LogError("[AutoBuilder] No scenes are enabled in File -> Build Settings!");
            return null;
        }

        BuildOptions options = development ? BuildOptions.Development : BuildOptions.None;
        UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(scenes, outputPath, BuildTarget.Android, options);

        if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            return outputPath;
        }
        Debug.LogError($"[AutoBuilder] Build failed with result: {report.summary.result}");
        return null;
    }

    private static void UpdateBuildNumbers(AutoBuilderSettings settings)
    {
        string todayStr = DateTime.Now.ToString("yyyy-MM-dd");

        if (settings.lastBuildDate != todayStr)
        {
            // New day: Increment release number, reset test patch counter
            settings.fileBuildNumber++;
            settings.testPatchNumber = 1;
            settings.lastBuildDate = todayStr;
        }
        else
        {
            // Same day: Increment test patch counter
            settings.testPatchNumber++;
        }

        // Play version code increases monotonically with every build attempt
        settings.playVersionCode++;

        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
    }

    private static string EnsurePythonEnvironment()
    {
        // Project root is one level up from Assets/
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string venvDir = Path.Combine(projectRoot, ".autobuilder_venv");
        string venvPython = Application.platform == RuntimePlatform.WindowsEditor
            ? Path.Combine(venvDir, "Scripts", "python.exe")
            : Path.Combine(venvDir, "bin", "python");
        string markerFile = Path.Combine(venvDir, ".installed");

        // Resolve requirements.txt next to the uploader script
        string requirementsPath = Path.GetFullPath("Packages/com.makasdev.autobuilder/Scripts~/requirements.txt");
        if (!File.Exists(requirementsPath))
        {
            requirementsPath = Path.GetFullPath("Assets/AutoBuilder/Scripts~/requirements.txt");
        }

        // Create the venv if it doesn't exist yet (or is incomplete)
        if (!File.Exists(venvPython))
        {
            if (Directory.Exists(venvDir))
            {
                try { Directory.Delete(venvDir, true); }
                catch (Exception e) { Debug.LogError($"[AutoBuilder] Failed to reset venv: {e.Message}"); return null; }
            }

            Debug.Log($"[AutoBuilder] Creating Python virtual environment at: {venvDir}");
            string systemPython = Application.platform == RuntimePlatform.WindowsEditor ? "python" : "python3";
            var createInfo = new ProcessStartInfo
            {
                FileName = systemPython,
                Arguments = $"-m venv \"{venvDir}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
#if UNITY_EDITOR_WIN
                CreateNoWindow = true,
#endif
            };

            if (!TryRunProcess(createInfo, out string output, out string errors))
            {
                Debug.LogError($"[AutoBuilder] Failed to create venv: {errors}");
                return null;
            }
            if (!string.IsNullOrEmpty(output)) Debug.Log($"[AutoBuilder]: {output}");
        }

        // Install dependencies once (marker file avoids reinstalling every build)
        if (!File.Exists(markerFile))
        {
            if (!File.Exists(requirementsPath))
            {
                Debug.LogError($"[AutoBuilder] Could not locate requirements.txt at: {requirementsPath}");
                return null;
            }

            Debug.Log("[AutoBuilder] Installing Python dependencies into venv...");
            var installInfo = new ProcessStartInfo
            {
                FileName = venvPython,
                Arguments = $"-m pip install -r \"{requirementsPath}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
#if UNITY_EDITOR_WIN
                CreateNoWindow = true,
#endif
            };

            if (!TryRunProcess(installInfo, out string output, out string errors))
            {
                Debug.LogError($"[AutoBuilder] Failed to install dependencies: {errors}");
                return null;
            }
            if (!string.IsNullOrEmpty(output)) Debug.Log($"[AutoBuilder]: {output}");

            try
            {
                File.WriteAllText(markerFile, DateTime.UtcNow.ToString("o"));
            }
            catch { /* best-effort marker */ }
        }

        return venvPython;
    }

    private static bool TryRunProcess(ProcessStartInfo startInfo, out string output, out string errors)
    {
        output = "";
        errors = "";

        try
        {
            using (var process = new Process { StartInfo = startInfo })
            {
                process.Start();
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorsTask = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                output = outputTask.GetAwaiter().GetResult();
                errors = errorsTask.GetAwaiter().GetResult();
                return process.ExitCode == 0;
            }
        }
        catch (Exception e)
        {
            errors = e.Message;
            return false;
        }
    }

    private static void RunPythonUploadScript(AutoBuilderSettings settings, string buildPath, string releaseTitle, string track, string status = "completed", string releaseNotes = null)
    {
        // Resolve package path dynamically for UPM install
        string packagePath = Path.GetFullPath("Packages/com.makasdev.autobuilder/Scripts~/upload_playstore.py");

        // Fallback for direct Assets installation
        if (!File.Exists(packagePath))
        {
            packagePath = Path.GetFullPath("Assets/AutoBuilder/Scripts~/upload_playstore.py");
        }

        if (!File.Exists(packagePath))
        {
            Debug.LogError($"[AutoBuilder] Could not locate upload_playstore.py at: {packagePath}");
            return;
        }

        // Pass arguments with named flags expected by upload_playstore.py
        string arguments = $"\"{packagePath}\" --bundle \"{buildPath}\" --package \"{settings.packageName}\" --json \"{settings.ResolveServiceAccountJsonPath()}\" --track \"{track}\" --release-name \"{releaseTitle}\" --status \"{status}\"";
        if (!string.IsNullOrEmpty(releaseNotes))
        {
            arguments += $" --notes \"{releaseNotes.Replace("\"", "\\\"")}\"";
        }

        string venvPython = EnsurePythonEnvironment();
        if (venvPython == null) return;

        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = venvPython,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

#if UNITY_EDITOR_WIN
        startInfo.CreateNoWindow = true;
#endif

        if (TryRunProcess(startInfo, out string output, out string errors))
        {
            if (!string.IsNullOrEmpty(output)) Debug.Log($"[AutoBuilder Upload]: {output}");
        }
        else
        {
            Debug.LogError($"[AutoBuilder Upload Error]: {errors}");
        }
    }
}

/// <summary>
/// Simple EditorWindow for prompting release notes input for production builds.
/// Returns the entered text, or null if user cancelled.
/// </summary>
public class ProductionReleaseNotesPrompt : EditorWindow
{
    private string notes;
    private string result;
    private static ProductionReleaseNotesPrompt instance;

    public static string ShowDialog(string defaultNotes = "")
    {
        instance = GetWindow<ProductionReleaseNotesPrompt>(true, "Production Release Notes", true);
        instance.minSize = new Vector2(400, 200);
        instance.notes = defaultNotes;
        instance.result = null;
        instance.ShowModal();

        // ShowModal is synchronous in Unity Editor - it blocks until window closes
        return instance.result;
    }

    private void OnGUI()
    {
        GUILayout.Label("Enter release notes for this production build:", EditorStyles.boldLabel);
        EditorGUILayout.Space(10);

        notes = EditorGUILayout.TextArea(notes, GUILayout.Height(100), GUILayout.ExpandWidth(true));

        EditorGUILayout.Space(15);

        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        if (GUILayout.Button("OK", GUILayout.Width(80), GUILayout.Height(30)))
        {
            result = notes;
            Close();
        }

        if (GUILayout.Button("Cancel", GUILayout.Width(80), GUILayout.Height(30)))
        {
            result = null;
            Close();
        }

        GUILayout.EndHorizontal();
    }
}
